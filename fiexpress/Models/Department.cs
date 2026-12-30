using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("departamento")]
    public class Department
    {
        [Key]
        [Column("idDepartamento")]
        public int DepartmentId { get; set; }

        [Required, MaxLength(70)]
        [Column("nombre")]
        public string Name { get; set; }

        [Required, MaxLength(50)]
        [Column("codigo")]
        public string Code { get; set; }

        [Column("activo")]
        public bool Active { get; set; }

        [Column("fecha_creacion")]
        public DateTime CreatedAt { get; set; }

        // Navigation
        public ICollection<Employee> Employees { get; set; }
        public ICollection<Supervisor> Supervisors { get; set; }
    }
}
