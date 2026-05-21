using System.ComponentModel.DataAnnotations;

namespace SKUD.Auto.Data.Models
{
    /// <summary>
    /// Сотрудник / пользователь системы.
    /// </summary>
    public class User : BaseEntity
    {
        [Required, MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string Login { get; set; } = string.Empty;

        [Required, MaxLength(500)]
        public string PasswordHash { get; set; } = string.Empty;

        [MaxLength(255)]
        public string? Email { get; set; }

        [MaxLength(20)]
        public string? PhoneNumber { get; set; }

        /// <summary>
        /// Роль: Admin, Operator, Supervisor и т.д.
        /// </summary>
        [MaxLength(50)]
        public string Role { get; set; } = "Operator";
    }
}
