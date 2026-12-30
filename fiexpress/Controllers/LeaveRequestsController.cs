using fiexpress.Data;
using fiexpress.Extensions;
using fiexpress.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace fiexpress.Controllers
{
    [ApiController]
    [Route("api/leave-requests")]
    [Authorize]
    public class LeaveRequestsController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly ILogger<LeaveRequestsController> _logger;

        public LeaveRequestsController(MyDbContext context, ILogger<LeaveRequestsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: api/leave-requests/my-requests -> For employees
        [HttpGet("my-requests")]
        public async Task<IActionResult> GetMyLeaveRequests()
        {
            try
            {
                var employeeId = User.FindFirst("EmployeeId")?.Value;
                if (string.IsNullOrEmpty(employeeId))
                    return Unauthorized();

                var rawRequests = await _context.LeaveRequests
                    .Where(l => l.EmployeeId == int.Parse(employeeId))
                    .OrderByDescending(l => l.RequestedAt)
                    .Select(l => new
                    {
                        l.LeaveRequestId,
                        l.Type,
                        l.StartDate,
                        l.EndDate,
                        l.Status,
                        l.Reason,
                        l.RequestedAt,
                        supervisor = l.Supervisor != null ? l.Supervisor.Employee.Name : (string?)null
                    })
                    .ToListAsync();

                var requests = rawRequests.Select(l => new
                {
                    l.LeaveRequestId,
                    type = DomainValueMapper.ToLeaveTypeApi(l.Type),
                    l.StartDate,
                    l.EndDate,
                    status = DomainValueMapper.ToLeaveStatusApi(l.Status),
                    l.Reason,
                    l.RequestedAt,
                    l.supervisor
                });

                return Ok(requests);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving employee leave requests");
                return StatusCode(500, new { message = "Error loading leave requests" });
            }
        }

        // GET: api/leave-requests/pending -> For supervisors/admins
        [HttpGet("pending")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> GetPendingLeaveRequests()
        {
            try
            {
                var dbPending = DomainValueMapper.DbLeavePending;
                var apiPending = DomainValueMapper.ApiLeavePending;

                var rawRequests = await _context.LeaveRequests
                    .Include(l => l.Employee)
                        .ThenInclude(e => e.Department)
                    .Where(l => l.Status == dbPending || l.Status == apiPending)
                    .OrderBy(l => l.RequestedAt)
                    .Select(l => new
                    {
                        l.LeaveRequestId,
                        l.Type,
                        l.StartDate,
                        l.EndDate,
                        l.Reason,
                        l.RequestedAt,
                        employee = new
                        {
                            l.Employee.EmployeeId,
                            l.Employee.Name,
                            l.Employee.EmployeeCode,
                            department = l.Employee.Department.Name
                        }
                    })
                    .ToListAsync();

                var requests = rawRequests.Select(l => new
                {
                    l.LeaveRequestId,
                    type = DomainValueMapper.ToLeaveTypeApi(l.Type),
                    l.StartDate,
                    l.EndDate,
                    l.Reason,
                    l.RequestedAt,
                    l.employee
                });

                return Ok(requests);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving pending leave requests");
                return StatusCode(500, new { message = "Error loading leave requests" });
            }
        }

        // GET: api/leave-requests/history -> For supervisors/admins
        [HttpGet("history")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> GetLeaveRequestHistory()
        {
            try
            {
                var dbPending = DomainValueMapper.DbLeavePending;
                var apiPending = DomainValueMapper.ApiLeavePending;

                var rawRequests = await _context.LeaveRequests
                    .Include(l => l.Employee)
                        .ThenInclude(e => e.Department)
                    .Include(l => l.Supervisor)
                        .ThenInclude(s => s.Employee)
                    .Where(l => l.Status != dbPending && l.Status != apiPending)
                    .OrderByDescending(l => l.RequestedAt)
                    .Select(l => new
                    {
                        l.LeaveRequestId,
                        l.Type,
                        l.StartDate,
                        l.EndDate,
                        l.Status,
                        l.Reason,
                        l.RequestedAt,
                        employee = new
                        {
                            l.Employee.EmployeeId,
                            l.Employee.Name,
                            l.Employee.EmployeeCode,
                            department = l.Employee.Department.Name
                        },
                        supervisor = l.Supervisor != null ? l.Supervisor.Employee.Name : (string?)null
                    })
                    .ToListAsync();

                var requests = rawRequests.Select(l => new
                {
                    l.LeaveRequestId,
                    type = DomainValueMapper.ToLeaveTypeApi(l.Type),
                    l.StartDate,
                    l.EndDate,
                    status = DomainValueMapper.ToLeaveStatusApi(l.Status),
                    l.Reason,
                    l.RequestedAt,
                    l.employee,
                    l.supervisor
                });

                return Ok(requests);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving leave request history");
                return StatusCode(500, new { message = "Error loading history" });
            }
        }

        // POST: api/leave-requests -> Submit request (employees)
        [HttpPost]
        public async Task<IActionResult> SubmitLeaveRequest([FromBody] LeaveRequestCreateDto dto)
        {
            try
            {
                var employeeId = User.FindFirst("EmployeeId")?.Value;
                if (string.IsNullOrEmpty(employeeId))
                    return Unauthorized();

                if (dto.StartDate > dto.EndDate)
                    return BadRequest(new { message = "Start date cannot be later than end date" });

                var leaveRequest = new LeaveRequest
                {
                    EmployeeId = int.Parse(employeeId),
                    SupervisorId = null, // Pending review
                    Type = DomainValueMapper.ToLeaveTypeDb(dto.Type),
                    StartDate = dto.StartDate,
                    EndDate = dto.EndDate,
                    Status = DomainValueMapper.DbLeavePending,
                    Reason = dto.Reason.Trim(),
                    RequestedAt = DateTime.Now
                };

                _context.LeaveRequests.Add(leaveRequest);
                await _context.SaveChangesAsync();

                return Ok(new { message = "Leave request submitted successfully", leaveRequest.LeaveRequestId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error submitting leave request");
                return StatusCode(500, new { message = "Error creating leave request" });
            }
        }

        // PUT: api/leave-requests/{id}/approve -> Approve (supervisor/admin only)
        [HttpPut("{id}/approve")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> ApproveLeaveRequest(int id)
        {
            try
            {
                var leaveRequest = await _context.LeaveRequests.FindAsync(id);
                if (leaveRequest == null)
                    return NotFound(new { message = "Leave request not found" });

                if (!DomainValueMapper.IsLeavePending(leaveRequest.Status))
                    return BadRequest(new { message = "Leave request has already been processed" });

                var supervisorId = User.FindFirst("SupervisorId")?.Value;
                if (!string.IsNullOrEmpty(supervisorId))
                {
                    leaveRequest.SupervisorId = int.Parse(supervisorId);
                }

                leaveRequest.Status = DomainValueMapper.DbLeaveApproved;
                await _context.SaveChangesAsync();

                return Ok(new { message = "Leave request approved successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error approving leave request {Id}", id);
                return StatusCode(500, new { message = "Error approving leave request" });
            }
        }

        // PUT: api/leave-requests/{id}/reject -> Reject (supervisor/admin only)
        [HttpPut("{id}/reject")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> RejectLeaveRequest(int id)
        {
            try
            {
                var leaveRequest = await _context.LeaveRequests.FindAsync(id);
                if (leaveRequest == null)
                    return NotFound(new { message = "Leave request not found" });

                if (!DomainValueMapper.IsLeavePending(leaveRequest.Status))
                    return BadRequest(new { message = "Leave request has already been processed" });

                var supervisorId = User.FindFirst("SupervisorId")?.Value;
                if (!string.IsNullOrEmpty(supervisorId))
                {
                    leaveRequest.SupervisorId = int.Parse(supervisorId);
                }

                leaveRequest.Status = DomainValueMapper.DbLeaveRejected;
                await _context.SaveChangesAsync();

                return Ok(new { message = "Leave request rejected successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error rejecting leave request {Id}", id);
                return StatusCode(500, new { message = "Error rejecting leave request" });
            }
        }
    }

    // DTOs
    public class LeaveRequestCreateDto
    {
        [Required, MaxLength(50)]
        public string Type { get; set; } = DomainValueMapper.ApiLeaveAbsence;

        [Required]
        public DateOnly StartDate { get; set; }

        [Required]
        public DateOnly EndDate { get; set; }

        [Required, MaxLength(200)]
        public string Reason { get; set; } = string.Empty;
    }
}
