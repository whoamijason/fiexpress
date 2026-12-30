using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("fichaje")]
    public class ClockEntry
    {
        [Key]
        [Column("idFIchaje")] // Note: uppercase 'I' in the physical SQL Server column
        public int ClockEntryId { get; set; }

        [ForeignKey("Employee")]
        [Column("idEmpleadoFichaje")]
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }

        [Column("fecha")]
        public DateOnly Date { get; set; }

        [Column("hora")]
        public TimeOnly Time { get; set; }

        [Required, MaxLength(50)]
        [Column("tipo")]
        public string Type { get; set; }

        [MaxLength(50)]
        [Column("ip")]
        public string IpAddress { get; set; }

        [MaxLength(100)]
        [Column("observacion")]
        public string Observation { get; set; }
    }
}
