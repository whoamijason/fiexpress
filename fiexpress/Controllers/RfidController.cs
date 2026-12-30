// ========================================
// FILE: Controllers/RfidController.cs
// RFID Card Management
// ========================================
using fiexpress.Data;
using fiexpress.Models;
using fiexpress.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace fiexpress.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    // [Authorize] // Commented for development
    public class RfidController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<RfidController> _logger;
        private readonly IRfidCaptureService _captureService;

        public RfidController(MyDbContext context, ILogger<RfidController> logger, IRfidCaptureService captureService)
        {
            _context = context;
            _logger = logger;
            _captureService = captureService;
        }

        // POST: api/rfid/capture/start
        [HttpPost("capture/start")]
        [Authorize(Roles = "Admin,Supervisor")]
        public IActionResult StartCapture([FromQuery] int duration = 30)
        {
            var supervisorId = int.Parse(User.FindFirst("SupervisorId")?.Value
                              ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value);
            _captureService.StartCapture(supervisorId, duration);
            return Ok(new { message = "Capture mode enabled", durationSeconds = duration });
        }

        // GET: api/rfid/capture/result
        [HttpGet("capture/result")]
        [Authorize(Roles = "Admin,Supervisor")]
        public IActionResult GetCaptureResult()
        {
            var supervisorId = int.Parse(User.FindFirst("SupervisorId")?.Value
                              ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value);
            var rfid = _captureService.GetLastCapturedRfid(supervisorId);
            return Ok(new { rfid });
        }

        // GET: api/rfid/capture/status
        [HttpGet("capture/status")]
        [Authorize(Roles = "Admin,Supervisor")]
        public IActionResult GetCaptureStatus()
        {
            var supervisorId = int.Parse(User.FindFirst("SupervisorId")?.Value
                              ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value);
            var active = _captureService.IsCaptureActive(supervisorId);
            return Ok(new { active });
        }

        // POST: api/rfid/capture/unknown (for ESP32)
        [HttpPost("capture/unknown")]
        [AllowAnonymous]
        public IActionResult CaptureUnknown([FromBody] CaptureRfidDto dto)
        {
            if (!string.IsNullOrWhiteSpace(dto.RfidCode))
            {
                _captureService.CaptureUnknownRfid(dto.RfidCode);
                return Ok(new { message = "RFID code captured for active supervisors" });
            }
            return BadRequest(new { message = "RFID code is required" });
        }

        // GET: api/rfid
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false)
        {
            try
            {
                var query = _context.RfidCards
                    .Include(r => r.Employee)
                        .ThenInclude(e => e.Department)
                    .AsQueryable();

                if (!includeInactive)
                {
                    query = query.Where(r => r.Active);
                }

                var rfidCards = await query
                    .Select(r => new
                    {
                        r.RfidCardId,
                        r.RfidCode,
                        r.AssignedDate,
                        r.Active,
                        employee = new
                        {
                            r.Employee.EmployeeId,
                            r.Employee.EmployeeCode,
                            r.Employee.Name,
                            r.Employee.Email,
                            r.Employee.PhotoUrl,
                            department = r.Employee.Department.Name
                        }
                    })
                    .OrderBy(r => r.employee.Name)
                    .ToListAsync();

                return Ok(rfidCards);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving RFID cards");
                return StatusCode(500, new { message = "Error retrieving RFID cards" });
            }
        }

        // GET: api/rfid/employee/{employeeId}
        [HttpGet("employee/{employeeId}")]
        public async Task<IActionResult> GetByEmployee(int employeeId)
        {
            try
            {
                var rfidCards = await _context.RfidCards
                    .Where(r => r.AssignedEmployeeId == employeeId)
                    .OrderByDescending(r => r.AssignedDate)
                    .ToListAsync();

                return Ok(rfidCards);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving cards for employee {Id}", employeeId);
                return StatusCode(500, new { message = "Error retrieving cards" });
            }
        }

        // GET: api/rfid/verify/{rfidCode}
        [HttpGet("verify/{rfidCode}")]
        [AllowAnonymous] // ESP32 device can verify cards without authentication
        public async Task<IActionResult> VerifyCard(string rfidCode)
        {
            try
            {
                var rfid = await _context.RfidCards
                    .Include(r => r.Employee)
                        .ThenInclude(e => e.Department)
                    .Include(r => r.Employee)
                        .ThenInclude(e => e.Role)
                    .FirstOrDefaultAsync(r => r.RfidCode == rfidCode && r.Active);

                if (rfid == null)
                {
                    return NotFound(new
                    {
                        message = "Card not found or inactive",
                        valid = false
                    });
                }

                if (!rfid.Employee.Active)
                {
                    return Ok(new
                    {
                        message = "Employee is inactive",
                        valid = false
                    });
                }

                return Ok(new
                {
                    message = "Valid card",
                    valid = true,
                    employee = new
                    {
                        rfid.Employee.EmployeeId,
                        rfid.Employee.EmployeeCode,
                        rfid.Employee.Name,
                        rfid.Employee.Email,
                        department = rfid.Employee.Department.Name,
                        role = rfid.Employee.Role.Name
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying card {Code}", rfidCode);
                return StatusCode(500, new { message = "Error verifying card" });
            }
        }

        // POST: api/rfid
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] RfidCreateDto dto)
        {
            try
            {
                // Validate unique RFID code
                if (await _context.RfidCards.AnyAsync(r => r.RfidCode == dto.RfidCode))
                {
                    return BadRequest(new { message = "RFID code already exists" });
                }

                // Validate employee exists
                var employee = await _context.Employees.FindAsync(dto.EmployeeId);
                if (employee == null)
                {
                    return BadRequest(new { message = "Employee does not exist" });
                }

                var rfid = new RfidCard
                {
                    RfidCode = dto.RfidCode,
                    AssignedEmployeeId = dto.EmployeeId,
                    AssignedDate = DateOnly.FromDateTime(DateTime.Now),
                    Active = true
                };

                _context.RfidCards.Add(rfid);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetAll), new { id = rfid.RfidCardId }, new
                {
                    message = "RFID card assigned successfully",
                    rfid.RfidCardId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating RFID card");
                return StatusCode(500, new { message = "Error creating RFID card" });
            }
        }

        // PUT: api/rfid/{id}
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] RfidUpdateDto dto)
        {
            try
            {
                var rfid = await _context.RfidCards.FindAsync(id);

                if (rfid == null)
                {
                    return NotFound(new { message = $"RFID card with ID {id} not found" });
                }

                // Validate unique code if changed
                if (dto.RfidCode != rfid.RfidCode &&
                    await _context.RfidCards.AnyAsync(r => r.RfidCode == dto.RfidCode && r.RfidCardId != id))
                {
                    return BadRequest(new { message = "RFID code already exists" });
                }

                rfid.RfidCode = dto.RfidCode;
                rfid.AssignedEmployeeId = dto.EmployeeId;

                await _context.SaveChangesAsync();

                return Ok(new { message = "RFID card updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating RFID card {Id}", id);
                return StatusCode(500, new { message = "Error updating RFID card" });
            }
        }

        // DELETE: api/rfid/{id}
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var rfid = await _context.RfidCards.FindAsync(id);

                if (rfid == null)
                {
                    return NotFound(new { message = $"RFID card with ID {id} not found" });
                }

                // Deactivate instead of hard-deleting
                rfid.Active = false;
                await _context.SaveChangesAsync();

                return Ok(new { message = "RFID card deactivated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deactivating RFID card {Id}", id);
                return StatusCode(500, new { message = "Error deactivating RFID card" });
            }
        }

        // PUT: api/rfid/{id}/activate
        [HttpPut("{id}/activate")]
        public async Task<IActionResult> Activate(int id)
        {
            try
            {
                var rfid = await _context.RfidCards.FindAsync(id);

                if (rfid == null)
                {
                    return NotFound(new { message = $"RFID card with ID {id} not found" });
                }

                rfid.Active = true;
                await _context.SaveChangesAsync();

                return Ok(new { message = "RFID card activated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activating RFID card {Id}", id);
                return StatusCode(500, new { message = "Error activating RFID card" });
            }
        }

        // GET: api/rfid/employees-without-card
        [HttpGet("employees-without-card")]
        public async Task<IActionResult> GetEmployeesWithoutCard()
        {
            try
            {
                // Retrieve IDs of employees who already have an active card
                var employeesWithCard = await _context.RfidCards
                    .Where(r => r.Active)
                    .Select(r => r.AssignedEmployeeId)
                    .ToListAsync();

                // Retrieve active employees without a card
                var employees = await _context.Employees
                    .Include(e => e.Department)
                    .Where(e => e.Active && !employeesWithCard.Contains(e.EmployeeId))
                    .Select(e => new
                    {
                        e.EmployeeId,
                        e.EmployeeCode,
                        e.Name,
                        e.Email,
                        department = e.Department.Name
                    })
                    .OrderBy(e => e.Name)
                    .ToListAsync();

                return Ok(employees);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving employees without a card");
                return StatusCode(500, new { message = "Error retrieving employees" });
            }
        }
    }

    // DTOs
    public class RfidCreateDto
    {
        [Required, MaxLength(50)]
        public string RfidCode { get; set; }

        [Required]
        public int EmployeeId { get; set; }
    }

    public class RfidUpdateDto
    {
        [Required, MaxLength(50)]
        public string RfidCode { get; set; }

        [Required]
        public int EmployeeId { get; set; }
    }

    public class CaptureRfidDto
    {
        public string RfidCode { get; set; }
    }
}
