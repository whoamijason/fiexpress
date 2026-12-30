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
    public class ShiftsController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<ShiftsController> _logger;

        public ShiftsController(MyDbContext context, ILogger<ShiftsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: api/shifts
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false)
        {
            try
            {
                var query = _context.Shifts.AsQueryable();

                if (!includeInactive)
                {
                    query = query.Where(s => s.Active);
                }

                var shifts = await query
                    .OrderBy(s => s.StartTime)
                    .ToListAsync();

                return Ok(shifts);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving shifts");
                return StatusCode(500, new { message = "Error retrieving shifts" });
            }
        }

        // GET: api/shifts/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var shift = await _context.Shifts.FindAsync(id);

                if (shift == null)
                {
                    return NotFound(new { message = $"Shift with ID {id} not found" });
                }

                return Ok(shift);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving shift {Id}", id);
                return StatusCode(500, new { message = "Error retrieving shift" });
            }
        }

        // POST: api/shifts
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create([FromBody] ShiftCreateDto dto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors)
                                                .Select(e => e.ErrorMessage)
                                                .ToList();
                    _logger.LogWarning($"Validation failed: {string.Join(", ", errors)}");
                    return BadRequest(new { message = "Invalid data", errors });
                }

                // Validate unique shift name
                if (await _context.Shifts.AnyAsync(s => s.Name == dto.Name))
                {
                    return BadRequest(new { message = "A shift with this name already exists" });
                }

                // Parse time strings into TimeOnly
                if (!TimeOnly.TryParse(dto.StartTime, out TimeOnly startTime))
                {
                    return BadRequest(new { message = "Invalid start time format" });
                }

                if (!TimeOnly.TryParse(dto.EndTime, out TimeOnly endTime))
                {
                    return BadRequest(new { message = "Invalid end time format" });
                }

                // Validate end time is after start time
                if (endTime <= startTime)
                {
                    return BadRequest(new { message = "End time must be after start time" });
                }

                // Validate at least one working day is selected
                if (!dto.Monday && !dto.Tuesday && !dto.Wednesday && !dto.Thursday &&
                    !dto.Friday && !dto.Saturday && !dto.Sunday)
                {
                    return BadRequest(new { message = "Select at least one working day" });
                }

                var shift = new Shift
                {
                    Name = dto.Name.Trim(),
                    StartTime = startTime,
                    EndTime = endTime,
                    ToleranceMinutes = dto.ToleranceMinutes,
                    Monday = dto.Monday,
                    Tuesday = dto.Tuesday,
                    Wednesday = dto.Wednesday,
                    Thursday = dto.Thursday,
                    Friday = dto.Friday,
                    Saturday = dto.Saturday,
                    Sunday = dto.Sunday,
                    Active = true
                };

                _context.Shifts.Add(shift);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Shift created: {shift.Name} (ID: {shift.ShiftId})");

                return CreatedAtAction(nameof(GetById), new { id = shift.ShiftId }, new
                {
                    message = "Shift created successfully",
                    shift.ShiftId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating shift");
                return StatusCode(500, new
                {
                    message = "Internal error while creating shift",
                    detail = ex.Message
                });
            }
        }

        // PUT: api/shifts/{id}
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(int id, [FromBody] ShiftCreateDto dto)
        {
            try
            {
                var shift = await _context.Shifts.FindAsync(id);

                if (shift == null)
                {
                    return NotFound(new { message = $"Shift with ID {id} not found" });
                }

                if (!ModelState.IsValid)
                {
                    return BadRequest(new { message = "Invalid data" });
                }

                // Validate unique name if changed
                if (dto.Name != shift.Name &&
                    await _context.Shifts.AnyAsync(s => s.Name == dto.Name && s.ShiftId != id))
                {
                    return BadRequest(new { message = "A shift with this name already exists" });
                }

                // Parse time strings into TimeOnly
                if (!TimeOnly.TryParse(dto.StartTime, out TimeOnly startTime))
                {
                    return BadRequest(new { message = "Invalid start time format" });
                }

                if (!TimeOnly.TryParse(dto.EndTime, out TimeOnly endTime))
                {
                    return BadRequest(new { message = "Invalid end time format" });
                }

                // Validate end time is after start time
                if (endTime <= startTime)
                {
                    return BadRequest(new { message = "End time must be after start time" });
                }

                // Validate at least one working day is selected
                if (!dto.Monday && !dto.Tuesday && !dto.Wednesday && !dto.Thursday &&
                    !dto.Friday && !dto.Saturday && !dto.Sunday)
                {
                    return BadRequest(new { message = "Select at least one working day" });
                }

                // Update shift
                shift.Name = dto.Name.Trim();
                shift.StartTime = startTime;
                shift.EndTime = endTime;
                shift.ToleranceMinutes = dto.ToleranceMinutes;
                shift.Monday = dto.Monday;
                shift.Tuesday = dto.Tuesday;
                shift.Wednesday = dto.Wednesday;
                shift.Thursday = dto.Thursday;
                shift.Friday = dto.Friday;
                shift.Saturday = dto.Saturday;
                shift.Sunday = dto.Sunday;
                shift.Active = dto.Active;

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Shift updated: {shift.Name} (ID: {shift.ShiftId})");

                return Ok(new { message = "Shift updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating shift {Id}", id);
                return StatusCode(500, new
                {
                    message = "Internal error while updating shift",
                    detail = ex.Message
                });
            }
        }

        // DELETE: api/shifts/{id}
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var shift = await _context.Shifts.FindAsync(id);

                if (shift == null)
                {
                    return NotFound(new { message = $"Shift with ID {id} not found" });
                }

                // Check if assigned to active schedules
                var hasActiveSchedules = await _context.Schedules
                    .AnyAsync(s => s.ShiftId == id && s.Active);

                if (hasActiveSchedules)
                {
                    return BadRequest(new
                    {
                        message = "Cannot deactivate a shift assigned to active schedules"
                    });
                }

                // Deactivate instead of deleting
                shift.Active = false;
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Shift deactivated: {shift.Name} (ID: {shift.ShiftId})");

                return Ok(new { message = "Shift deactivated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deactivating shift {Id}", id);
                return StatusCode(500, new { message = "Error deactivating shift" });
            }
        }

        // PUT: api/shifts/{id}/activate
        [HttpPut("{id}/activate")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Activate(int id)
        {
            try
            {
                var shift = await _context.Shifts.FindAsync(id);

                if (shift == null)
                {
                    return NotFound(new { message = $"Shift with ID {id} not found" });
                }

                if (shift.Active)
                {
                    return BadRequest(new { message = "Shift is already active" });
                }

                shift.Active = true;
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Shift activated: {shift.Name} (ID: {shift.ShiftId})");

                return Ok(new { message = "Shift activated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activating shift {Id}", id);
                return StatusCode(500, new { message = "Error activating shift" });
            }
        }
    }

    // DTOs for Shifts
    public class ShiftCreateDto
    {
        public string Name { get; set; }
        public string StartTime { get; set; }
        public string EndTime { get; set; }
        public int ToleranceMinutes { get; set; }
        public bool Monday { get; set; }
        public bool Tuesday { get; set; }
        public bool Wednesday { get; set; }
        public bool Thursday { get; set; }
        public bool Friday { get; set; }
        public bool Saturday { get; set; }
        public bool Sunday { get; set; }
        public bool Active { get; set; }
    }
}
