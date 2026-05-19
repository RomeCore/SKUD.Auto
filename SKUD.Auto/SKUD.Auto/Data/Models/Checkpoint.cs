using System.ComponentModel.DataAnnotations;

namespace SKUD.Auto.Data.Models
{
    public class Checkpoint : BaseEntity
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        [MaxLength(255)]
        public string? Location { get; set; }

        // Навигационные свойства
        public virtual ICollection<Camera> Cameras { get; set; } = new List<Camera>();
        public virtual ICollection<AccessRule> AccessRules { get; set; } = new List<AccessRule>();
        public virtual ICollection<JournalEntry> JournalEntries { get; set; } = new List<JournalEntry>();
    }
}