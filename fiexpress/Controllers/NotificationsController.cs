using fiexpress.Data;
using fiexpress.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace fiexpress.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class NotificationsController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<NotificationsController> _logger;

        public NotificationsController(MyDbContext context, ILogger<NotificationsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: api/notifications
        [HttpGet]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> GetNotifications([FromQuery] bool unreadOnly = false, [FromQuery] int? employeeId = null)
        {
            try
            {
                var query = _context.Notifications
                    .Include(n => n.Employee)
                        .ThenInclude(e => e.Department)
                    .AsQueryable();

                if (unreadOnly)
                {
                    query = query.Where(n => !n.IsRead);
                }

                if (employeeId.HasValue)
                {
                    query = query.Where(n => n.EmployeeId == employeeId.Value);
                }

                var notifications = await query
                    .OrderByDescending(n => n.SentAt)
                    .Select(n => new
                    {
                        n.NotificationId,
                        n.Title,
                        n.Message,
                        n.IsRead,
                        n.SentAt,
                        employee = new
                        {
                            n.Employee.EmployeeId,
                            n.Employee.Name,
                            n.Employee.EmployeeCode,
                            department = n.Employee.Department.Name
                        }
                    })
                    .ToListAsync();

                return Ok(notifications);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving notifications");
                return StatusCode(500, new { message = "Error retrieving notifications" });
            }
        }

        // GET: api/notifications/my-notifications
        [HttpGet("my-notifications")]
        public async Task<IActionResult> GetMyNotifications([FromQuery] bool unreadOnly = false)
        {
            try
            {
                var employeeId = User.FindFirst("EmployeeId")?.Value;
                if (string.IsNullOrEmpty(employeeId))
                {
                    return Unauthorized(new { message = "Unable to identify employee" });
                }

                var query = _context.Notifications
                    .Where(n => n.EmployeeId == int.Parse(employeeId))
                    .AsQueryable();

                if (unreadOnly)
                {
                    query = query.Where(n => !n.IsRead);
                }

                var notifications = await query
                    .OrderByDescending(n => n.SentAt)
                    .Select(n => new
                    {
                        n.NotificationId,
                        n.Title,
                        n.Message,
                        n.IsRead,
                        n.SentAt
                    })
                    .ToListAsync();

                return Ok(notifications);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving employee notifications");
                return StatusCode(500, new { message = "Error retrieving notifications" });
            }
        }

        // GET: api/notifications/statistics
        [HttpGet("statistics")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> GetStatistics()
        {
            try
            {
                var totalNotifications = await _context.Notifications.CountAsync();
                var unread = await _context.Notifications.CountAsync(n => !n.IsRead);
                var read = totalNotifications - unread;

                var today = DateTime.Today;
                var todayNotifications = await _context.Notifications
                    .CountAsync(n => n.SentAt.Date == today);

                return Ok(new
                {
                    totalNotifications,
                    unread,
                    read,
                    todayNotifications
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving notification statistics");
                return StatusCode(500, new { message = "Error retrieving statistics" });
            }
        }

        // POST: api/notifications/fallback
        [HttpPost("fallback")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> CreateFallback([FromBody] NotificationCreateDto dto)
        {
            try
            {
                if (dto.EmployeeId <= 0 || string.IsNullOrWhiteSpace(dto.Title) || string.IsNullOrWhiteSpace(dto.Message))
                {
                    return BadRequest(new { message = "Incomplete notification data" });
                }

                var employeeExists = await _context.Employees
                    .AnyAsync(e => e.EmployeeId == dto.EmployeeId && e.Active);

                if (!employeeExists)
                {
                    return BadRequest(new { message = "Employee not found" });
                }

                // Direct SQL insert targeting the physical SQL Server table and column names
                var connection = _context.Database.GetDbConnection();
                await connection.OpenAsync();

                using var command = connection.CreateCommand();
                command.CommandText = @"
            INSERT INTO notificacion (idNotificacionEmpleado, titulo, mensaje, leido, fecha_envio)
            VALUES (@employeeId, @title, @message, @isRead, @sentAt);
            SELECT SCOPE_IDENTITY();";

                command.Parameters.Add(new SqlParameter("@employeeId", dto.EmployeeId));
                command.Parameters.Add(new SqlParameter("@title", dto.Title.Trim()));
                command.Parameters.Add(new SqlParameter("@message", dto.Message.Trim()));
                command.Parameters.Add(new SqlParameter("@isRead", false));
                command.Parameters.Add(new SqlParameter("@sentAt", DateTime.Now));

                var newId = await command.ExecuteScalarAsync();

                _logger.LogInformation("Notification created via direct SQL. ID: {Id}", newId);

                return Ok(new
                {
                    message = "Notification sent successfully",
                    id = Convert.ToInt32(newId)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in notification fallback endpoint");
                return StatusCode(500, new
                {
                    message = "Error creating notification",
                    error = ex.Message
                });
            }
        }

        // POST: api/notifications/multiple
        [HttpPost("multiple")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> CreateMultipleNotifications([FromBody] NotificationMultipleCreateDto dto)
        {
            try
            {
                var notificationsCreated = 0;
                var employeesNotFound = new List<int>();

                foreach (var employeeId in dto.EmployeeIds)
                {
                    var employee = await _context.Employees
                        .FirstOrDefaultAsync(e => e.EmployeeId == employeeId && e.Active);

                    if (employee != null)
                    {
                        var notification = new Notification
                        {
                            EmployeeId = employeeId,
                            Title = dto.Title.Trim(),
                            Message = dto.Message.Trim(),
                            IsRead = false,
                            SentAt = DateTime.Now
                        };

                        _context.Notifications.Add(notification);
                        notificationsCreated++;
                    }
                    else
                    {
                        employeesNotFound.Add(employeeId);
                    }
                }

                await _context.SaveChangesAsync();

                // Record audit log
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(userId, out int parsedUserId))
                {
                    var auditLog = new AuditLog
                    {
                        UserId = parsedUserId,
                        Action = "CREATE_BULK_NOTIFICATION",
                        AffectedEntity = "Notification",
                        ActionDate = DateTime.Now,
                        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                        Description = $"Bulk notification sent to {notificationsCreated} employees: {dto.Title}"
                    };
                    _context.AuditLogs.Add(auditLog);
                    await _context.SaveChangesAsync();
                }

                var result = new
                {
                    message = "Notifications sent successfully",
                    notificationsCreated,
                    employeesNotFound = employeesNotFound.Any() ? employeesNotFound : null
                };

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating bulk notifications");
                return StatusCode(500, new { message = "Error creating notifications" });
            }
        }

        // PUT: api/notifications/{id}/read
        [HttpPut("{id}/read")]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            try
            {
                var notification = await _context.Notifications.FindAsync(id);
                if (notification == null)
                {
                    return NotFound(new { message = "Notification not found" });
                }

                // Ensure the current user is the recipient
                var employeeId = User.FindFirst("EmployeeId")?.Value;
                if (string.IsNullOrEmpty(employeeId) || notification.EmployeeId != int.Parse(employeeId))
                {
                    return Forbid("You do not have permission to modify this notification");
                }

                if (notification.IsRead)
                {
                    return BadRequest(new { message = "Notification is already marked as read" });
                }

                notification.IsRead = true;
                await _context.SaveChangesAsync();

                return Ok(new { message = "Notification marked as read" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marking notification {Id} as read", id);
                return StatusCode(500, new { message = "Error updating notification" });
            }
        }

        // PUT: api/notifications/read-all
        [HttpPut("read-all")]
        public async Task<IActionResult> MarkAllAsRead()
        {
            try
            {
                var employeeId = User.FindFirst("EmployeeId")?.Value;
                if (string.IsNullOrEmpty(employeeId))
                {
                    return Unauthorized(new { message = "Unable to identify employee" });
                }

                var notifications = await _context.Notifications
                    .Where(n => n.EmployeeId == int.Parse(employeeId) && !n.IsRead)
                    .ToListAsync();

                foreach (var notification in notifications)
                {
                    notification.IsRead = true;
                }

                await _context.SaveChangesAsync();

                return Ok(new { message = $"Marked {notifications.Count} notifications as read" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marking all notifications as read");
                return StatusCode(500, new { message = "Error updating notifications" });
            }
        }

        // DELETE: api/notifications/{id}
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> DeleteNotification(int id)
        {
            try
            {
                var notification = await _context.Notifications.FindAsync(id);
                if (notification == null)
                {
                    return NotFound(new { message = "Notification not found" });
                }

                _context.Notifications.Remove(notification);
                await _context.SaveChangesAsync();

                // Record audit log
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(userId, out int parsedUserId))
                {
                    var auditLog = new AuditLog
                    {
                        UserId = parsedUserId,
                        Action = "DELETE_NOTIFICATION",
                        AffectedEntity = "Notification",
                        ActionDate = DateTime.Now,
                        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                        Description = $"Notification deleted: {notification.Title}"
                    };
                    _context.AuditLogs.Add(auditLog);
                    await _context.SaveChangesAsync();
                }

                return Ok(new { message = "Notification deleted successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting notification {Id}", id);
                return StatusCode(500, new { message = "Error deleting notification" });
            }
        }
    }

    // DTOs
    public class NotificationCreateDto
    {
        public int EmployeeId { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
    }

    public class NotificationMultipleCreateDto
    {
        public List<int> EmployeeIds { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
    }
}
