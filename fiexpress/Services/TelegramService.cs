// Services/TelegramService.cs
using fiexpress.Data;
using fiexpress.Extensions;
using fiexpress.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Text;
using System.Text.Json;

namespace fiexpress.Services
{
    public interface ITelegramService
    {
        Task<bool> SendRFIDAlertAsync(string rfidCode, string ip);
        Task<bool> SendToAdminsAsync(string message);
        Task<bool> SendToSupervisorsAsync(string message);
        Task<bool> SendBroadcastAsync(string message);
        Task<List<long>> GetAdminChatIdsAsync();
    }

    public class TelegramService : ITelegramService
    {
        private readonly TelegramSettings _settings;
        private readonly MyDbContext _context;
        private readonly ILogger<TelegramService> _logger;
        private readonly HttpClient _httpClient;

        public TelegramService(IOptions<TelegramSettings> settings, MyDbContext context,
                             ILogger<TelegramService> logger, HttpClient httpClient)
        {
            _settings = settings.Value;
            _context = context;
            _logger = logger;
            _httpClient = httpClient;
        }

        public async Task<bool> SendToAdminsAsync(string message)
        {
            var adminChatIds = await GetAdminChatIdsAsync();
            return await SendBulkMessageAsync(adminChatIds, message);
        }

        public async Task<bool> SendToSupervisorsAsync(string message)
        {
            var supervisorChatIds = await GetSupervisorChatIdsAsync();
            return await SendBulkMessageAsync(supervisorChatIds, message);
        }

        public async Task<bool> SendBroadcastAsync(string message)
        {
            var allChatIds = await GetAllAdminAndSupervisorChatIdsAsync();
            return await SendBulkMessageAsync(allChatIds, message);
        }

        public async Task<List<long>> GetAdminChatIdsAsync()
        {
            return await GetAllAdminAndSupervisorChatIdsAsync();
        }

        public async Task<bool> SendRFIDAlertAsync(string rfidCode, string ip)
        {
            try
            {
                _logger.LogInformation($"Starting Telegram alert - RFID: {rfidCode}, IP: {ip}");

                var message = $"🚨 *SECURITY ALERT* 🚨\n\n" +
                             $"*Unauthorized clock-in attempt detected*\n\n" +
                             $"📋 *RFID:* `{rfidCode}`\n" +
                             $"🌐 *IP:* `{ip}`\n" +
                             $"📍 *Source:* `{(ip.Contains("ESP32") ? "Physical Device" : "Swagger/Web")}`\n" +
                             $"⏰ *Time:* `{DateTime.Now:yyyy-MM-dd HH:mm:ss}`\n\n" +
                             $"⚠️ *Review the system immediately*";

                _logger.LogInformation($"Telegram message prepared: {message}");

                var result = await SendToAdminsAndSupervisorsAsync(message);

                _logger.LogInformation($"Telegram delivery result: {result}");
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Critical error in SendRFIDAlertAsync");
                return false;
            }
        }

        private async Task<bool> SendToAdminsAndSupervisorsAsync(string message)
        {
            try
            {
                _logger.LogInformation("Searching for Chat IDs for notification...");

                var chatIds = await GetAllAdminAndSupervisorChatIdsAsync();

                _logger.LogInformation($"Chat IDs found: {chatIds.Count} -> [{string.Join(", ", chatIds)}]");

                if (!chatIds.Any())
                {
                    _logger.LogWarning("No Chat IDs configured to send notifications");
                    return false;
                }

                var result = await SendBulkMessageAsync(chatIds, message);
                _logger.LogInformation($"Bulk send result: {result} (for {chatIds.Count} chats)");

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in SendToAdminsAndSupervisorsAsync");
                return false;
            }
        }

        private async Task<List<long>> GetAllAdminAndSupervisorChatIdsAsync()
        {
            try
            {
                // First attempt to retrieve from the database
                var chatIdsFromDb = await _context.Users
                    .Include(u => u.Employee)
                    .Where(u => u.Active &&
                           (u.Employee.Role.Name == "Admin" || u.Employee.Supervisor != null) &&
                           u.Employee.TelegramChatId != null)
                    .Select(u => u.Employee.TelegramChatId.Value)
                    .ToListAsync();

                if (chatIdsFromDb.Any())
                {
                    _logger.LogInformation($"Chat IDs from DB: {string.Join(", ", chatIdsFromDb)}");
                    return chatIdsFromDb;
                }

                // Fallback to configuration settings
                if (_settings.AdminChatIds.Any())
                {
                    _logger.LogInformation($"Chat IDs from configuration: {string.Join(", ", _settings.AdminChatIds)}");
                    return _settings.AdminChatIds.ToList();
                }

                _logger.LogWarning("No configured Chat IDs found");
                return new List<long>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving Chat IDs");
                return _settings.AdminChatIds.Any() ? _settings.AdminChatIds.ToList() : new List<long>();
            }
        }

        private async Task<List<long>> GetSupervisorChatIdsAsync()
        {
            var chatIds = await _context.Users
                .Include(u => u.Employee)
                .Where(u => u.Active && u.Employee.Supervisor != null &&
                       u.Employee.TelegramChatId != null)
                .Select(u => u.Employee.TelegramChatId.Value)
                .ToListAsync();

            return chatIds;
        }

        private async Task<bool> SendBulkMessageAsync(List<long> chatIds, string message)
        {
            if (!chatIds.Any())
            {
                _logger.LogWarning("No Chat IDs available to send messages");
                return false;
            }

            var tasks = chatIds.Select(chatId => SendSingleMessageAsync(chatId, message));
            var results = await Task.WhenAll(tasks);

            var successCount = results.Count(r => r);
            _logger.LogInformation($"Telegram: {successCount}/{chatIds.Count} messages sent successfully");

            return successCount > 0;
        }

        private async Task<bool> SendSingleMessageAsync(long chatId, string message)
        {
            try
            {
                _logger.LogInformation($"Sending Telegram message to ChatID: {chatId}");

                var url = $"https://api.telegram.org/bot{_settings.BotToken}/sendMessage";

                var payload = new
                {
                    chat_id = chatId,
                    text = message,
                    parse_mode = "Markdown",
                    disable_notification = false
                };

                var json = JsonSerializer.Serialize(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                // Apply request timeout
                using var timeoutToken = new CancellationTokenSource(TimeSpan.FromSeconds(15));

                var response = await _httpClient.PostAsync(url, content, timeoutToken.Token);

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation($"Telegram message sent successfully to ChatID: {chatId}");
                    return true;
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogError($"Telegram error for {chatId}: {response.StatusCode} - {errorContent}");
                    return false;
                }
            }
            catch (TaskCanceledException)
            {
                _logger.LogError($"Timeout sending Telegram message to {chatId}");
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Critical error sending Telegram message to {chatId}");
                return false;
            }
        }
    }
}
