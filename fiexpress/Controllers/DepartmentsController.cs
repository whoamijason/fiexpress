using fiexpress.Data;
using fiexpress.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace fiexpress.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class DepartmentsController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<DepartmentsController> _logger;

        public DepartmentsController(MyDbContext context, ILogger<DepartmentsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: api/departments
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false)
        {
            try
            {
                var query = _context.Departments.AsQueryable();

                if (!includeInactive)
                {
                    query = query.Where(d => d.Active);
                }

                var departments = await query
                    .Select(d => new
                    {
                        d.DepartmentId,
                        d.Name,
                        d.Code,
                        d.Active,
                        d.CreatedAt,
                        totalEmployees = d.Employees.Count(e => e.Active)
                    })
                    .OrderBy(d => d.Name)
                    .ToListAsync();

                return Ok(departments);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving departments");
                return StatusCode(500, new { message = "Error retrieving departments" });
            }
        }

        // GET: api/departments/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var department = await _context.Departments
                    .Include(d => d.Employees.Where(e => e.Active))
                    .Include(d => d.Supervisors.Where(s => s.Active))
                    .FirstOrDefaultAsync(d => d.DepartmentId == id);

                if (department == null)
                {
                    return NotFound(new { message = $"Department with ID {id} not found" });
                }

                return Ok(new
                {
                    department.DepartmentId,
                    department.Name,
                    department.Code,
                    department.Active,
                    department.CreatedAt,
                    totalEmployees = department.Employees.Count,
                    totalSupervisors = department.Supervisors.Count
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving department {Id}", id);
                return StatusCode(500, new { message = "Error retrieving department" });
            }
        }

        // POST: api/departments
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create([FromBody] DepartmentCreateDto dto)
        {
            try
            {
                // Validate unique code
                if (await _context.Departments.AnyAsync(d => d.Code == dto.Code))
                {
                    return BadRequest(new { message = "Department code already exists" });
                }

                var department = new Department
                {
                    Name = dto.Name,
                    Code = dto.Code,
                    Active = true,
                    CreatedAt = DateTime.Now
                };

                _context.Departments.Add(department);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetById), new { id = department.DepartmentId }, new
                {
                    message = "Department created successfully",
                    department.DepartmentId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating department");
                return StatusCode(500, new { message = "Error creating department" });
            }
        }

        // PUT: api/departments/{id}
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(int id, [FromBody] DepartmentUpdateDto dto)
        {
            try
            {
                var department = await _context.Departments.FindAsync(id);

                if (department == null)
                {
                    return NotFound(new { message = $"Department with ID {id} not found" });
                }

                department.Name = dto.Name;
                await _context.SaveChangesAsync();

                return Ok(new { message = "Department updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating department {Id}", id);
                return StatusCode(500, new { message = "Error updating department" });
            }
        }

        // PUT: api/departments/{id}/activate
        [HttpPut("{id}/activate")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Activate(int id)
        {
            try
            {
                var department = await _context.Departments.FindAsync(id);

                if (department == null)
                {
                    return NotFound(new { message = $"Department with ID {id} not found" });
                }

                if (department.Active)
                {
                    return BadRequest(new { message = "Department is already active" });
                }

                department.Active = true;
                await _context.SaveChangesAsync();

                // Record audit log
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(userId, out int parsedUserId))
                {
                    var auditLog = new AuditLog
                    {
                        UserId = parsedUserId,
                        Action = "ACTIVATE_DEPARTMENT",
                        AffectedEntity = "Department",
                        ActionDate = DateTime.Now,
                        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                        Description = $"Department activated: {department.Name}"
                    };
                    _context.AuditLogs.Add(auditLog);
                    await _context.SaveChangesAsync();
                }

                return Ok(new { message = "Department activated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activating department {Id}", id);
                return StatusCode(500, new { message = "Error activating department" });
            }
        }

        // DELETE: api/departments/{id}
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var department = await _context.Departments.FindAsync(id);

                if (department == null)
                {
                    return NotFound(new { message = $"Department with ID {id} not found" });
                }

                // Check for active employees
                var hasEmployees = await _context.Employees
                    .AnyAsync(e => e.DepartmentId == id && e.Active);

                if (hasEmployees)
                {
                    return BadRequest(new { message = "Cannot deactivate a department with active employees" });
                }

                department.Active = false;
                await _context.SaveChangesAsync();

                return Ok(new { message = "Department deactivated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deactivating department {Id}", id);
                return StatusCode(500, new { message = "Error deactivating department" });
            }
        }
    }

    // DTOs for Departments
    public class DepartmentCreateDto
    {
        public string Name { get; set; }
        public string Code { get; set; }
    }

    public class DepartmentUpdateDto
    {
        public string Name { get; set; }
    }
}
