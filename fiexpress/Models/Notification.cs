using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("notificacion")]
    public class Notification
    {
        [Key]
        [Column("idNotificacion")]
        public int NotificationId { get; set; }

        [ForeignKey("Employee")]
        [Column("idNotificacionEmpleado")]
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }

        [Required, MaxLength(100)]
        [Column("titulo")]
        public string Title { get; set; }

        [Required, MaxLength(500)]
        [Column("mensaje")]
        public string Message { get; set; }

        [Required]
        [Column("leido")]
        public bool IsRead { get; set; } = false;

        [Column("fecha_envio")]
        public DateTime SentAt { get; set; }
    }
}
