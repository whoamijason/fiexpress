using fiexpress.Data;
using fiexpress.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace fiexpress.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class SchedulesController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<SchedulesController> _logger;

        public SchedulesController(MyDbContext context, ILogger<SchedulesController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: api/schedules
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var schedules = await _context.Schedules
                    .Include(s => s.Employee)
                    .Include(s => s.Shift)
                    .Select(s => new
                    {
                        s.ScheduleId,
                        s.StartDate,
                        s.EndDate,
                        s.Active,
                        employee = new
                        {
                            s.Employee.EmployeeId,
                            s.Employee.Name,
                            s.Employee.EmployeeCode,
                            s.Employee.PhotoUrl
                        },
                        shift = new
                        {
                            s.Shift.ShiftId,
                            s.Shift.Name,
                            s.Shift.StartTime,
                            s.Shift.EndTime,
                            s.Shift.ToleranceMinutes,
                            s.Shift.Monday,
                            s.Shift.Tuesday,
                            s.Shift.Wednesday,
                            s.Shift.Thursday,
                            s.Shift.Friday,
                            s.Shift.Saturday,
                            s.Shift.Sunday
                        }
                    })
                    .OrderByDescending(s => s.StartDate)
                    .ToListAsync();

                return Ok(schedules);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving schedules");
                return StatusCode(500, new { message = "Error retrieving schedules" });
            }
        }

        // GET: api/schedules/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var schedule = await _context.Schedules
                    .Include(s => s.Employee)
                    .Include(s => s.Shift)
                    .FirstOrDefaultAsync(s => s.ScheduleId == id);

                if (schedule == null)
                {
                    return NotFound(new { message = $"Schedule with ID {id} not found" });
                }

                return Ok(new
                {
                    schedule.ScheduleId,
                    schedule.StartDate,
                    schedule.EndDate,
                    schedule.Active,
                    employeeId = schedule.EmployeeId,
                    shiftId = schedule.ShiftId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving schedule {Id}", id);
                return StatusCode(500, new { message = "Error retrieving schedule" });
            }
        }

        // POST: api/schedules
        [HttpPost]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> Create([FromBody] ScheduleCreateDto dto)
        {
            try
            {
                // Validate employee exists and is active
                var employee = await _context.Employees.FindAsync(dto.EmployeeId);
                if (employee == null || !employee.Active)
                {
                    return BadRequest(new { message = "Employee does not exist or is inactive" });
                }

                // Validate shift exists and is active
                var shift = await _context.Shifts.FindAsync(dto.ShiftId);
                if (shift == null || !shift.Active)
                {
                    return BadRequest(new { message = "Shift does not exist or is inactive" });
                }

                // Deactivate previous active schedules for this employee
                var activeSchedules = await _context.Schedules
                    .Where(s => s.EmployeeId == dto.EmployeeId && s.Active)
                    .ToListAsync();

                foreach (var s in activeSchedules)
                {
                    s.Active = false;
                    if (dto.StartDate > s.StartDate)
                    {
                        s.EndDate = dto.StartDate.AddDays(-1);
                    }
                }

                // Create new schedule
                var schedule = new Schedule
                {
                    EmployeeId = dto.EmployeeId,
                    ShiftId = dto.ShiftId,
                    StartDate = dto.StartDate,
                    EndDate = dto.EndDate,
                    Active = true
                };

                _context.Schedules.Add(schedule);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = "Schedule assigned successfully",
                    schedule.ScheduleId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating schedule");
                return StatusCode(500, new { message = "Error creating schedule" });
            }
        }

        // PUT: api/schedules/{id}
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> Update(int id, [FromBody] ScheduleUpdateDto dto)
        {
            try
            {
                var schedule = await _context.Schedules.FindAsync(id);

                if (schedule == null)
                {
                    return NotFound(new { message = $"Schedule with ID {id} not found" });
                }

                // Validate employee exists and is active
                var employee = await _context.Employees.FindAsync(dto.EmployeeId);
                if (employee == null || !employee.Active)
                {
                    return BadRequest(new { message = "Employee does not exist or is inactive" });
                }

                // Validate shift exists and is active
                var shift = await _context.Shifts.FindAsync(dto.ShiftId);
                if (shift == null || !shift.Active)
                {
                    return BadRequest(new { message = "Shift does not exist or is inactive" });
                }

                // Update schedule
                schedule.EmployeeId = dto.EmployeeId;
                schedule.ShiftId = dto.ShiftId;
                schedule.StartDate = dto.StartDate;
                schedule.EndDate = dto.EndDate;
                schedule.Active = dto.Active;

                await _context.SaveChangesAsync();

                return Ok(new { message = "Schedule updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating schedule {Id}", id);
                return StatusCode(500, new { message = "Error updating schedule" });
            }
        }

        // DELETE: api/schedules/{id}
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var schedule = await _context.Schedules
                    .Include(s => s.Employee)
                    .FirstOrDefaultAsync(s => s.ScheduleId == id);

                if (schedule == null)
                {
                    return NotFound(new { message = $"Schedule with ID {id} not found" });
                }

                _context.Schedules.Remove(schedule);
                await _context.SaveChangesAsync();

                return Ok(new { message = "Schedule deleted successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting schedule {Id}", id);
                return StatusCode(500, new { message = "Error deleting schedule" });
            }
        }

        // GET: api/schedules/employee/{employeeId}
        [HttpGet("employee/{employeeId}")]
        public async Task<IActionResult> GetByEmployee(int employeeId)
        {
            try
            {
                var schedules = await _context.Schedules
                    .Include(s => s.Shift)
                    .Where(s => s.EmployeeId == employeeId)
                    .OrderByDescending(s => s.StartDate)
                    .Select(s => new
                    {
                        s.ScheduleId,
                        s.StartDate,
                        s.EndDate,
                        s.Active,
                        shift = new
                        {
                            s.Shift.ShiftId,
                            s.Shift.Name,
                            s.Shift.StartTime,
                            s.Shift.EndTime,
                            s.Shift.Monday,
                            s.Shift.Tuesday,
                            s.Shift.Wednesday,
                            s.Shift.Thursday,
                            s.Shift.Friday,
                            s.Shift.Saturday,
                            s.Shift.Sunday
                        }
                    })
                    .ToListAsync();

                return Ok(schedules);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving schedules for employee {Id}", employeeId);
                return StatusCode(500, new { message = "Error retrieving schedules" });
            }
        }

        // GET: api/schedules/active/employee/{employeeId}
        [HttpGet("active/employee/{employeeId}")]
        public async Task<IActionResult> GetActiveSchedule(int employeeId)
        {
            try
            {
                var today = DateOnly.FromDateTime(DateTime.Now);

                var schedule = await _context.Schedules
                    .Include(s => s.Shift)
                    .Where(s => s.EmployeeId == employeeId &&
                               s.Active &&
                               s.StartDate <= today &&
                               (s.EndDate == null || s.EndDate >= today))
                    .FirstOrDefaultAsync();

                if (schedule == null)
                {
                    return NotFound(new { message = "Employee does not have an active schedule" });
                }

                return Ok(new
                {
                    schedule.ScheduleId,
                    schedule.StartDate,
                    schedule.EndDate,
                    shift = new
                    {
                        schedule.Shift.ShiftId,
                        schedule.Shift.Name,
                        schedule.Shift.StartTime,
                        schedule.Shift.EndTime,
                        schedule.Shift.ToleranceMinutes,
                        schedule.Shift.Monday,
                        schedule.Shift.Tuesday,
                        schedule.Shift.Wednesday,
                        schedule.Shift.Thursday,
                        schedule.Shift.Friday,
                        schedule.Shift.Saturday,
                        schedule.Shift.Sunday
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving active schedule for employee {Id}", employeeId);
                return StatusCode(500, new { message = "Error retrieving schedule" });
            }
        }
    }

    // DTOs for Schedules
    public class ScheduleCreateDto
    {
        public int EmployeeId { get; set; }
        public int ShiftId { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
    }

    public class ScheduleUpdateDto
    {
        public int EmployeeId { get; set; }
        public int ShiftId { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public bool Active { get; set; }
    }
}
