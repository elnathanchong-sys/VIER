using System.ComponentModel.DataAnnotations;

namespace Testing1.Models
{
    public class AdminLoginViewModel
    {
        [Required]
        [Display(Name = "Username")]
        public string Username { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{10,16}$", ErrorMessage = "Wrong format.")]
        [Display(Name = "Security Pass")]
        public string SecurityPass { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(SecurityPass), ErrorMessage = "Password does not match.")]
        [Display(Name = "Confirm Security Pass")]
        public string ConfirmSecurityPass { get; set; } = string.Empty;
    }
}
