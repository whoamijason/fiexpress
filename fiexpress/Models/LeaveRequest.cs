using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("permiso")]
    public class LeaveRequest
    {
        [Key]
        [Column("idPermiso")]
        public int LeaveRequestId { get; set; }

        [ForeignKey("Employee")]
        [Column("idPermisoEmpleado")]
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }

        [ForeignKey("Supervisor")]
        [Column("idPermisoSupervisor")]
        public int? SupervisorId { get; set; }
        public Supervisor Supervisor { get; set; }

        [Required, MaxLength(50)]
        [Column("tipo")]
        public string Type { get; set; }

        [Column("fecha_inicio")]
        public DateOnly StartDate { get; set; }

        [Column("fecha_fin")]
        public DateOnly EndDate { get; set; }

        [Required, MaxLength(50)]
        [Column("estado")]
        public string Status { get; set; }

        [Required, MaxLength(50)]
        [Column("motivo")]
        public string Reason { get; set; }

        [Column("fecha_solicitud")]
        public DateTime RequestedAt { get; set; }
    }
}
