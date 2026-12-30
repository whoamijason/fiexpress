using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("auditoria")]
    public class AuditLog
    {
        [Key]
        [Column("idAuditoria")]
        public int AuditLogId { get; set; }

        [ForeignKey("User")]
        [Column("idAuditoriaUsuario")]
        public int UserId { get; set; }
        public User User { get; set; }

        [Required, MaxLength(50)]
        [Column("accion")]
        public string Action { get; set; }

        [MaxLength(50)]
        [Column("entidad_afectada")]
        public string AffectedEntity { get; set; }

        [Column("fecha_accion")]
        public DateTime ActionDate { get; set; }

        [Required, MaxLength(50)]
        [Column("ip")]
        public string IpAddress { get; set; }

        [Required, MaxLength(50)]
        [Column("descripcion")]
        public string Description { get; set; }
    }
}
