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
    [Authorize]
    public class StatisticsController : ControllerBase
    {
        private readonly MyDbContext _context;
        private readonly IStatisticsService _statisticsService;
        private readonly ILogger<StatisticsController> _logger;

        public StatisticsController(MyDbContext context, IStatisticsService statisticsService, ILogger<StatisticsController> logger)
        {
            _context = context;
            _statisticsService = statisticsService;
            _logger = logger;
        }

        // GET: api/statistics/general
        [HttpGet("general")]
        [Authorize(Roles = "Admin,Supervisor")]
        public async Task<IActionResult> GetGeneralStatistics(
            [FromQuery] string start,
            [FromQuery] string end,
            [FromQuery] int? employeeId = null,
            [FromQuery] int? departmentId = null,
            [FromQuery] bool forceProcessing = false)
        {
            try
            {
                var startDate = DateOnly.Parse(start);
                var endDate = DateOnly.Parse(end);

                // Only process when explicitly requested or when the range includes today (real-time data)
                if (forceProcessing || endDate >= DateOnly.FromDateTime(DateTime.Now))
                {
                    var processFromDate = forceProcessing ? startDate : DateOnly.FromDateTime(DateTime.Now);

                    for (var date = processFromDate; date <= endDate; date = date.AddDays(1))
                    {
                        await _statisticsService.ProcessDailyStatisticsAsync(date);
                    }
                }

                // Optimized read-only query
                var query = _context.Statistics
                    .AsNoTracking()
                    .Include(s => s.Employee)
                        .ThenInclude(emp => emp.Department)
                    .Where(s => s.Date >= startDate && s.Date <= endDate);

                if (employeeId.HasValue) query = query.Where(s => s.EmployeeId == employeeId.Value);
                if (departmentId.HasValue) query = query.Where(s => s.Employee.DepartmentId == departmentId.Value);

                var rawStatistics = await query
                    .Select(s => new
                    {
                        s.StatisticId,
                        s.Date,
                        s.WorkedMinutes,
                        s.LateMinutes,
                        s.OvertimeMinutes,
                        s.Attended,
                        s.DayStatus,
                        employee = new
                        {
                            s.Employee.EmployeeId,
                            s.Employee.EmployeeCode,
                            s.Employee.Name,
                            s.Employee.PhotoUrl,
                            department = s.Employee.Department.Name
                        }
                    })
                    .ToListAsync();

                var summary = rawStatistics
                    .GroupBy(s => s.employee.EmployeeId)
                    .Select(g => new
                    {
                        employee = g.First().employee,
                        daysWorked = g.Count(s => s.Attended),
                        totalDays = g.Count(),
                        totalMinutesWorked = g.Sum(s => s.WorkedMinutes ?? 0),
                        totalMinutesLate = g.Sum(s => s.LateMinutes ?? 0),
                        totalMinutesOvertime = g.Sum(s => s.OvertimeMinutes ?? 0),
                        attendancePercentage = g.Count() > 0 ? Math.Round((double)g.Count(s => s.Attended) / g.Count() * 100, 1) : 0
                    })
                    .ToList();

                return Ok(new
                {
                    period = $"{startDate:dd/MM/yyyy} - {endDate:dd/MM/yyyy}",
                    totalEmployees = summary.Count,
                    generalSummary = new
                    {
                        totalDaysWorked = summary.Sum(r => r.daysWorked),
                        averageAttendance = summary.Any() ? summary.Average(r => r.attendancePercentage) : 0,
                        totalDelay = summary.Sum(r => r.totalMinutesLate),
                        totalOvertime = summary.Sum(r => r.totalMinutesOvertime)
                    },
                    detailedStatistics = summary
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving general statistics");
                return StatusCode(500, new { message = "Error retrieving statistics" });
            }
        }

        // GET: api/statistics/employee-dashboard
        [HttpGet("employee-dashboard")]
        public async Task<IActionResult> GetEmployeeDashboard([FromQuery] bool forceRecalculation = false)
        {
            try
            {
                var employeeId = User.FindFirst("EmployeeId")?.Value;
                if (string.IsNullOrEmpty(employeeId))
                    return Unauthorized(new { message = "Unable to identify employee" });

                var id = int.Parse(employeeId);
                var today = DateOnly.FromDateTime(DateTime.Today);
                var monthStart = new DateOnly(today.Year, today.Month, 1);

                // =================================================================================
                // OPTIMIZATION: Selective Processing Logic
                // =================================================================================

                // 1. Always process TODAY for real-time status (Check-In / Check-Out)
                await _statisticsService.ProcessDailyStatisticsAsync(today);

                // 2. Only reprocess historical days in the month when explicitly requested (Refresh button)
                if (forceRecalculation)
                {
                    for (var date = monthStart; date < today; date = date.AddDays(1))
                    {
                        await _statisticsService.ProcessDailyStatisticsAsync(date);
                    }
                }

                // =================================================================================
                // FAST READ-ONLY QUERIES (AsNoTracking)
                // =================================================================================

                // 1. Employee details
                var employee = await _context.Employees
                    .AsNoTracking()
                    .Include(e => e.Department)
                    .FirstOrDefaultAsync(e => e.EmployeeId == id);

                if (employee == null) return NotFound(new { message = "Employee not found" });

                // 2. Today's clock entries
                var rawTodayClockEntries = await _context.ClockEntries
                    .AsNoTracking()
                    .Where(c => c.EmployeeId == id && c.Date == today)
                    .OrderByDescending(c => c.Time)
                    .Select(c => new
                    {
                        c.ClockEntryId,
                        c.Type,
                        time = c.Time.ToString("HH:mm"),
                        date = c.Date.ToString("yyyy-MM-dd")
                    })
                    .ToListAsync();

                var todayClockEntries = rawTodayClockEntries
                    .Select(c => new
                    {
                        c.ClockEntryId,
                        type = DomainValueMapper.ToClockTypeApi(c.Type),
                        c.time,
                        c.date
                    })
                    .ToList();

                // 3. Active schedule
                var activeSchedule = await _context.Schedules
                    .AsNoTracking()
                    .Include(s => s.Shift)
                    .Where(s => s.EmployeeId == id && s.Active && s.StartDate <= today && (s.EndDate == null || s.EndDate >= today))
                    .OrderByDescending(s => s.StartDate)
                    .Select(s => new
                    {
                        s.ScheduleId,
                        shiftName = s.Shift.Name,
                        startTime = s.Shift.StartTime.ToString("HH:mm"),
                        endTime = s.Shift.EndTime.ToString("HH:mm"),
                        toleranceMinutes = s.Shift.ToleranceMinutes,
                        activeDays = new
                        {
                            s.Shift.Monday,
                            s.Shift.Tuesday,
                            s.Shift.Wednesday,
                            s.Shift.Thursday,
                            s.Shift.Friday,
                            s.Shift.Saturday,
                            s.Shift.Sunday
                        }
                    })
                    .FirstOrDefaultAsync();

                // 4. Monthly statistics (direct read)
                var monthlyStatistics = await _context.Statistics
                    .AsNoTracking()
                    .Where(s => s.EmployeeId == id && s.Date >= monthStart && s.Date <= today)
                    .ToListAsync();

                // 5. Compute in-memory summary
                var monthlySummary = new
                {
                    totalDays = monthlyStatistics.Count,
                    daysWorked = monthlyStatistics.Count(s => s.Attended),
                    totalMinutesWorked = monthlyStatistics.Sum(s => s.WorkedMinutes ?? 0),
                    totalMinutesLate = monthlyStatistics.Sum(s => s.LateMinutes ?? 0),
                    totalMinutesOvertime = monthlyStatistics.Sum(s => s.OvertimeMinutes ?? 0),
                    attendancePercentage = monthlyStatistics.Count > 0
                        ? Math.Round((double)monthlyStatistics.Count(s => s.Attended) / monthlyStatistics.Count * 100, 1)
                        : 0
                };

                // 6. Current status
                var currentStatus = "No clock-ins today";
                var lastClockEntry = todayClockEntries.FirstOrDefault(); // Already sorted descending
                if (lastClockEntry != null)
                {
                    currentStatus = DomainValueMapper.IsClockIn(lastClockEntry.type) ? "Working" : "Out of Office";
                }

                return Ok(new
                {
                    employee = new
                    {
                        id = employee.EmployeeId,
                        name = employee.Name,
                        employeeCode = employee.EmployeeCode,
                        email = employee.Email,
                        photoUrl = employee.PhotoUrl,
                        department = employee.Department.Name,
                        active = employee.Active
                    },
                    todayClockEntries,
                    activeSchedule,
                    monthlySummary,
                    currentStatus,
                    lastClockEntry,
                    timestamp = DateTime.Now
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving employee dashboard");
                return StatusCode(500, new { message = "Error retrieving dashboard data" });
            }
        }

        // GET: api/statistics/my-detailed-statistics
        [HttpGet("my-detailed-statistics")]
        public async Task<IActionResult> GetMyDetailedStatistics(
            [FromQuery] string start,
            [FromQuery] string end,
            [FromQuery] bool forceProcessing = false)
        {
            try
            {
                var employeeId = User.FindFirst("EmployeeId")?.Value;
                if (string.IsNullOrEmpty(employeeId))
                    return Unauthorized(new { message = "Unable to identify employee" });

                var startDate = DateOnly.Parse(start);
                var endDate = DateOnly.Parse(end);
                var id = int.Parse(employeeId);

                if (forceProcessing)
                {
                    for (var date = startDate; date <= endDate; date = date.AddDays(1))
                    {
                        await _statisticsService.ProcessDailyStatisticsAsync(date);
                    }
                }
                else
                {
                    if (endDate >= DateOnly.FromDateTime(DateTime.Now))
                    {
                        await _statisticsService.ProcessDailyStatisticsAsync(DateOnly.FromDateTime(DateTime.Now));
                    }
                }

                // Fetch statistics (read-only)
                var statistics = await _context.Statistics
                    .AsNoTracking()
                    .Include(s => s.Employee)
                    .Where(s => s.EmployeeId == id &&
                                s.Date >= startDate && s.Date <= endDate)
                    .OrderBy(s => s.Date)
                    .ToListAsync();

                // Fetch clock entries for additional calculations
                var clockEntries = await _context.ClockEntries
                    .AsNoTracking()
                    .Where(c => c.EmployeeId == id &&
                                c.Date >= startDate && c.Date <= endDate)
                    .OrderBy(c => c.Date)
                    .ThenBy(c => c.Time)
                    .ToListAsync();

                // Compute advanced metrics in memory
                var metrics = CalculateAdvancedMetrics(statistics, clockEntries);

                var employee = await _context.Employees
                    .AsNoTracking()
                    .Include(e => e.Department)
                    .FirstOrDefaultAsync(e => e.EmployeeId == id);

                if (employee == null)
                {
                    return NotFound(new { message = "Employee not found" });
                }

                return Ok(new
                {
                    employee = new
                    {
                        employee.EmployeeId,
                        employee.Name,
                        employee.EmployeeCode,
                        employee.PhotoUrl,
                        department = employee.Department.Name
                    },
                    period = $"{startDate:dd/MM/yyyy} - {endDate:dd/MM/yyyy}",
                    summary = new
                    {
                        totalDays = statistics.Count,
                        daysWorked = statistics.Count(s => s.Attended),
                        totalMinutesWorked = statistics.Sum(s => s.WorkedMinutes ?? 0),
                        totalMinutesLate = statistics.Sum(s => s.LateMinutes ?? 0),
                        totalMinutesOvertime = statistics.Sum(s => s.OvertimeMinutes ?? 0),
                        attendancePercentage = statistics.Count > 0 ?
                            Math.Round((double)statistics.Count(s => s.Attended) / statistics.Count * 100, 1) : 0,
                        totalHoursWorked = Math.Round(statistics.Sum(s => s.WorkedMinutes ?? 0) / 60.0, 1)
                    },
                    advancedMetrics = metrics,
                    dailyDetails = statistics.Select(s => new
                    {
                        s.Date,
                        s.WorkedMinutes,
                        s.LateMinutes,
                        s.OvertimeMinutes,
                        s.Attended,
                        dayStatus = DomainValueMapper.ToDayStatusApi(s.DayStatus),
                        hoursWorked = s.WorkedMinutes.HasValue ?
                            $"{s.WorkedMinutes.Value / 60}h {s.WorkedMinutes.Value % 60}m" : "0h",
                        formattedDelay = s.LateMinutes.HasValue ?
                            $"{s.LateMinutes.Value}m" : "0m",
                        formattedOvertime = s.OvertimeMinutes.HasValue ?
                            $"{s.OvertimeMinutes.Value}m" : "0m"
                    }),
                    chartData = PrepareChartData(statistics, clockEntries, startDate, endDate)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving detailed employee statistics");
                return StatusCode(500, new { message = "Error retrieving statistics" });
            }
        }

        private object CalculateAdvancedMetrics(List<Statistic> statistics, List<ClockEntry> clockEntries)
        {
            var daysWithData = statistics.Where(s => s.Attended).ToList();

            if (daysWithData.Count == 0)
            {
                return new
                {
                    averageShift = "0h 0m",
                    efficiency = 0,
                    bestDay = "0h 0m",
                    consistency = 0,
                    trend = "stable"
                };
            }

            // Average shift duration
            var avgMinutes = (int)daysWithData.Average(s => s.WorkedMinutes ?? 0);
            var avgHours = avgMinutes / 60;
            var avgRemainderMinutes = avgMinutes % 60;

            // Efficiency (based on attendance and punctuality)
            var perfectDays = daysWithData.Count(s =>
                s.LateMinutes <= 5 && DomainValueMapper.ToDayStatusApi(s.DayStatus) == DomainValueMapper.ApiDayNormal);
            var efficiency = (double)perfectDays / daysWithData.Count * 100;

            // Best day
            var bestDayMinutes = daysWithData.Max(s => s.WorkedMinutes ?? 0);
            var bestDayHours = bestDayMinutes / 60;
            var bestDayRemainderMinutes = bestDayMinutes % 60;

            // Consistency (variance in worked hours)
            var workedValues = daysWithData.Select(s => s.WorkedMinutes ?? 0).ToArray();
            var mean = workedValues.Average();
            var variance = workedValues.Average(v => Math.Pow(v - mean, 2));
            var stdDev = Math.Sqrt(variance);
            var consistency = Math.Max(0, 100 - (stdDev / mean * 100));

            // Trend (last week vs previous week)
            var trend = "stable";
            if (daysWithData.Count >= 14)
            {
                var lastWeek = daysWithData.TakeLast(7).Sum(s => s.WorkedMinutes ?? 0);
                var previousWeek = daysWithData.Take(7).Sum(s => s.WorkedMinutes ?? 0);
                trend = lastWeek > previousWeek ? "improving" :
                        lastWeek < previousWeek ? "declining" : "stable";
            }

            return new
            {
                averageShift = $"{avgHours}h {avgRemainderMinutes}m",
                efficiency = Math.Round(efficiency, 1),
                bestDay = $"{bestDayHours}h {bestDayRemainderMinutes}m",
                consistency = Math.Round(consistency, 1),
                trend
            };
        }

        private object PrepareChartData(List<Statistic> statistics, List<ClockEntry> clockEntries, DateOnly start, DateOnly end)
        {
            // Data for weekly trends chart
            var weeklyTrends = new List<object>();
            var currentDate = start;

            while (currentDate <= end)
            {
                var weekEndDate = currentDate.AddDays(6) > end ? end : currentDate.AddDays(6);
                var weekStats = statistics
                    .Where(s => s.Date >= currentDate && s.Date <= weekEndDate)
                    .ToList();

                var weekHours = weekStats.Sum(s => s.WorkedMinutes ?? 0) / 60.0;
                var weekDelay = weekStats.Sum(s => s.LateMinutes ?? 0);
                var weekOvertime = weekStats.Sum(s => s.OvertimeMinutes ?? 0);

                weeklyTrends.Add(new
                {
                    week = $"Wk {currentDate:dd/MM}",
                    hours = Math.Round(weekHours, 1),
                    delay = weekDelay,
                    overtime = weekOvertime
                });

                currentDate = currentDate.AddDays(7);
            }

            // Data for status distribution chart
            var attendedCount = statistics.Count(s => s.Attended);
            var statusDistribution = statistics
                .Where(s => s.Attended)
                .GroupBy(s => DomainValueMapper.ToDayStatusApi(s.DayStatus))
                .Select(g => new
                {
                    status = g.Key,
                    count = g.Count(),
                    percentage = Math.Round((double)g.Count() / attendedCount * 100, 1)
                })
                .ToList();

            // Data for daily progress chart
            var dailyProgress = statistics
                .OrderBy(s => s.Date)
                .Select(s => new
                {
                    date = s.Date.ToString("dd/MM"),
                    hours = s.WorkedMinutes.HasValue ? Math.Round(s.WorkedMinutes.Value / 60.0, 1) : 0,
                    delay = s.LateMinutes ?? 0,
                    overtime = s.OvertimeMinutes ?? 0,
                    status = DomainValueMapper.ToDayStatusApi(s.DayStatus)
                })
                .ToList();

            return new
            {
                weeklyTrends,
                statusDistribution,
                dailyProgress
            };
        }

        // GET: api/statistics/my-charts
        [HttpGet("my-charts")]
        public async Task<IActionResult> GetChartData([FromQuery] string start, [FromQuery] string end)
        {
            try
            {
                var employeeId = User.FindFirst("EmployeeId")?.Value;
                if (string.IsNullOrEmpty(employeeId))
                    return Unauthorized(new { message = "Unable to identify employee" });

                var startDate = DateOnly.Parse(start);
                var endDate = DateOnly.Parse(end);

                // Process statistics for the range
                for (var date = startDate; date <= endDate; date = date.AddDays(1))
                {
                    await _statisticsService.ProcessDailyStatisticsAsync(date);
                }

                var statistics = await _context.Statistics
                    .Where(s => s.EmployeeId == int.Parse(employeeId) &&
                               s.Date >= startDate && s.Date <= endDate)
                    .OrderBy(s => s.Date)
                    .ToListAsync();

                var clockEntries = await _context.ClockEntries
                    .Where(c => c.EmployeeId == int.Parse(employeeId) &&
                               c.Date >= startDate && c.Date <= endDate)
                    .OrderBy(c => c.Date)
                    .ThenBy(c => c.Time)
                    .ToListAsync();

                var chartData = PrepareChartData(statistics, clockEntries, startDate, endDate);

                return Ok(new
                {
                    period = $"{startDate:dd/MM/yyyy} - {endDate:dd/MM/yyyy}",
                    chartData
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving chart data");
                return StatusCode(500, new { message = "Error retrieving chart data" });
            }
        }

        // GET: api/statistics/employee-summary
        [HttpGet("employee-summary")]
        public async Task<IActionResult> GetEmployeeSummary()
        {
            try
            {
                var employeeId = User.FindFirst("EmployeeId")?.Value;
                if (string.IsNullOrEmpty(employeeId))
                    return Unauthorized(new { message = "Unable to identify employee" });

                var id = int.Parse(employeeId);
                var today = DateOnly.FromDateTime(DateTime.Today);
                var monthStart = new DateOnly(today.Year, today.Month, 1);

                // Employee details
                var employee = await _context.Employees
                    .Include(e => e.Department)
                    .FirstOrDefaultAsync(e => e.EmployeeId == id);

                if (employee == null)
                    return NotFound(new { message = "Employee not found" });

                // Today's clock entries
                var rawTodayClockEntries = await _context.ClockEntries
                    .Where(c => c.EmployeeId == id && c.Date == today)
                    .OrderByDescending(c => c.Time)
                    .Select(c => new
                    {
                        c.ClockEntryId,
                        c.Type,
                        time = c.Time.ToString("HH:mm"),
                        c.Date
                    })
                    .ToListAsync();

                var todayClockEntries = rawTodayClockEntries.Select(c => new
                {
                    c.ClockEntryId,
                    type = DomainValueMapper.ToClockTypeApi(c.Type),
                    c.time,
                    c.Date
                }).ToList();

                // Active schedule
                var activeSchedule = await _context.Schedules
                    .Include(s => s.Shift)
                    .Where(s => s.EmployeeId == id && s.Active &&
                               s.StartDate <= today && (s.EndDate == null || s.EndDate >= today))
                    .Select(s => new
                    {
                        s.Shift.Name,
                        s.Shift.StartTime,
                        s.Shift.EndTime,
                        s.Shift.ToleranceMinutes
                    })
                    .FirstOrDefaultAsync();

                // Monthly statistics
                var monthlyStatistics = await _context.Statistics
                    .Where(s => s.EmployeeId == id &&
                               s.Date >= monthStart && s.Date <= today)
                    .ToListAsync();

                var monthlySummary = new
                {
                    totalDays = monthlyStatistics.Count,
                    daysWorked = monthlyStatistics.Count(s => s.Attended),
                    totalHours = monthlyStatistics.Sum(s => s.WorkedMinutes ?? 0) / 60,
                    totalDelay = monthlyStatistics.Sum(s => s.LateMinutes ?? 0),
                    totalOvertime = monthlyStatistics.Sum(s => s.OvertimeMinutes ?? 0),
                    attendancePercentage = monthlyStatistics.Count > 0 ?
                        Math.Round((double)monthlyStatistics.Count(s => s.Attended) / monthlyStatistics.Count * 100, 1) : 0
                };

                return Ok(new
                {
                    employee = new
                    {
                        id = employee.EmployeeId,
                        name = employee.Name,
                        employeeCode = employee.EmployeeCode,
                        photoUrl = employee.PhotoUrl,
                        department = employee.Department.Name
                    },
                    todayClockEntries,
                    activeSchedule,
                    monthlySummary
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving employee summary");
                return StatusCode(500, new { message = "Error retrieving summary" });
            }
        }

        // GET: api/statistics/employee/{id}?start=2024-01-01&end=2024-01-31
        [HttpGet("employee/{id}")]
        public async Task<IActionResult> GetEmployeeStatistics(int id, [FromQuery] string start, [FromQuery] string end)
        {
            try
            {
                var startDate = DateOnly.Parse(start);
                var endDate = DateOnly.Parse(end);

                // Process statistics for the range
                for (var date = startDate; date <= endDate; date = date.AddDays(1))
                {
                    await _statisticsService.ProcessDailyStatisticsAsync(date);
                }

                var rawStatistics = await _context.Statistics
                    .Include(s => s.Employee)
                    .Where(s => s.EmployeeId == id && s.Date >= startDate && s.Date <= endDate)
                    .OrderBy(s => s.Date)
                    .Select(s => new
                    {
                        s.Date,
                        s.WorkedMinutes,
                        s.LateMinutes,
                        s.OvertimeMinutes,
                        s.Attended,
                        s.DayStatus
                    })
                    .ToListAsync();

                var dailyDetails = rawStatistics.Select(s => new
                {
                    s.Date,
                    s.WorkedMinutes,
                    s.LateMinutes,
                    s.OvertimeMinutes,
                    s.Attended,
                    dayStatus = DomainValueMapper.ToDayStatusApi(s.DayStatus),
                    hoursWorked = s.WorkedMinutes.HasValue ?
                        $"{s.WorkedMinutes.Value / 60}h {s.WorkedMinutes.Value % 60}m" : "0h",
                    formattedDelay = s.LateMinutes.HasValue ?
                        $"{s.LateMinutes.Value}m" : "0m",
                    formattedOvertime = s.OvertimeMinutes.HasValue ?
                        $"{s.OvertimeMinutes.Value}m" : "0m"
                }).ToList();

                var employee = await _context.Employees
                    .Include(e => e.Department)
                    .FirstOrDefaultAsync(e => e.EmployeeId == id);

                if (employee == null)
                {
                    return NotFound(new { message = "Employee not found" });
                }

                var summary = new
                {
                    daysWorked = dailyDetails.Count(s => s.Attended),
                    totalDays = dailyDetails.Count,
                    totalHoursWorked = dailyDetails.Sum(s => s.WorkedMinutes ?? 0) / 60,
                    totalMinutesLate = dailyDetails.Sum(s => s.LateMinutes ?? 0),
                    totalMinutesOvertime = dailyDetails.Sum(s => s.OvertimeMinutes ?? 0),
                    attendancePercentage = dailyDetails.Count > 0 ?
                        Math.Round((double)dailyDetails.Count(s => s.Attended) / dailyDetails.Count * 100, 1) : 0
                };

                return Ok(new
                {
                    employee = new
                    {
                        employee.EmployeeId,
                        employee.Name,
                        employee.EmployeeCode,
                        department = employee.Department.Name,
                        employee.PhotoUrl
                    },
                    period = $"{startDate:dd/MM/yyyy} - {endDate:dd/MM/yyyy}",
                    summary,
                    dailyDetails
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving statistics for employee {Id}", id);
                return StatusCode(500, new { message = "Error retrieving statistics" });
            }
        }

        // POST: api/statistics/process-day
        [HttpPost("process-day")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ProcessDayStatistics([FromQuery] string date)
        {
            try
            {
                var targetDate = DateOnly.Parse(date);
                await _statisticsService.ProcessDailyStatisticsAsync(targetDate);

                return Ok(new { message = $"Statistics processed for {targetDate:yyyy-MM-dd}" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing daily statistics");
                return StatusCode(500, new { message = "Error processing statistics" });
            }
        }
    }
}
