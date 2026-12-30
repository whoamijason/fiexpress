using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("configuracion")]
    public class Configuration
    {
        [Key]
        [Column("idConfiguracion")]
        public int ConfigurationId { get; set; }

        [Required, MaxLength(50)]
        [Column("clave")]
        public string Key { get; set; }

        [Required, MaxLength(50)]
        [Column("valor")]
        public string Value { get; set; }

        [Required, MaxLength(50)]
        [Column("descripcion")]
        public string Description { get; set; }

        [Column("ultima_modificacion")]
        public DateTime LastModified { get; set; }
    }
}
