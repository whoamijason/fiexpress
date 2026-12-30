using fiexpress.Data;
using fiexpress.Extensions;
using fiexpress.Models;
using Microsoft.EntityFrameworkCore;

namespace fiexpress.Services
{
    public interface IStatisticsService
    {
        Task ProcessDailyStatisticsAsync(DateOnly date);
        Task<Statistic> CalculateEmployeeStatisticAsync(int employeeId, DateOnly date);
        Task<List<Statistic>> GetGeneralStatisticsAsync(DateOnly start, DateOnly end);
    }

    public class StatisticsService : IStatisticsService
    {
        private readonly MyDbContext _context;
        private readonly ILogger<StatisticsService> _logger;

        public StatisticsService(MyDbContext context, ILogger<StatisticsService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task ProcessDailyStatisticsAsync(DateOnly date)
        {
            try
            {
                var activeEmployees = await _context.Employees
                    .Where(e => e.Active)
                    .ToListAsync();

                foreach (var employee in activeEmployees)
                {
                    var statistic = await CalculateEmployeeStatisticAsync(employee.EmployeeId, date);

                    // Save or update daily statistic
                    var existing = await _context.Statistics
                        .FirstOrDefaultAsync(s => s.EmployeeId == employee.EmployeeId && s.Date == date);

                    if (existing != null)
                    {
                        existing.WorkedMinutes = statistic.WorkedMinutes;
                        existing.LateMinutes = statistic.LateMinutes;
                        existing.OvertimeMinutes = statistic.OvertimeMinutes;
                        existing.Attended = statistic.Attended;
                        existing.DayStatus = statistic.DayStatus;
                    }
                    else
                    {
                        _context.Statistics.Add(statistic);
                    }
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation($"Statistics processed for {date}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing daily statistics");
                throw;
            }
        }

        public async Task<Statistic> CalculateEmployeeStatisticAsync(int employeeId, DateOnly date)
        {
            try
            {
                // Find the schedule valid on the requested date regardless of current active flag
                var schedule = await _context.Schedules
                    .Include(s => s.Shift)
                    .Where(s => s.EmployeeId == employeeId &&
                               s.StartDate <= date &&
                               (s.EndDate == null || s.EndDate >= date))
                    .OrderByDescending(s => s.StartDate) // In case of overlap, take the most recent for the period
                    .FirstOrDefaultAsync();

                // Retrieve clock entries for the day
                var clockEntries = await _context.ClockEntries
                    .Where(c => c.EmployeeId == employeeId && c.Date == date)
                    .OrderBy(c => c.Time)
                    .ToListAsync();

                var statistic = new Statistic
                {
                    EmployeeId = employeeId,
                    Date = date,
                    Attended = false,
                    DayStatus = DomainValueMapper.DbDayAbsent,
                    WorkedMinutes = 0,
                    LateMinutes = 0,
                    OvertimeMinutes = 0
                };

                // No schedule assigned for this day -> non-working day
                if (schedule == null || !IsWorkingDay(schedule.Shift, date))
                {
                    statistic.DayStatus = DomainValueMapper.DbDayNonWorking;
                    return statistic;
                }

                var checkInEntry = clockEntries.FirstOrDefault(c => DomainValueMapper.IsClockIn(c.Type));
                var checkOutEntry = clockEntries.LastOrDefault(c => DomainValueMapper.IsClockOut(c.Type));

                // No check-in -> absent
                if (checkInEntry == null)
                {
                    return statistic;
                }

                statistic.Attended = true;
                var actualCheckInTime = checkInEntry.Time;
                var actualCheckOutTime = checkOutEntry?.Time;
                var shift = schedule.Shift;

                // Calculate delay
                var tolerance = TimeSpan.FromMinutes(shift.ToleranceMinutes);
                var expectedCheckInTime = shift.StartTime.ToTimeSpan();
                var actualCheckInTs = actualCheckInTime.ToTimeSpan();

                if (actualCheckInTs > expectedCheckInTime + tolerance)
                {
                    var totalDelay = (int)(actualCheckInTs - expectedCheckInTime).TotalMinutes;
                    statistic.LateMinutes = Math.Max(0, totalDelay - shift.ToleranceMinutes);
                }

                // Calculate worked time and overtime
                if (actualCheckOutTime.HasValue)
                {
                    var checkOutTs = actualCheckOutTime.Value.ToTimeSpan();
                    var workedMinutes = (int)(checkOutTs - actualCheckInTs).TotalMinutes;
                    statistic.WorkedMinutes = Math.Max(0, workedMinutes);

                    var expectedMinutes = (int)(shift.EndTime.ToTimeSpan() - shift.StartTime.ToTimeSpan()).TotalMinutes;

                    if (workedMinutes > expectedMinutes)
                    {
                        statistic.OvertimeMinutes = workedMinutes - expectedMinutes;
                    }
                }

                // Determine day status (stored using DB-compatible value)
                statistic.DayStatus = DetermineDayStatus(statistic, shift);

                return statistic;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error calculating statistic for employee {employeeId} on {date}");
                throw;
            }
        }

        private bool IsWorkingDay(Shift shift, DateOnly date)
        {
            var dayOfWeek = date.DayOfWeek;
            return dayOfWeek switch
            {
                DayOfWeek.Monday => shift.Monday,
                DayOfWeek.Tuesday => shift.Tuesday,
                DayOfWeek.Wednesday => shift.Wednesday,
                DayOfWeek.Thursday => shift.Thursday,
                DayOfWeek.Friday => shift.Friday,
                DayOfWeek.Saturday => shift.Saturday,
                DayOfWeek.Sunday => shift.Sunday,
                _ => false
            };
        }

        private string DetermineDayStatus(Statistic statistic, Shift shift)
        {
            if (!statistic.Attended) return DomainValueMapper.DbDayAbsent;
            if (statistic.LateMinutes > 30) return DomainValueMapper.DbDayMajorDelay;
            if (statistic.LateMinutes > 0) return DomainValueMapper.DbDayMinorDelay;
            if (statistic.OvertimeMinutes > 60) return DomainValueMapper.DbDayHighOvertime;
            if (statistic.OvertimeMinutes > 0) return DomainValueMapper.DbDayNormalOvertime;
            return DomainValueMapper.DbDayNormal;
        }

        public async Task<List<Statistic>> GetGeneralStatisticsAsync(DateOnly start, DateOnly end)
        {
            return await _context.Statistics
                .Include(s => s.Employee)
                .Where(s => s.Date >= start && s.Date <= end)
                .ToListAsync();
        }
    }
}
