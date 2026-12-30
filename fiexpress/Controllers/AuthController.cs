using fiexpress.Data;
using fiexpress.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace fiexpress.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<AuthController> _logger;

        public AuthController(MyDbContext context, ILogger<AuthController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // POST: api/auth/login
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            try
            {
                // Find active user by username
                var user = await _context.Users
                    .Include(u => u.Employee)
                        .ThenInclude(e => e.Role)
                    .Include(u => u.Employee)
                        .ThenInclude(e => e.Department)
                    .Include(u => u.Employee.Supervisor)
                    .FirstOrDefaultAsync(u => u.Username == request.Username && u.Active);

                if (user == null)
                {
                    return Unauthorized(new { message = "Invalid username or password" });
                }

                // TODO: Implement password hashing (bcrypt, etc.)
                if (user.Password != request.Password)
                {
                    return Unauthorized(new { message = "Invalid username or password" });
                }

                // Verify that the employee is active
                if (!user.Employee.Active)
                {
                    return Unauthorized(new { message = "Employee is inactive" });
                }

                // Update last login timestamp
                user.LastLogin = DateTime.Now;
                await _context.SaveChangesAsync();

                // Build session claims
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                    new Claim(ClaimTypes.Name, user.Username),
                    new Claim(ClaimTypes.Email, user.Employee.Email),
                    new Claim("EmployeeId", user.Employee.EmployeeId.ToString()),
                    new Claim("FullName", user.Employee.Name),
                    new Claim(ClaimTypes.Role, user.Employee.Role.Name)
                };

                // Check if the employee is a supervisor
                if (user.Employee.Supervisor != null)
                {
                    claims.Add(new Claim("IsSupervisor", "true"));
                    claims.Add(new Claim("SupervisorId", user.Employee.Supervisor.SupervisorId.ToString()));
                }

                var claimsIdentity = new ClaimsIdentity(claims, "CookieAuth");
                var claimsPrincipal = new ClaimsPrincipal(claimsIdentity);

                // Sign in
                await HttpContext.SignInAsync("CookieAuth", claimsPrincipal, new AuthenticationProperties
                {
                    IsPersistent = request.RememberMe,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
                });

                // Record audit log
                var auditLog = new AuditLog
                {
                    UserId = user.UserId,
                    Action = "LOGIN",
                    AffectedEntity = "User",
                    ActionDate = DateTime.Now,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                    Description = $"Successful login for {user.Username}"
                };
                _context.AuditLogs.Add(auditLog);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = "Login successful",
                    user = new
                    {
                        id = user.UserId,
                        username = user.Username,
                        name = user.Employee.Name,
                        email = user.Employee.Email,
                        role = user.Employee.Role.Name,
                        isSupervisor = user.Employee.Supervisor != null,
                        department = user.Employee.Department.Name
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during login");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        // POST: api/auth/logout
        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (!string.IsNullOrEmpty(userId))
                {
                    // Record audit log
                    var auditLog = new AuditLog
                    {
                        UserId = int.Parse(userId),
                        Action = "LOGOUT",
                        AffectedEntity = "User",
                        ActionDate = DateTime.Now,
                        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                        Description = "System logout"
                    };
                    _context.AuditLogs.Add(auditLog);
                    await _context.SaveChangesAsync();
                }

                await HttpContext.SignOutAsync("CookieAuth");
                return Ok(new { message = "Logout successful" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during logout");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        // GET: api/auth/verify
        [HttpGet("verify")]
        public IActionResult Verify()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return Ok(new { authenticated = true });
            }
            return Unauthorized(new { authenticated = false });
        }

        // GET: api/auth/current-user
        [HttpGet("current-user")]
        [Authorize]
        public async Task<IActionResult> CurrentUser()
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized();
                }

                var user = await _context.Users
                    .Include(u => u.Employee)
                        .ThenInclude(e => e.Role)
                    .Include(u => u.Employee.Department)
                    .Include(u => u.Employee.Supervisor)
                    .FirstOrDefaultAsync(u => u.UserId == int.Parse(userId));

                if (user == null)
                {
                    return NotFound(new { message = "User not found" });
                }

                return Ok(new
                {
                    id = user.UserId,
                    username = user.Username,
                    name = user.Employee.Name,
                    email = user.Employee.Email,
                    phone = user.Employee.Phone,
                    role = user.Employee.Role.Name,
                    department = user.Employee.Department.Name,
                    isSupervisor = user.Employee.Supervisor != null,
                    photoUrl = user.Employee.PhotoUrl
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving current user");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }
    }

    // DTOs
    public class LoginRequest
    {
        public string Username { get; set; }
        public string Password { get; set; }
        public bool RememberMe { get; set; }
    }
}
