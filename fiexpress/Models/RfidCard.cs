using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("tarjeta_rfid")]
    public class RfidCard
    {
        [Key]
        [Column("idRfid")]
        public int RfidCardId { get; set; }

        [Required, MaxLength(50)]
        [Column("codigo_rfid")]
        public string RfidCode { get; set; }

        [ForeignKey("Employee")]
        [Column("idEmpleadoAsignado")]
        public int AssignedEmployeeId { get; set; }
        public Employee Employee { get; set; }

        [Column("fecha_asignacion")]
        public DateOnly AssignedDate { get; set; }

        [Column("activo")]
        public bool Active { get; set; }
    }
}
