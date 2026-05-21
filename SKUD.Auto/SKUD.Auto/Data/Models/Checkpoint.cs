using SKUD.Auto.Gate;
using System.ComponentModel.DataAnnotations;

namespace SKUD.Auto.Data.Models
{
    public class Checkpoint : BaseEntity
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        /// <summary>
        /// Имя контроллера, который будет вызываться для открытия шлагбаума. Используется в <see cref="GateControllerFactory.GetController(string)"/>.
        /// </summary>
        public string ControllerName { get; set; } = "";

        /// <summary>
        /// ID шлагбаума для открытия при помощи <see cref="IGateController.OpenGateAsync(int, CancellationToken)"/>.
        /// </summary>
        public string? RelayId { get; set; }

        public bool IsActive { get; set; } = true;

        [MaxLength(255)]
        public string? Location { get; set; }

        public virtual ICollection<Camera> Cameras { get; set; } = new List<Camera>();
        public virtual ICollection<AccessRule> AccessRules { get; set; } = new List<AccessRule>();
        public virtual ICollection<JournalEntry> JournalEntries { get; set; } = new List<JournalEntry>();
    }
}