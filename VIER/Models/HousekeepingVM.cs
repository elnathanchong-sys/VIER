using System.ComponentModel.DataAnnotations;

#nullable disable

namespace VIER.Models
{
    // "New task" pop-up form
    public class HousekeepingCreateVM
    {
        [Required(ErrorMessage = "Room number is required.")]
        [RegularExpression(@"^[A-Za-z0-9]{2,6}$", ErrorMessage = "Room number must be 2 to 6 letters or digits.")]
        public string RoomNumber { get; set; }

        [Required(ErrorMessage = "Please choose a task type.")]
        public string TaskType { get; set; }

        [Required(ErrorMessage = "Please choose a priority.")]
        public string Priority { get; set; } = "Normal";

        [StringLength(200, ErrorMessage = "Notes can be up to 200 characters.")]
        public string Notes { get; set; }
    }

    // one housekeeper card on the board
    public class StaffWorkload
    {
        public string Email { get; set; }
        public string Name { get; set; }
        public int OpenTasks { get; set; }
        public string CurrentRoom { get; set; }    // room being cleaned now (null = not busy)

        public bool IsBusy => CurrentRoom != null;
    }

    // everything the Cleaning Board page needs
    public class HousekeepingBoardVM
    {
        // active rooms for the room dropdown in the "new" pop-up
        public List<Room> Rooms { get; set; } = [];

        public List<StaffWorkload> Staff { get; set; } = [];
        public List<HousekeepingTask> Tasks { get; set; } = [];
        public Dictionary<string, int> Counts { get; set; } = new();

        public string Search { get; set; }
        public string Status { get; set; }
        public string View { get; set; }            // "tasks" or "daily" (the two tabs at the top)
        public string Priority { get; set; }        // High, Normal, Low or empty = all

        // how many rows each top tab has (open + closed today)
        public int TaskTotal { get; set; }
        public int DailyTotal { get; set; }

        public HousekeepingCreateVM NewTask { get; set; } = new();
    }
}
