using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("justificacion")]
    public class Justification
    {
        [Key]
        [Column("idJustificacion")]
        public int JustificationId { get; set; }

        [ForeignKey("Supervisor")]
        [Column("idJustificacionSupervisor")]
        public int? SupervisorId { get; set; }
        public Supervisor Supervisor { get; set; }

        [ForeignKey("Employee")]
        [Column("idJustificacionEmpleado")]
        public int? EmployeeId { get; set; }
        public Employee Employee { get; set; }

        [MaxLength(50)]
        [Column("documento_url")]
        public string DocumentUrl { get; set; }

        [Required, MaxLength(50)]
        [Column("motivo")]
        public string Reason { get; set; }

        [Required, MaxLength(50)]
        [Column("estado")]
        public string Status { get; set; }

        [Column("fecha_revision")]
        public DateTime? ReviewDate { get; set; }
    }
}
