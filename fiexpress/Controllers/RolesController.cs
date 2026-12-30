// ========================================
// FILE: Controllers/RolesController.cs
// Roles CRUD
// ========================================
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
    public class RolesController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<RolesController> _logger;

        public RolesController(MyDbContext context, ILogger<RolesController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: api/roles
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false)
        {
            try
            {
                var query = _context.Roles.AsQueryable();

                if (!includeInactive)
                {
                    query = query.Where(r => r.Active);
                }

                var roles = await query
                    .OrderBy(r => r.Name)
                    .ToListAsync();

                return Ok(roles);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving roles");
                return StatusCode(500, new { message = "Error retrieving roles" });
            }
        }

        // GET: api/roles/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var role = await _context.Roles.FindAsync(id);

                if (role == null)
                {
                    return NotFound(new { message = $"Role with ID {id} not found" });
                }

                return Ok(role);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving role {Id}", id);
                return StatusCode(500, new { message = "Error retrieving role" });
            }
        }

        // POST: api/roles
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create([FromBody] RoleDto dto)
        {
            try
            {
                // Validate unique role name
                if (await _context.Roles.AnyAsync(r => r.Name == dto.Name))
                {
                    return BadRequest(new { message = "Role name already exists" });
                }

                var role = new Role
                {
                    Name = dto.Name,
                    Description = dto.Description,
                    Active = true
                };

                _context.Roles.Add(role);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetById), new { id = role.RoleId }, new
                {
                    message = "Role created successfully",
                    role.RoleId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating role");
                return StatusCode(500, new { message = "Error creating role" });
            }
        }

        // PUT: api/roles/{id}
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(int id, [FromBody] RoleDto dto)
        {
            try
            {
                var role = await _context.Roles.FindAsync(id);

                if (role == null)
                {
                    return NotFound(new { message = $"Role with ID {id} not found" });
                }

                // Validate unique name if changed
                if (dto.Name != role.Name &&
                    await _context.Roles.AnyAsync(r => r.Name == dto.Name && r.RoleId != id))
                {
                    return BadRequest(new { message = "Role name already exists" });
                }

                role.Name = dto.Name;
                role.Description = dto.Description;

                await _context.SaveChangesAsync();

                return Ok(new { message = "Role updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating role {Id}", id);
                return StatusCode(500, new { message = "Error updating role" });
            }
        }

        // PUT: api/roles/{id}/activate
        [HttpPut("{id}/activate")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Activate(int id)
        {
            try
            {
                var role = await _context.Roles.FindAsync(id);

                if (role == null)
                {
                    return NotFound(new { message = $"Role with ID {id} not found" });
                }

                if (role.Active)
                {
                    return BadRequest(new { message = "Role is already active" });
                }

                role.Active = true;
                await _context.SaveChangesAsync();

                // Record audit log
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(userId, out int parsedUserId))
                {
                    var auditLog = new AuditLog
                    {
                        UserId = parsedUserId,
                        Action = "ACTIVATE_ROLE",
                        AffectedEntity = "Role",
                        ActionDate = DateTime.Now,
                        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                        Description = $"Role activated: {role.Name}"
                    };
                    _context.AuditLogs.Add(auditLog);
                    await _context.SaveChangesAsync();
                }

                return Ok(new { message = "Role activated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activating role {Id}", id);
                return StatusCode(500, new { message = "Error activating role" });
            }
        }

        // DELETE: api/roles/{id}
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var role = await _context.Roles.FindAsync(id);

                if (role == null)
                {
                    return NotFound(new { message = $"Role with ID {id} not found" });
                }

                // Check for active assigned employees
                var hasEmployees = await _context.Employees.AnyAsync(e => e.RoleId == id && e.Active);

                if (hasEmployees)
                {
                    return BadRequest(new { message = "Cannot deactivate a role with active employees" });
                }

                role.Active = false;
                await _context.SaveChangesAsync();

                return Ok(new { message = "Role deactivated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deactivating role {Id}", id);
                return StatusCode(500, new { message = "Error deactivating role" });
            }
        }
    }

    // DTO for Roles
    public class RoleDto
    {
        public string Name { get; set; }
        public string Description { get; set; }
    }
}
