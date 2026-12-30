using fiexpress.Data;
using fiexpress.Extensions;
using fiexpress.Models;
using fiexpress.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace fiexpress.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AttendanceController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<AttendanceController> _logger;
        private readonly IRfidCaptureService _captureService;
        private readonly ITelegramService _telegramService;

        public AttendanceController(
            MyDbContext context,
            ILogger<AttendanceController> logger,
            IRfidCaptureService captureService,
            ITelegramService telegramService)
        {
            _context = context;
            _logger = logger;
            _captureService = captureService;
            _telegramService = telegramService;
        }

        // POST: api/attendance/rfid
        [HttpPost("rfid")]
        [AllowAnonymous]
        public async Task<IActionResult> RecordRfidAttendance([FromBody] RfidAttendanceRequest request)
        {
            try
            {
                _logger.LogInformation($"RFID received: {request.RfidCode} from IP: {request.IP}");

                if (_telegramService == null)
                {
                    _logger.LogError("CRITICAL: _telegramService is NULL");
                    return StatusCode(500, new { message = "Service configuration error" });
                }
                else
                {
                    _logger.LogInformation("TelegramService is available");
                }

                // Look up active RFID card
                var rfid = await _context.RfidCards
                    .Include(r => r.Employee)
                    .FirstOrDefaultAsync(r => r.RfidCode == request.RfidCode && r.Active);

                _logger.LogInformation($"RFID lookup result: {(rfid != null ? "FOUND" : "NOT FOUND")}");

                if (rfid == null)
                {
                    _logger.LogWarning($"Unregistered card: {request.RfidCode}");

                    // 1. Send immediate Telegram alert
                    _logger.LogInformation("Attempting to send Telegram alert...");
                    var telegramSent = await _telegramService.SendRFIDAlertAsync(request.RfidCode, request.IP);
                    _logger.LogInformation($"Telegram result: {(telegramSent ? "SUCCESS" : "FAILED")}");

                    // 2. Forward unknown card to capture mode
                    _captureService?.CaptureUnknownRfid(request.RfidCode);

                    return BadRequest(new
                    {
                        message = "Invalid card",
                        telegramSent = telegramSent,
                        rfidCode = request.RfidCode
                    });
                }

                var employee = rfid.Employee;
                _logger.LogInformation($"Valid card for: {employee.Name}");

                if (!employee.Active)
                {
                    _logger.LogWarning($"Inactive employee: {employee.Name}");
                    return BadRequest(new { message = "Inactive employee" });
                }

                var today = DateOnly.FromDateTime(DateTime.Today);
                var now = TimeOnly.FromDateTime(DateTime.Now);

                // Determine clock entry type (alternates Check-In / Check-Out)
                var lastEntry = await _context.ClockEntries
                    .Where(c => c.EmployeeId == employee.EmployeeId && c.Date == today)
                    .OrderByDescending(c => c.Time)
                    .FirstOrDefaultAsync();

                string dbEntryType = DomainValueMapper.DbClockIn;
                if (lastEntry != null)
                {
                    dbEntryType = DomainValueMapper.IsClockIn(lastEntry.Type)
                        ? DomainValueMapper.DbClockOut
                        : DomainValueMapper.DbClockIn;
                    _logger.LogInformation($"Switching entry type to: {DomainValueMapper.ToClockTypeApi(dbEntryType)} (previous: {DomainValueMapper.ToClockTypeApi(lastEntry.Type)})");
                }

                var apiEntryType = DomainValueMapper.ToClockTypeApi(dbEntryType);

                // Create clock entry
                var clockEntry = new ClockEntry
                {
                    EmployeeId = employee.EmployeeId,
                    Date = today,
                    Time = now,
                    Type = dbEntryType,
                    IpAddress = request.IP,
                    Observation = "RFID scan"
                };

                _context.ClockEntries.Add(clockEntry);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"{apiEntryType} recorded for {employee.Name}");

                return Ok(new
                {
                    message = $"{apiEntryType} recorded successfully",
                    employee = employee.Name,
                    time = now.ToString("HH:mm"),
                    type = apiEntryType
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error recording RFID attendance");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        // POST: api/attendance/test-telegram
        [HttpPost("test-telegram")]
        [AllowAnonymous]
        public async Task<IActionResult> TestTelegram([FromBody] TestTelegramRequest request)
        {
            try
            {
                _logger.LogInformation($"Telegram test requested: {request.Message}");

                var result = await _telegramService.SendToAdminsAsync($"TEST: {request.Message}");

                return Ok(new
                {
                    message = "Telegram test completed",
                    sent = result,
                    timestamp = DateTime.Now
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in Telegram test");
                return StatusCode(500, new { message = "Error in test", error = ex.Message });
            }
        }

        public class TestTelegramRequest
        {
            public string Message { get; set; }
        }

        // GET: api/attendance/today
        [HttpGet("today")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> GetTodayAttendance()
        {
            try
            {
                var today = DateOnly.FromDateTime(DateTime.Today);
                var rawEntries = await _context.ClockEntries
                    .Include(c => c.Employee)
                    .Where(c => c.Date == today)
                    .OrderByDescending(c => c.Time)
                    .Select(c => new
                    {
                        c.ClockEntryId,
                        employee = c.Employee.Name,
                        c.Type,
                        time = c.Time.ToString("HH:mm"),
                        c.IpAddress
                    })
                    .ToListAsync();

                var entries = rawEntries.Select(c => new
                {
                    c.ClockEntryId,
                    c.employee,
                    type = DomainValueMapper.ToClockTypeApi(c.Type),
                    c.time,
                    ip = c.IpAddress
                });

                return Ok(entries);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving today's attendance");
                return StatusCode(500, new { message = "Error retrieving today's attendance" });
            }
        }

        // GET: api/attendance/employee/{employeeId}?date=...
        [HttpGet("employee/{employeeId}")]
        [Authorize]
        public async Task<IActionResult> GetAttendanceByEmployee(int employeeId, [FromQuery] string date = null)
        {
            try
            {
                var query = _context.ClockEntries.Where(c => c.EmployeeId == employeeId);
                if (!string.IsNullOrEmpty(date) && DateOnly.TryParse(date, out var filterDate))
                    query = query.Where(c => c.Date == filterDate);

                var rawEntries = await query
                    .OrderBy(c => c.Date)
                    .ThenBy(c => c.Time)
                    .Select(c => new
                    {
                        c.ClockEntryId,
                        c.Date,
                        time = c.Time.ToString("HH:mm"),
                        c.Type,
                        c.Observation
                    })
                    .ToListAsync();

                var entries = rawEntries.Select(c => new
                {
                    c.ClockEntryId,
                    c.Date,
                    c.time,
                    type = DomainValueMapper.ToClockTypeApi(c.Type),
                    c.Observation
                });

                return Ok(entries);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving attendance by employee");
                return StatusCode(500, new { message = "Error retrieving attendance records" });
            }
        }

        // GET: api/attendance?date=2025-11-02&employeeId=5&type=Check-In
        [HttpGet]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? date = null,
            [FromQuery] int? employeeId = null,
            [FromQuery] string? type = null)
        {
            try
            {
                var query = _context.ClockEntries
                    .Include(c => c.Employee)
                    .AsQueryable();

                if (!string.IsNullOrEmpty(date) && DateOnly.TryParse(date, out var filterDate))
                    query = query.Where(c => c.Date == filterDate);

                if (employeeId.HasValue)
                    query = query.Where(c => c.EmployeeId == employeeId.Value);

                if (!string.IsNullOrEmpty(type))
                {
                    var dbType = DomainValueMapper.ToClockTypeDb(type);
                    var apiType = DomainValueMapper.ToClockTypeApi(type);
                    query = query.Where(c => c.Type == dbType || c.Type == apiType);
                }

                var rawEntries = await query
                    .OrderByDescending(c => c.Date)
                    .ThenByDescending(c => c.Time)
                    .Select(c => new
                    {
                        c.ClockEntryId,
                        c.Date,
                        time = c.Time.ToString("HH:mm"),
                        c.Type,
                        c.IpAddress,
                        c.Observation,
                        employee = c.Employee.Name
                    })
                    .ToListAsync();

                var entries = rawEntries.Select(c => new
                {
                    c.ClockEntryId,
                    c.Date,
                    c.time,
                    type = DomainValueMapper.ToClockTypeApi(c.Type),
                    ip = c.IpAddress,
                    c.Observation,
                    c.employee
                });

                return Ok(entries);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving filtered attendance records");
                return StatusCode(500, new { message = "Error retrieving attendance records" });
            }
        }
    }

    public class RfidAttendanceRequest
    {
        public string RfidCode { get; set; }
        public string IP { get; set; }
    }
}
