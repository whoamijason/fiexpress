using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace fiexpress.Models
{
    [Table("supervisor")]
    public class Supervisor
    {
        [Key]
        [Column("idSupervisor")]
        public int SupervisorId { get; set; }

        [ForeignKey("Employee")]
        [Column("idEmpleado_supervisor")]
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; }

        [ForeignKey("Department")]
        [Column("idDepartamento_supervisando")]
        public int DepartmentId { get; set; }
        public Department Department { get; set; }

        [Column("activo")]
        public bool Active { get; set; }

        // Navigation
        public ICollection<Incident> Incidents { get; set; }
        public ICollection<LeaveRequest> LeaveRequests { get; set; }
        public ICollection<Justification> Justifications { get; set; }
    }
}
