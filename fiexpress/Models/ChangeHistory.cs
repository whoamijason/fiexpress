using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("historial")]
    public class ChangeHistory
    {
        [Key]
        [Column("idHistorial")]
        public int ChangeHistoryId { get; set; }

        [ForeignKey("User")]
        [Column("idHistorialUsuario")]
        public int UserId { get; set; }
        public User User { get; set; }

        [MaxLength(50)]
        [Column("tabla_afectada")]
        public string AffectedTable { get; set; }

        [MaxLength(50)]
        [Column("tipo_cambio")]
        public string ChangeType { get; set; }

        [Column("fecha_cambio")]
        public DateTime ChangeDate { get; set; }

        [MaxLength(50)]
        [Column("descripcion")]
        public string Description { get; set; }
    }
}
