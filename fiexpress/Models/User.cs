using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("usuario")]
    public class User
    {
        [Key]
        [Column("idUsuario")]
        public int UserId { get; set; }

        [ForeignKey("Employee")]
        [Column("idUsuarioEmpleado")]
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }

        [Required, MaxLength(50)]
        [Column("username")]
        public string Username { get; set; }

        [Required, MaxLength(35)]
        [Column("password")]
        public string Password { get; set; }

        [Column("ultimo_login")]
        public DateTime? LastLogin { get; set; }

        [Column("activo")]
        public bool Active { get; set; }

        // Navigation
        public ICollection<AuditLog> AuditLogs { get; set; }
        public ICollection<ChangeHistory> ChangeHistories { get; set; }
    }
}
