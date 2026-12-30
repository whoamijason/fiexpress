using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("incidencia")]
    public class Incident
    {
        [Key]
        [Column("idIncidencia")]
        public int IncidentId { get; set; }

        [ForeignKey("Employee")]
        [Column("idIncidenciaEmpleado")]
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }

        [ForeignKey("Supervisor")]
        [Column("idIncidenciaSupervisor")]
        public int SupervisorId { get; set; }
        public Supervisor Supervisor { get; set; }

        [Column("fecha")]
        public DateOnly Date { get; set; }

        [MaxLength(100)]
        [Column("descripcion")]
        public string Description { get; set; }

        [Required, MaxLength(50)]
        [Column("tipo")]
        public string Type { get; set; }

        [Column("resuelta")]
        public bool Resolved { get; set; }

        [Column("fecha_de_resolucion")]
        public DateOnly? ResolutionDate { get; set; }

        // Collection of justifications
        public ICollection<Justification> Justifications { get; set; }
    }
}
