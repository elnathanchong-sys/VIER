using System.ComponentModel.DataAnnotations;

#nullable disable

namespace VIER.Models
{
    // "Log request" pop-up form
    public class MaintenanceCreateVM
    {
        [Required(ErrorMessage = "Room number is required.")]
        [RegularExpression(@"^[A-Za-z0-9]{2,6}$", ErrorMessage = "Room number must be 2 to 6 letters or digits.")]
        public string RoomNumber { get; set; }

        [Required(ErrorMessage = "Please choose a category.")]
        public string Category { get; set; }

        [Required(ErrorMessage = "Please choose a priority.")]
        public string Priority { get; set; } = "Normal";

        [Required(ErrorMessage = "Please describe the problem.")]
        [StringLength(500, MinimumLength = 10, ErrorMessage = "Description must be 10 to 500 characters.")]
        public string Description { get; set; }
    }

    // everything the Maintenance Board page needs
    // (StaffWorkload is in HousekeepingVM.cs and is used for both boards)
    public class MaintenanceBoardVM
    {
        // active rooms for the room dropdown in the "new" pop-up
        public List<Room> Rooms { get; set; } = [];

        public List<StaffWorkload> Staff { get; set; } = [];
        public List<MaintenanceRequest> Requests { get; set; } = [];
        public Dictionary<string, int> Counts { get; set; } = new();

        public string Search { get; set; }
        public string Status { get; set; }
        public string Priority { get; set; }        // High, Normal, Low or empty = all

        public MaintenanceCreateVM NewRequest { get; set; } = new();
    }
}
