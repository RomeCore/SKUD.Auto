using System.ComponentModel.DataAnnotations;

namespace SKUD.Auto.Data.Models
{
    public class Camera : BaseEntity
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(500)]
        [Url]
        public string StreamUrl { get; set; } = string.Empty;

        public CameraStatus Status { get; set; } = CameraStatus.Active;

        public DateTime? LastActiveTime { get; set; }

        // Внешний ключ
        [Required]
        public int CheckpointId { get; set; }

        // Навигационные свойства
        public virtual Checkpoint Checkpoint { get; set; } = null!;
        public virtual ICollection<JournalEntry> JournalEntries { get; set; } = new List<JournalEntry>();
    }
}