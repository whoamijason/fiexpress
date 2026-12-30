using fiexpress.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace fiexpress.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [AllowAnonymous] // ESP32 device requires unauthenticated access
    public class TelegramNotificationsController : ControllerBase
    {
        private readonly ITelegramService _telegramService;
        private readonly ILogger<TelegramNotificationsController> _logger;

        public TelegramNotificationsController(ITelegramService telegramService, ILogger<TelegramNotificationsController> logger)
        {
            _telegramService = telegramService;
            _logger = logger;
        }

        // POST: api/telegramnotifications/clock-event
        [HttpPost("clock-event")]
        public async Task<IActionResult> NotifyClockEvent([FromBody] ClockNotificationRequest request)
        {
            try
            {
                _logger.LogInformation("Direct Telegram notification requested");
                _logger.LogInformation($"RFID: {request.RfidCode}, IP: {request.IP}, Type: {request.Type}");

                string message;

                switch (request.Type.ToUpperInvariant())
                {
                    case "INVALID":
                        message = $" *SECURITY ALERT - INVALID CLOCK-IN* \n\n" +
                                  $"*Unauthorized clock-in attempt detected*\n\n" +
                                  $" *RFID:* `{request.RfidCode}`\n" +
                                  $" *Device IP:* `{request.IP}`\n" +
                                  $" *Source:* `Physical ESP32`\n" +
                                  $" *Time:* `{DateTime.Now:yyyy-MM-dd HH:mm:ss}`\n\n" +
                                  $" *Review the system immediately*";
                        break;

                    case "VALID":
                        message = $" *CLOCK-IN RECORDED SUCCESSFULLY* \n\n" +
                                  $"*Valid clock event processed*\n\n" +
                                  $" *RFID:* `{request.RfidCode}`\n" +
                                  $" *Employee:* `{request.EmployeeName ?? "Unspecified"}`\n" +
                                  $" *Device IP:* `{request.IP}`\n" +
                                  $" *Source:* `Physical ESP32`\n" +
                                  $" *Time:* `{DateTime.Now:yyyy-MM-dd HH:mm:ss}`\n\n" +
                                  $" *Attendance processed successfully*";
                        break;

                    case "ERROR":
                        message = $" *CLOCK-IN ERROR* \n\n" +
                                  $"*Error processing clock event*\n\n" +
                                  $" *RFID:* `{request.RfidCode}`\n" +
                                  $" *Device IP:* `{request.IP}`\n" +
                                  $" *Source:* `Physical ESP32`\n" +
                                  $" *Time:* `{DateTime.Now:yyyy-MM-dd HH:mm:ss}`\n\n" +
                                  $" *Check server connection*";
                        break;

                    default:
                        return BadRequest(new { message = "Invalid notification type" });
                }

                var sent = await _telegramService.SendToAdminsAsync(message);

                _logger.LogInformation($"Telegram notification sent: {sent}");

                return Ok(new
                {
                    message = "Notification sent",
                    sent,
                    timestamp = DateTime.Now
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending direct Telegram notification");
                return StatusCode(500, new { message = "Error sending notification", error = ex.Message });
            }
        }

        // POST: api/telegramnotifications/test
        [HttpPost("test")]
        public async Task<IActionResult> TestNotification([FromBody] TestNotificationRequest request)
        {
            try
            {
                _logger.LogInformation($"Direct test notification: {request.Message}");

                var message = $" *DIRECT NOTIFICATION TEST* \n\n" +
                              $"*Test message from ESP32*\n\n" +
                              $" *Test:* `{request.Message}`\n" +
                              $" *IP:* `{request.IP ?? "Not specified"}`\n" +
                              $" *Time:* `{DateTime.Now:yyyy-MM-dd HH:mm:ss}`\n\n" +
                              $" *Telegram connection working properly*";

                var sent = await _telegramService.SendToAdminsAsync(message);

                return Ok(new
                {
                    message = "Test notification completed",
                    sent,
                    timestamp = DateTime.Now
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in test notification");
                return StatusCode(500, new { message = "Error in test", error = ex.Message });
            }
        }
    }

    // DTOs for Telegram notifications
    public class ClockNotificationRequest
    {
        public string RfidCode { get; set; }
        public string IP { get; set; }
        public string Type { get; set; } // "INVALID", "VALID", "ERROR"
        public string EmployeeName { get; set; } = string.Empty;
    }

    public class TestNotificationRequest
    {
        public string Message { get; set; }
        public string IP { get; set; }
    }
}
