using System.ComponentModel.DataAnnotations;

namespace VIER.Models
{
    public class EditProfileViewModel
    {
        public string Name { get; set; } = string.Empty;
        public int? DobDay { get; set; }
        public int? DobMonth { get; set; }
        public int? DobYear { get; set; }
        public string Gender { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string CountryCode { get; set; } = "+60";

        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; } = string.Empty;
    }
}