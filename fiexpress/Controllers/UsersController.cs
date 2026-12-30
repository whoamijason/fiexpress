// ========================================
// FILE: Controllers/UsersController.cs
// Users CRUD
// ========================================
using fiexpress.Data;
using fiexpress.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace fiexpress.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    // [Authorize] // Commented for development
    public class UsersController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<UsersController> _logger;

        public UsersController(MyDbContext context, ILogger<UsersController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: api/users
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false)
        {
            try
            {
                var query = _context.Users
                    .Include(u => u.Employee)
                        .ThenInclude(e => e.Department)
                    .Include(u => u.Employee)
                        .ThenInclude(e => e.Role)
                    .AsQueryable();

                if (!includeInactive)
                {
                    query = query.Where(u => u.Active);
                }

                var users = await query
                    .Select(u => new
                    {
                        u.UserId,
                        u.Username,
                        u.Active,
                        u.LastLogin,
                        employee = new
                        {
                            u.Employee.EmployeeId,
                            u.Employee.Name,
                            u.Employee.Email,
                            u.Employee.PhotoUrl,
                            department = u.Employee.Department.Name,
                            role = u.Employee.Role.Name
                        }
                    })
                    .OrderBy(u => u.Username)
                    .ToListAsync();

                return Ok(users);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving users");
                return StatusCode(500, new { message = "Error retrieving users" });
            }
        }

        // GET: api/users/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var user = await _context.Users
                    .Include(u => u.Employee)
                        .ThenInclude(e => e.Department)
                    .Include(u => u.Employee)
                        .ThenInclude(e => e.Role)
                    .FirstOrDefaultAsync(u => u.UserId == id);

                if (user == null)
                {
                    return NotFound(new { message = $"User with ID {id} not found" });
                }

                return Ok(new
                {
                    user.UserId,
                    user.Username,
                    user.EmployeeId,
                    user.Active,
                    user.LastLogin,
                    employee = new
                    {
                        user.Employee.EmployeeId,
                        user.Employee.EmployeeCode,
                        user.Employee.Name,
                        user.Employee.Email,
                        user.Employee.Phone,
                        user.Employee.PhotoUrl,
                        department = user.Employee.Department.Name,
                        role = user.Employee.Role.Name
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user {Id}", id);
                return StatusCode(500, new { message = "Error retrieving user" });
            }
        }

        // GET: api/users/employees-without-user
        [HttpGet("employees-without-user")]
        public async Task<IActionResult> GetEmployeesWithoutUser()
        {
            try
            {
                // Retrieve IDs of employees who already have a user account
                var employeesWithUser = await _context.Users
                    .Select(u => u.EmployeeId)
                    .ToListAsync();

                // Retrieve active employees without a user account
                var employees = await _context.Employees
                    .Include(e => e.Department)
                    .Include(e => e.Role)
                    .Where(e => e.Active && !employeesWithUser.Contains(e.EmployeeId))
                    .Select(e => new
                    {
                        e.EmployeeId,
                        e.EmployeeCode,
                        e.Name,
                        e.Email,
                        department = e.Department.Name,
                        role = e.Role.Name
                    })
                    .OrderBy(e => e.Name)
                    .ToListAsync();

                return Ok(employees);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving employees without a user account");
                return StatusCode(500, new { message = "Error retrieving employees" });
            }
        }

        // POST: api/users
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] UserCreateDto dto)
        {
            try
            {
                // Validate unique username
                if (await _context.Users.AnyAsync(u => u.Username == dto.Username))
                {
                    return BadRequest(new { message = "Username already exists" });
                }

                // Validate employee exists and does not have a user account yet
                var employee = await _context.Employees.FindAsync(dto.EmployeeId);
                if (employee == null)
                {
                    return BadRequest(new { message = "Employee does not exist" });
                }

                if (await _context.Users.AnyAsync(u => u.EmployeeId == dto.EmployeeId))
                {
                    return BadRequest(new { message = "Employee already has an assigned user account" });
                }

                // TODO: Implement password hashing (bcrypt, etc.)
                var user = new User
                {
                    EmployeeId = dto.EmployeeId,
                    Username = dto.Username,
                    Password = dto.Password,
                    Active = true,
                    LastLogin = null
                };

                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetById), new { id = user.UserId }, new
                {
                    message = "User created successfully",
                    user.UserId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating user");
                return StatusCode(500, new { message = "Error creating user" });
            }
        }

        // PUT: api/users/{id}
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UserCreateDto dto)
        {
            try
            {
                var user = await _context.Users
                    .Include(u => u.Employee)
                    .FirstOrDefaultAsync(u => u.UserId == id);

                if (user == null)
                {
                    return NotFound(new { message = $"User with ID {id} not found" });
                }

                // Validate unique username if changed
                if (dto.Username != user.Username &&
                    await _context.Users.AnyAsync(u => u.Username == dto.Username && u.UserId != id))
                {
                    return BadRequest(new { message = "Username already exists" });
                }

                // Ensure assigned employee cannot be changed
                if (dto.EmployeeId != user.EmployeeId)
                {
                    return BadRequest(new { message = "Cannot change the employee assigned to this user" });
                }

                // Update fields
                user.Username = dto.Username;
                if (!string.IsNullOrWhiteSpace(dto.Password))
                {
                    // TODO: Hash password in production
                    user.Password = dto.Password;
                }
                user.Active = true;

                await _context.SaveChangesAsync();
                return Ok(new { message = "User updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating user {Id}", id);
                return StatusCode(500, new { message = "Error updating user" });
            }
        }

        // PUT: api/users/{id}/change-password
        [HttpPut("{id}/change-password")]
        public async Task<IActionResult> ChangePassword(int id, [FromBody] ChangePasswordDto dto)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);

                if (user == null)
                {
                    return NotFound(new { message = $"User with ID {id} not found" });
                }

                // TODO: Validate current password and hash the new one
                user.Password = dto.NewPassword;

                await _context.SaveChangesAsync();

                return Ok(new { message = "Password updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error changing password for user {Id}", id);
                return StatusCode(500, new { message = "Error changing password" });
            }
        }

        // DELETE: api/users/{id}
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);

                if (user == null)
                {
                    return NotFound(new { message = $"User with ID {id} not found" });
                }

                // Deactivate instead of deleting
                user.Active = false;
                await _context.SaveChangesAsync();

                return Ok(new { message = "User deactivated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deactivating user {Id}", id);
                return StatusCode(500, new { message = "Error deactivating user" });
            }
        }

        // PUT: api/users/{id}/activate
        [HttpPut("{id}/activate")]
        public async Task<IActionResult> Activate(int id)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);

                if (user == null)
                {
                    return NotFound(new { message = $"User with ID {id} not found" });
                }

                user.Active = true;
                await _context.SaveChangesAsync();

                return Ok(new { message = "User activated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activating user {Id}", id);
                return StatusCode(500, new { message = "Error activating user" });
            }
        }
    }

    // DTOs
    public class UserCreateDto
    {
        [Required]
        public int EmployeeId { get; set; }

        [Required, MaxLength(50)]
        public string Username { get; set; }

        [Required, MinLength(6), MaxLength(35)]
        public string Password { get; set; }
    }

    public class UserUpdateDto
    {
        [Required, MaxLength(50)]
        public string Username { get; set; }

        [MaxLength(35)]
        public string Password { get; set; } // Optional when editing

        public bool Active { get; set; }
    }

    public class ChangePasswordDto
    {
        [Required, MinLength(6), MaxLength(35)]
        public string NewPassword { get; set; }
    }
}
