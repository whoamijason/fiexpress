using fiexpress.Models;
using Microsoft.EntityFrameworkCore;

namespace fiexpress.Data
{
    public class MyDbContext : DbContext
    {
        public MyDbContext(DbContextOptions<MyDbContext> options)
            : base(options)
        { }

        // DbSets
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<Configuration> Configurations { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<Statistic> Statistics { get; set; }
        public DbSet<ClockEntry> ClockEntries { get; set; }
        public DbSet<ChangeHistory> ChangeHistories { get; set; }
        public DbSet<Schedule> Schedules { get; set; }
        public DbSet<Incident> Incidents { get; set; }
        public DbSet<Justification> Justifications { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<LeaveRequest> LeaveRequests { get; set; }
        public DbSet<RfidCard> RfidCards { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<Supervisor> Supervisors { get; set; }
        public DbSet<Shift> Shifts { get; set; }
        public DbSet<User> Users { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ========================================
            // RELATIONSHIPS
            // ========================================

            // Employee -> Department and Role
            modelBuilder.Entity<Employee>()
                .HasOne(e => e.Department)
                .WithMany(d => d.Employees)
                .HasForeignKey(e => e.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Employee>()
                .HasOne(e => e.Role)
                .WithMany(r => r.Employees)
                .HasForeignKey(e => e.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            // Schedule -> Employee and Shift
            modelBuilder.Entity<Schedule>()
                .HasOne(s => s.Employee)
                .WithMany(e => e.Schedules)
                .HasForeignKey(s => s.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Schedule>()
                .HasOne(s => s.Shift)
                .WithMany(sh => sh.Schedules)
                .HasForeignKey(s => s.ShiftId)
                .OnDelete(DeleteBehavior.Restrict);

            // ClockEntry -> Employee
            modelBuilder.Entity<ClockEntry>()
                .HasOne(c => c.Employee)
                .WithMany(e => e.ClockEntries)
                .HasForeignKey(c => c.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Statistic -> Employee
            modelBuilder.Entity<Statistic>()
                .HasOne(s => s.Employee)
                .WithMany(e => e.Statistics)
                .HasForeignKey(s => s.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // LeaveRequest -> Employee and Supervisor
            modelBuilder.Entity<LeaveRequest>()
                .HasOne(l => l.Employee)
                .WithMany(e => e.LeaveRequests)
                .HasForeignKey(l => l.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<LeaveRequest>()
                .HasOne(l => l.Supervisor)
                .WithMany(s => s.LeaveRequests)
                .HasForeignKey(l => l.SupervisorId)
                .OnDelete(DeleteBehavior.Restrict);

            // RfidCard -> Employee
            modelBuilder.Entity<RfidCard>()
                .HasOne(r => r.Employee)
                .WithMany(e => e.RfidCards)
                .HasForeignKey(r => r.AssignedEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Incident -> Employee and Supervisor
            modelBuilder.Entity<Incident>()
                .HasOne(i => i.Employee)
                .WithMany(e => e.Incidents)
                .HasForeignKey(i => i.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Incident>()
                .HasOne(i => i.Supervisor)
                .WithMany(s => s.Incidents)
                .HasForeignKey(i => i.SupervisorId)
                .OnDelete(DeleteBehavior.Restrict);

            // Justification -> Supervisor and Employee
            modelBuilder.Entity<Justification>()
                .HasOne(j => j.Supervisor)
                .WithMany(s => s.Justifications)
                .HasForeignKey(j => j.SupervisorId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Justification>()
                .HasOne(j => j.Employee)
                .WithMany(e => e.Justifications)
                .HasForeignKey(j => j.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Notification -> Employee
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.Employee)
                .WithMany(e => e.Notifications)
                .HasForeignKey(n => n.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Supervisor -> Employee (1:1) and Department
            modelBuilder.Entity<Supervisor>()
                .HasOne(s => s.Employee)
                .WithOne(e => e.Supervisor)
                .HasForeignKey<Supervisor>(s => s.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Supervisor>()
                .HasOne(s => s.Department)
                .WithMany(d => d.Supervisors)
                .HasForeignKey(s => s.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            // User -> Employee (1:1)
            modelBuilder.Entity<User>()
                .HasOne(u => u.Employee)
                .WithOne(e => e.User)
                .HasForeignKey<User>(u => u.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // AuditLog -> User
            modelBuilder.Entity<AuditLog>()
                .HasOne(a => a.User)
                .WithMany(u => u.AuditLogs)
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ChangeHistory -> User
            modelBuilder.Entity<ChangeHistory>()
                .HasOne(h => h.User)
                .WithMany(u => u.ChangeHistories)
                .HasForeignKey(h => h.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ========================================
            // PERFORMANCE INDEXES
            // ========================================

            // Unique indexes
            modelBuilder.Entity<Employee>()
                .HasIndex(e => e.EmployeeCode)
                .IsUnique();

            modelBuilder.Entity<Employee>()
                .HasIndex(e => e.Email)
                .IsUnique();

            modelBuilder.Entity<RfidCard>()
                .HasIndex(r => r.RfidCode)
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Username)
                .IsUnique();

            // Composite indexes for frequent queries
            modelBuilder.Entity<ClockEntry>()
                .HasIndex(c => new { c.EmployeeId, c.Date });

            modelBuilder.Entity<Statistic>()
                .HasIndex(s => new { s.EmployeeId, s.Date });

            modelBuilder.Entity<Schedule>()
                .HasIndex(s => new { s.EmployeeId, s.Active });

            // ========================================
            // DEFAULT VALUES
            // ========================================

            modelBuilder.Entity<Employee>()
                .Property(e => e.Active)
                .HasDefaultValue(true);

            modelBuilder.Entity<Notification>()
                .Property(n => n.IsRead)
                .HasDefaultValue(false);

            modelBuilder.Entity<Notification>()
                .Property(n => n.SentAt)
                .HasDefaultValueSql("GETDATE()");

            modelBuilder.Entity<Department>()
                .Property(d => d.CreatedAt)
                .HasDefaultValueSql("GETDATE()");

            modelBuilder.Entity<AuditLog>()
                .Property(a => a.ActionDate)
                .HasDefaultValueSql("GETDATE()");

            modelBuilder.Entity<ChangeHistory>()
                .Property(h => h.ChangeDate)
                .HasDefaultValueSql("GETDATE()");
        }
    }
}
