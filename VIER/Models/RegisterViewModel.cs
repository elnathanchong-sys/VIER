using System.ComponentModel.DataAnnotations;

namespace VIER.Models
{
    public class RegisterViewModel
    {
        [Required]
        [MaxLength(100)]
        [Display(Name = "Full Name")]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        [EmailAddress(ErrorMessage = "Wrong format.")]
        [RegularExpression(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", ErrorMessage = "Wrong format.")]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Day")]
        public int? DobDay { get; set; }

        [Required]
        [Display(Name = "Month")]
        public int? DobMonth { get; set; }

        [Required]
        [Display(Name = "Year")]
        public int? DobYear { get; set; }

        [Required]
        [Display(Name = "Gender")]
        public string Gender { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        [Display(Name = "Country")]
        public string Country { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Country Code")]
        public string CountryCode { get; set; } = "+60";

        [Required]
        [RegularExpression(@"^\d{7,15}$")]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).{8,16}$", ErrorMessage = "Wrong format.")]
        [DataType(DataType.Password)]
        [Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;

        [Required]
        [Compare("Password", ErrorMessage = "Password does not match.")]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm Password")]
        public string ConfirmPassword { get; set; } = string.Empty;

        public bool AgreeToTerms { get; set; }

        public bool ReceivePromotions { get; set; }
    }
}