using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("rol")]
    public class Role
    {
        [Key]
        [Column("idRol")]
        public int RoleId { get; set; }

        [Required, MaxLength(50)]
        [Column("nombre")]
        public string Name { get; set; }

        [Required, MaxLength(100)]
        [Column("descripcion")]
        public string Description { get; set; }

        [Column("activo")]
        public bool Active { get; set; }

        // Navigation
        public ICollection<Employee> Employees { get; set; }
    }
}
