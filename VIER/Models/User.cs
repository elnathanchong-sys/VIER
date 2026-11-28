using System.ComponentModel.DataAnnotations;

namespace Testing1.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        public DateTime DateOfBirth { get; set; }

        [Required]
        [MaxLength(20)]
        public string Gender { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Country { get; set; } = string.Empty;

        [Required]
        [MaxLength(10)]
        public string CountryCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        public string Role { get; set; } = "User";

        public DateTime DateCreated { get; set; } = DateTime.Now;

        public bool IsBlacklisted { get; set; } = false;

        public bool IsBlacklistedForever { get; set; } = false;

        public DateTime? BlacklistedUntil { get; set; }

        [MaxLength(1000)]
        public string? BlacklistReason { get; set; }
    }
}