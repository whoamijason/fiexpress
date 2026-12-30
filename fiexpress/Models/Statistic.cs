using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("estadistica")]
    public class Statistic
    {
        [Key]
        [Column("idEstadistica")]
        public int StatisticId { get; set; }

        [ForeignKey("Employee")]
        [Column("idEmpleadoEstadistica")]
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }

        [Column("fecha")]
        public DateOnly Date { get; set; }

        [Column("minutos_trabajados")]
        public int? WorkedMinutes { get; set; }

        [Column("minutos_retraso")]
        public int? LateMinutes { get; set; }

        [Column("minutos_extra")]
        public int? OvertimeMinutes { get; set; }

        [Column("asistencia")]
        public bool Attended { get; set; }

        [MaxLength(50)]
        [Column("estado_dia")]
        public string DayStatus { get; set; }
    }
}
