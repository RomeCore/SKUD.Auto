using System.ComponentModel.DataAnnotations;

namespace SKUD.Auto.Data.Models
{
    public class JournalEntry : BaseEntity
    {
        [Required]
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        [Required]
        [MaxLength(20)]
        public string LicensePlate { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? RecognizedPlate { get; set; }

        [Range(0, 1)]
        public float? RecognitionConfidence { get; set; }

        [Required]
        public AccessDecision Decision { get; set; }

        public string? DecisionReason { get; set; }

        // Внешние ключи
        [Required]
        public int CheckpointId { get; set; }

        public int? CameraId { get; set; }
        public int? VehicleId { get; set; }

        // Файлы
        [MaxLength(500)]
        public string? PhotoPath { get; set; }

        [MaxLength(500)]
        public string? PlatePhotoPath { get; set; }

        // Навигационные свойства
        public virtual Checkpoint Checkpoint { get; set; } = null!;
        public virtual Camera? Camera { get; set; }
        public virtual Vehicle? Vehicle { get; set; }
    }
}