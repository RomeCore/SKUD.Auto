using System.ComponentModel.DataAnnotations;

namespace SKUD.Auto.Data.Models
{
    public class Owner : BaseEntity
    {
        [Required]
        [MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? MiddleName { get; set; }

        [Required]
        [MaxLength(20)]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        // Навигационные свойства
        public virtual ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();

        // Вычисляемое свойство
        public string FullName => $"{LastName} {FirstName} {MiddleName}".Trim();
    }
}