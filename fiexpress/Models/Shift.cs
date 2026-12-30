using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("turno")]
    public class Shift
    {
        [Key]
        [Column("idTurno")]
        public int ShiftId { get; set; }

        [Required, MaxLength(50)]
        [Column("nombre")]
        public string Name { get; set; }

        [Column("hora_entrada")]
        public TimeOnly StartTime { get; set; }

        [Column("hora_salida")]
        public TimeOnly EndTime { get; set; }

        [Column("tolerancia_minutos")]
        public int ToleranceMinutes { get; set; }

        [Column("lunes")]
        public bool Monday { get; set; }

        [Column("martes")]
        public bool Tuesday { get; set; }

        [Column("miercoles")]
        public bool Wednesday { get; set; }

        [Column("jueves")]
        public bool Thursday { get; set; }

        [Column("viernes")]
        public bool Friday { get; set; }

        [Column("sabado")]
        public bool Saturday { get; set; }

        [Column("domingo")]
        public bool Sunday { get; set; }

        [Column("activo")]
        public bool Active { get; set; }

        // Navigation
        public ICollection<Schedule> Schedules { get; set; }
    }
}
