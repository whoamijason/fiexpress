using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("empleado")]
    public class Employee
    {
        [Key]
        [Column("idEmpleado")]
        public int EmployeeId { get; set; }

        [ForeignKey("Department")]
        [Column("idDepartamento")]
        public int DepartmentId { get; set; }
        public Department Department { get; set; }

        [ForeignKey("Role")]
        [Column("idRol")]
        public int RoleId { get; set; }
        public Role Role { get; set; }

        [Required, MaxLength(35)]
        [Column("codigo_empleado")]
        public string EmployeeCode { get; set; }

        [Required, MaxLength(65)]
        [Column("nombre")]
        public string Name { get; set; }

        [Required, EmailAddress, MaxLength(50)]
        [Column("email")]
        public string Email { get; set; }

        [Required, MaxLength(9)]
        [Column("telefono")]
        public string Phone { get; set; }

        [Column("fecha_nacimiento")]
        public DateOnly BirthDate { get; set; }

        [Column("fecha_ingreso")]
        public DateOnly HireDate { get; set; }

        [Column("fecha_baja")]
        public DateOnly? TerminationDate { get; set; }

        [MaxLength(150)]
        [Column("foto_url")]
        public string? PhotoUrl { get; set; }

        [Column("activo")]
        public bool Active { get; set; }

        [Column("telegram_chat_id")]
        public long? TelegramChatId { get; set; }

        // Navigation
        public ICollection<Schedule> Schedules { get; set; }
        public ICollection<ClockEntry> ClockEntries { get; set; }
        public ICollection<Statistic> Statistics { get; set; }
        public ICollection<LeaveRequest> LeaveRequests { get; set; }
        public ICollection<RfidCard> RfidCards { get; set; }
        public ICollection<Notification> Notifications { get; set; }
        public ICollection<Incident> Incidents { get; set; }
        public ICollection<Justification> Justifications { get; set; }

        public Supervisor Supervisor { get; set; }
        public User User { get; set; }
    }
}
