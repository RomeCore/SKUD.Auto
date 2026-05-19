using System.ComponentModel.DataAnnotations;

namespace SKUD.Auto.Data.Models
{
    public class AccessRule : BaseEntity
    {
        // Внешние ключи
        [Required]
        public int VehicleId { get; set; }

        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;
        [Required]
        public int CheckpointId { get; set; }

        // Основные свойства
        [Required]
        public TimeSpan? TimeFrom { get; set; }
        public TimeSpan? TimeTo { get; set; }
        
        [MaxLength(100)]
        public string? DaysOfWeek { get; set; }
        
        [MaxLength(500)]
        public string? Description { get; set; }
        public AccessType AccessType { get; set; }

        public DateTime? ValidFrom { get; set; }
        public DateTime? ValidTo { get; set; }
        
        public bool IsActive { get; set; } = true;

        // Навигационные свойства
        public virtual Vehicle Vehicle { get; set; } = null!;
        public virtual Checkpoint Checkpoint { get; set; } = null!;

        // Метод проверки валидности
        public bool IsValidAt(DateTime dateTime)
        {
            if (!IsActive)
                return false;

            if (ValidFrom.HasValue && dateTime < ValidFrom.Value)
                return false;

            if (ValidTo.HasValue && dateTime > ValidTo.Value)
                return false;

            return true;
        }
    }
}