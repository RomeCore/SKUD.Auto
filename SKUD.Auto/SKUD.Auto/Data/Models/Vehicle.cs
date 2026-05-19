using System.ComponentModel.DataAnnotations;

namespace SKUD.Auto.Data.Models
{
    public class Vehicle : BaseEntity
    {
        [Required]
        [MaxLength(20)]
        public string LicensePlate { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Brand { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Model { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Color { get; set; }
        [MaxLength(500)]
        public string? Description { get; set; }

        [Range(1900, 2100)]
        public int? Year { get; set; }

        // Внешний ключ
        [Required]
        public int OwnerId { get; set; }

        // Навигационные свойства
        public virtual Owner Owner { get; set; } = null!;
        public virtual ICollection<AccessRule> AccessRules { get; set; } = new List<AccessRule>();
        public virtual ICollection<JournalEntry> JournalEntries { get; set; } = new List<JournalEntry>();

        // Вычисляемое свойство
        public string FullDescription => $"{Brand} {Model} ({LicensePlate})";
    }
}