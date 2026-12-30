using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("horario")]
    public class Schedule
    {
        [Key]
        [Column("idHorario")]
        public int ScheduleId { get; set; }

        [ForeignKey("Employee")]
        [Column("idHorario_De_Empleado")]
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }

        [ForeignKey("Shift")]
        [Column("idTurno")]
        public int ShiftId { get; set; }
        public Shift Shift { get; set; }

        [Column("fecha_inicio")]
        public DateOnly StartDate { get; set; }

        [Column("fecha_fin")]
        public DateOnly? EndDate { get; set; }

        [Column("activo")]
        public bool Active { get; set; }
    }
}
