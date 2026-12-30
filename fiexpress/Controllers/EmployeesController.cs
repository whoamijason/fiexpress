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
    public class EmployeesController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<EmployeesController> _logger;
        private readonly IConfiguration _configuration;

        public EmployeesController(MyDbContext context, ILogger<EmployeesController> logger, IConfiguration configuration)
        {
            _context = context;
            _logger = logger;
            _configuration = configuration;
        }

        // GET: api/employees
        [HttpGet]
        public async Task<IActionResult> GetEmployees([FromQuery] bool includeInactive = false)
        {
            try
            {
                var query = _context.Employees
                    .Include(e => e.Department)
                    .Include(e => e.Role)
                    .AsQueryable();

                if (!includeInactive)
                {
                    query = query.Where(e => e.Active);
                }

                var employees = await query
                    .Select(e => new
                    {
                        e.EmployeeId,
                        e.EmployeeCode,
                        e.Name,
                        e.Email,
                        e.Phone,
                        e.Active,
                        hireDate = e.HireDate.ToString("yyyy-MM-dd"),
                        terminationDate = e.TerminationDate.HasValue ? e.TerminationDate.Value.ToString("yyyy-MM-dd") : null,
                        birthDate = e.BirthDate.ToString("yyyy-MM-dd"),
                        e.PhotoUrl,
                        department = e.Department.Name,
                        role = e.Role.Name,
                        hasUser = e.User != null,
                        isSupervisor = e.Supervisor != null
                    })
                    .OrderBy(e => e.Name)
                    .ToListAsync();

                return Ok(employees);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving employees");
                return StatusCode(500, new { message = "Error retrieving employees", error = ex.Message });
            }
        }

        // GET: api/employees/{id}
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetEmployee(int id)
        {
            try
            {
                var employee = await _context.Employees
                    .Include(e => e.Department)
                    .Include(e => e.Role)
                    .Where(e => e.EmployeeId == id)
                    .Select(e => new
                    {
                        e.EmployeeId,
                        e.EmployeeCode,
                        e.Name,
                        e.Email,
                        e.Phone,
                        birthDate = e.BirthDate.ToString("yyyy-MM-dd"),
                        hireDate = e.HireDate.ToString("yyyy-MM-dd"),
                        terminationDate = e.TerminationDate.HasValue ? e.TerminationDate.Value.ToString("yyyy-MM-dd") : null,
                        e.PhotoUrl,
                        e.Active,
                        department = new { e.Department.DepartmentId, e.Department.Name },
                        role = new { e.Role.RoleId, e.Role.Name }
                    })
                    .FirstOrDefaultAsync();

                if (employee == null)
                {
                    return NotFound(new { message = "Employee not found" });
                }

                return Ok(employee);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving employee {Id}", id);
                return StatusCode(500, new { message = "Error retrieving employee" });
            }
        }

        // POST: api/employees - With automatic avatar generation
        [HttpPost]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> CreateEmployee([FromBody] EmployeeCreateDto dto)
        {
            SqlConnection connection = null;
            try
            {
                _logger.LogInformation("DTO received: {@Dto}", dto);

                // Basic validations
                if (string.IsNullOrWhiteSpace(dto.EmployeeCode))
                    return BadRequest(new { message = "Employee code is required" });

                if (string.IsNullOrWhiteSpace(dto.Name))
                    return BadRequest(new { message = "Name is required" });

                if (string.IsNullOrWhiteSpace(dto.Email))
                    return BadRequest(new { message = "Email is required" });

                // Validate unique employee code
                if (await _context.Employees.AnyAsync(e => e.EmployeeCode == dto.EmployeeCode))
                {
                    return BadRequest(new { message = "Employee code already exists" });
                }

                // Validate unique email
                if (await _context.Employees.AnyAsync(e => e.Email == dto.Email))
                {
                    return BadRequest(new { message = "Email already exists" });
                }

                // Validate department
                var department = await _context.Departments
                    .FirstOrDefaultAsync(d => d.DepartmentId == dto.DepartmentId && d.Active);

                if (department == null)
                {
                    return BadRequest(new { message = "Department does not exist or is inactive" });
                }

                // Validate role
                var role = await _context.Roles
                    .FirstOrDefaultAsync(r => r.RoleId == dto.RoleId && r.Active);

                if (role == null)
                {
                    return BadRequest(new { message = "Role does not exist or is inactive" });
                }

                // Safe date parsing
                if (!DateOnly.TryParse(dto.BirthDate, out DateOnly birthDate))
                {
                    return BadRequest(new { message = "Invalid birth date format. Use YYYY-MM-DD" });
                }

                if (!DateOnly.TryParse(dto.HireDate, out DateOnly hireDate))
                {
                    return BadRequest(new { message = "Invalid hire date format. Use YYYY-MM-DD" });
                }

                // Validate reasonable birth date
                if (birthDate > DateOnly.FromDateTime(DateTime.Now.AddYears(-14)))
                {
                    return BadRequest(new { message = "Employee must be at least 14 years old" });
                }

                // Generate automatic initials avatar if none provided
                string photoUrl = dto.PhotoUrl?.Trim();
                if (string.IsNullOrWhiteSpace(photoUrl))
                {
                    photoUrl = GenerateAvatarUrl(dto.Name);
                    _logger.LogInformation("Avatar automatically generated: {AvatarUrl}", photoUrl);
                }

                // Direct SQL insert targeting the physical SQL Server table and column names
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                var sql = @"
                    INSERT INTO empleado (
                        idDepartamento, idRol, codigo_empleado, nombre, email, telefono,
                        fecha_nacimiento, fecha_ingreso, foto_url, activo
                    ) VALUES (
                        @DepartmentId, @RoleId, @EmployeeCode, @Name, @Email, @Phone,
                        @BirthDate, @HireDate, @PhotoUrl, 1
                    );
                    SELECT SCOPE_IDENTITY();";

                using var command = new SqlCommand(sql, connection);
                command.Parameters.AddWithValue("@DepartmentId", dto.DepartmentId);
                command.Parameters.AddWithValue("@RoleId", dto.RoleId);
                command.Parameters.AddWithValue("@EmployeeCode", dto.EmployeeCode.Trim());
                command.Parameters.AddWithValue("@Name", dto.Name.Trim());
                command.Parameters.AddWithValue("@Email", dto.Email.Trim().ToLower());
                command.Parameters.AddWithValue("@Phone", dto.Phone.Trim());
                command.Parameters.AddWithValue("@BirthDate", birthDate);
                command.Parameters.AddWithValue("@HireDate", hireDate);
                command.Parameters.AddWithValue("@PhotoUrl", photoUrl);

                _logger.LogInformation("Executing direct SQL INSERT - active = 1");

                var newId = await command.ExecuteScalarAsync();
                var employeeId = Convert.ToInt32(newId);

                _logger.LogInformation("Employee created successfully with ID: {Id}", employeeId);

                // Record audit log
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(userId, out int parsedUserId))
                {
                    var auditLog = new AuditLog
                    {
                        UserId = parsedUserId,
                        Action = "CREATE_EMPLOYEE",
                        AffectedEntity = "Employee",
                        ActionDate = DateTime.Now,
                        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                        Description = $"Employee created: {dto.Name} ({dto.EmployeeCode})"
                    };
                    _context.AuditLogs.Add(auditLog);
                    await _context.SaveChangesAsync();
                }

                return Ok(new
                {
                    message = "Employee created successfully",
                    id = employeeId,
                    avatarGenerated = string.IsNullOrWhiteSpace(dto.PhotoUrl)
                });
            }
            catch (SqlException sqlEx)
            {
                _logger.LogError(sqlEx, "SQL error while creating employee");
                return StatusCode(500, new
                {
                    message = "Database error while creating employee",
                    error = sqlEx.Message,
                    errorNumber = sqlEx.Number
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating employee");
                return StatusCode(500, new
                {
                    message = "Error creating employee",
                    error = ex.Message
                });
            }
            finally
            {
                connection?.Close();
                connection?.Dispose();
            }
        }

        // PUT: api/employees/{id}
        [HttpPut("{id:int}")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> UpdateEmployee(int id, [FromBody] EmployeeUpdateDto dto)
        {
            try
            {
                var employee = await _context.Employees.FindAsync(id);
                if (employee == null)
                {
                    return NotFound(new { message = "Employee not found" });
                }

                // Validate unique email if changed
                if (dto.Email != employee.Email &&
                    await _context.Employees.AnyAsync(e => e.Email == dto.Email && e.EmployeeId != id))
                {
                    return BadRequest(new { message = "Email already exists" });
                }

                // Validate department
                var department = await _context.Departments
                    .FirstOrDefaultAsync(d => d.DepartmentId == dto.DepartmentId && d.Active);

                if (department == null)
                {
                    return BadRequest(new { message = "Department does not exist or is inactive" });
                }

                // Validate role
                var role = await _context.Roles
                    .FirstOrDefaultAsync(r => r.RoleId == dto.RoleId && r.Active);

                if (role == null)
                {
                    return BadRequest(new { message = "Role does not exist or is inactive" });
                }

                // Generate avatar if missing
                if (string.IsNullOrWhiteSpace(employee.PhotoUrl) || employee.PhotoUrl == "/images/default-avatar.png")
                {
                    employee.PhotoUrl = GenerateAvatarUrl(dto.Name);
                    _logger.LogInformation("Avatar automatically updated: {AvatarUrl}", employee.PhotoUrl);
                }

                // Update employee fields
                employee.Name = dto.Name.Trim();
                employee.Email = dto.Email.Trim().ToLower();
                employee.Phone = dto.Phone.Trim();
                employee.DepartmentId = dto.DepartmentId;
                employee.RoleId = dto.RoleId;

                await _context.SaveChangesAsync();

                // Record audit log
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(userId, out int parsedUserId))
                {
                    var auditLog = new AuditLog
                    {
                        UserId = parsedUserId,
                        Action = "UPDATE_EMPLOYEE",
                        AffectedEntity = "Employee",
                        ActionDate = DateTime.Now,
                        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                        Description = $"Employee updated: {employee.Name} ({employee.EmployeeCode})"
                    };
                    _context.AuditLogs.Add(auditLog);
                    await _context.SaveChangesAsync();
                }

                return Ok(new { message = "Employee updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating employee {Id}", id);
                return StatusCode(500, new { message = "Error updating employee" });
            }
        }

        // PUT: api/employees/{id}/deactivate
        [HttpPut("{id:int}/deactivate")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> DeactivateEmployee(int id)
        {
            try
            {
                // 1. Load employee with key related entities
                var employee = await _context.Employees
                    .Include(e => e.User)
                    .Include(e => e.RfidCards)
                    .Include(e => e.Schedules)
                    .FirstOrDefaultAsync(e => e.EmployeeId == id);

                if (employee == null)
                {
                    return NotFound(new { message = "Employee not found" });
                }

                if (!employee.Active)
                {
                    return Ok(new { message = "Employee is already inactive" });
                }

                // 2. Deactivate employee
                employee.Active = false;
                employee.TerminationDate = DateOnly.FromDateTime(DateTime.Now);

                // 3. Deactivate associated user if present
                if (employee.User != null && employee.User.Active)
                {
                    employee.User.Active = false;
                    _logger.LogInformation($"User deactivated for employee {id}");
                }

                // 4. Deactivate active RFID cards
                var activeRfids = employee.RfidCards.Where(r => r.Active).ToList();
                foreach (var rfid in activeRfids)
                {
                    rfid.Active = false;
                }

                // 5. Deactivate active schedules
                var activeSchedules = employee.Schedules.Where(s => s.Active).ToList();
                foreach (var schedule in activeSchedules)
                {
                    schedule.Active = false;
                }

                // 6. Save all changes in a single transaction
                await _context.SaveChangesAsync();

                // 7. Record audit log
                try
                {
                    var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                    if (int.TryParse(userId, out int parsedUserId))
                    {
                        var description = $"Employee deactivated: {employee.Name}. " +
                                          $"Cascade: User, {activeRfids.Count} RFIDs, {activeSchedules.Count} Schedules.";

                        var auditLog = new AuditLog
                        {
                            UserId = parsedUserId,
                            Action = "DEACTIVATE_EMPLOYEE_CASCADE",
                            AffectedEntity = "Employee",
                            ActionDate = DateTime.Now,
                            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                            Description = description
                        };
                        _context.AuditLogs.Add(auditLog);
                        await _context.SaveChangesAsync();
                    }
                }
                catch (Exception auditEx)
                {
                    _logger.LogWarning(auditEx, "Warning: Failed to record audit log");
                }

                return Ok(new
                {
                    message = "Employee and associated access deactivated successfully",
                    details = new
                    {
                        userDeactivated = employee.User != null,
                        rfidsDeactivated = activeRfids.Count,
                        schedulesClosed = activeSchedules.Count
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deactivating employee {Id}", id);
                return StatusCode(500, new { message = "Error deactivating employee" });
            }
        }

        // PUT: api/employees/{id}/activate
        [HttpPut("{id:int}/activate")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> ActivateEmployee(int id)
        {
            try
            {
                var employee = await _context.Employees.FindAsync(id);
                if (employee == null)
                {
                    return NotFound(new { message = "Employee not found" });
                }

                if (employee.Active)
                {
                    return Ok(new { message = "Employee is already active" });
                }

                employee.Active = true;
                employee.TerminationDate = null;

                await _context.SaveChangesAsync();

                // Record audit log without failing the main operation
                try
                {
                    var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                    if (int.TryParse(userId, out int parsedUserId))
                    {
                        var auditLog = new AuditLog
                        {
                            UserId = parsedUserId,
                            Action = "ACTIVATE_EMPLOYEE",
                            AffectedEntity = "Employee",
                            ActionDate = DateTime.Now,
                            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                            Description = $"Employee activated: {employee.Name} ({employee.EmployeeCode})"
                        };
                        _context.AuditLogs.Add(auditLog);
                        await _context.SaveChangesAsync();
                    }
                }
                catch (Exception auditEx)
                {
                    _logger.LogWarning(auditEx, "Warning: Failed to record audit log, but employee was activated");
                }

                return Ok(new { message = "Employee activated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error activating employee {Id}", id);
                return StatusCode(500, new { message = "Error activating employee" });
            }
        }

        // Generate avatar URL from employee initials
        private string GenerateAvatarUrl(string name)
        {
            try
            {
                var initials = GetInitials(name);
                var colors = new[] { "0d6efd", "198754", "dc3545", "fd7e14", "6f42c1", "0dcaf0", "20c997", "ffc107" };
                var hash = Math.Abs(name.GetHashCode());
                var color = colors[hash % colors.Length];

                var avatarUrl = $"https://ui-avatars.com/api/?name={Uri.EscapeDataString(initials)}&background={color}&color=fff&size=200&bold=true&format=svg";

                return avatarUrl;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error generating avatar, using default avatar");
                return "/images/default-avatar.png";
            }
        }

        // Extract initials from full name
        private string GetInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "US";

            var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
                return "US";

            if (parts.Length == 1)
            {
                return parts[0].Length >= 2
                    ? parts[0].Substring(0, 2).ToUpper()
                    : parts[0].ToUpper();
            }
            else
            {
                return $"{parts[0][0]}{parts[1][0]}".ToUpper();
            }
        }

        // PUT: api/employees/{id}/regenerate-avatar
        [HttpPut("{id:int}/regenerate-avatar")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> RegenerateAvatar(int id)
        {
            try
            {
                var employee = await _context.Employees.FindAsync(id);
                if (employee == null)
                {
                    return NotFound(new { message = "Employee not found" });
                }

                var newAvatar = GenerateAvatarUrl(employee.Name);
                employee.PhotoUrl = newAvatar;

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = "Avatar regenerated successfully",
                    avatarUrl = newAvatar
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error regenerating avatar for employee {Id}", id);
                return StatusCode(500, new { message = "Error regenerating avatar" });
            }
        }
    }

    // DTOs
    public class EmployeeCreateDto
    {
        public string EmployeeCode { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string BirthDate { get; set; }
        public string HireDate { get; set; }
        public string? PhotoUrl { get; set; }
        public int DepartmentId { get; set; }
        public int RoleId { get; set; }
    }

    public class EmployeeUpdateDto
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public int DepartmentId { get; set; }
        public int RoleId { get; set; }
    }
}
