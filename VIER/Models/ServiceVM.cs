using System.ComponentModel.DataAnnotations;

#nullable disable

namespace VIER.Models
{
    // admin: add / edit a service (Figure 2.10)
    public class ServiceFormVM
    {
        public int Id { get; set; }     // 0 = new service

        [Required(ErrorMessage = "Name is required.")]
        [StringLength(60, MinimumLength = 3, ErrorMessage = "Name must be 3 to 60 characters.")]
        public string Name { get; set; }

        [StringLength(300, ErrorMessage = "Description can be up to 300 characters.")]
        public string Description { get; set; }

        [Required(ErrorMessage = "Price is required.")]
        [Range(typeof(decimal), "0.01", "999999.99", ErrorMessage = "Price must be more than 0.")]
        public decimal? Price { get; set; }

        [Required(ErrorMessage = "Please choose how the price is charged.")]
        public string ChargeUnit { get; set; }

        [Required(ErrorMessage = "Please choose a limit type.")]
        public string LimitType { get; set; } = "None";

        [Range(1, 9999, ErrorMessage = "Limit must be 1 or more.")]
        public int? LimitValue { get; set; }

        [Required(ErrorMessage = "Max per order is required.")]
        [Range(1, 99, ErrorMessage = "Max per order must be 1 to 99.")]
        public int? MaxPerOrder { get; set; } = 1;

        [Required(ErrorMessage = "Cut-off is required.")]
        [Range(0, 168, ErrorMessage = "Cut-off must be 0 to 168 hours.")]
        public int? CutOffHours { get; set; } = 0;

        [Required(ErrorMessage = "Standard time is required.")]
        [Range(1, 1440, ErrorMessage = "Standard time must be 1 to 1440 minutes.")]
        public int? StandardMinutes { get; set; }

        public bool IsRefundable { get; set; } = true;

        public bool IsTracked { get; set; } = true;

        [Required(ErrorMessage = "Please choose who handles it.")]
        public string HandledBy { get; set; }

        [Required(ErrorMessage = "Please choose a category.")]
        public string Category { get; set; }

        // opening hours (both empty = the normal 7:00 am to 10:00 pm)
        public TimeSpan? OpensAt { get; set; }
        public TimeSpan? ClosesAt { get; set; }

        // new photo (optional when editing, the old one is kept)
        public IFormFile Photo { get; set; }

        // photo already saved (shown in the form)
        public string ImagePath { get; set; }
    }

    // guest: order a service (Figure 2.5)
    public class OrderVM
    {
        public int ServiceId { get; set; }

        // which room of which booking (the reservation id)
        [Required(ErrorMessage = "Please choose your booking.")]
        public int? StayId { get; set; }

        [Required(ErrorMessage = "Please choose a date.")]
        [DataType(DataType.Date)]
        public DateTime? ServiceDate { get; set; }

        [Required(ErrorMessage = "Please choose a time.")]
        public string ServiceSlot { get; set; }

        [Range(1, 99, ErrorMessage = "Quantity must be 1 or more.")]
        public int Quantity { get; set; } = 1;

        [Range(1, 60, ErrorMessage = "Days must be 1 or more.")]
        public int Days { get; set; } = 1;

        [StringLength(200, ErrorMessage = "Note can be up to 200 characters.")]
        public string Note { get; set; }

        // card details are only checked, never saved (only card type + last 4 digits)
        [Required(ErrorMessage = "Card number is required.")]
        public string CardNumber { get; set; }

        [Required(ErrorMessage = "Expiry date is required.")]
        public string CardExpiry { get; set; }

        [Required(ErrorMessage = "CVV is required.")]
        public string CardCvv { get; set; }
    }

    // guest: report a problem during the stay
    public class ProblemVM
    {
        // which room (the reservation id)
        [Required(ErrorMessage = "Please choose your booking.")]
        public int? StayId { get; set; }

        [Required(ErrorMessage = "Please choose what kind of problem it is.")]
        public string Category { get; set; }

        [Required(ErrorMessage = "Please describe the problem.")]
        [StringLength(500, MinimumLength = 10, ErrorMessage = "Description must be 10 to 500 characters.")]
        public string Description { get; set; }
    }

    // guest: My Stay page = order list + Live Service Tracker
    public class MyStayVM
    {
        public List<StayInfo> Stays { get; set; } = [];
        public List<ServiceOrder> Orders { get; set; } = [];
        public List<MaintenanceRequest> Problems { get; set; } = [];
        public DateTime Now { get; set; }

        // things the hotel cancelled that the guest hasn't seen yet (banner at the top)
        public List<ServiceOrder> CancelledOrders { get; set; } = [];
        public List<MaintenanceRequest> CancelledProblems { get; set; } = [];

        // Booking & Reservation: rooms ready for online check-in ("Your room is ready")
        public List<Reservation> ReadyRooms { get; set; } = [];
    }

    // supervisor: Service Board
    public class ServiceBoardVM
    {
        public List<ServiceOrder> Orders { get; set; } = [];

        // Service Delivery task of each order (key = order id)
        public Dictionary<int, HousekeepingTask> Tasks { get; set; } = new();

        public Dictionary<string, int> Counts { get; set; } = new();
        public List<Service> Services { get; set; } = [];

        // filters
        public string Status { get; set; }
        public string Search { get; set; }
        public DateTime? Date { get; set; }
        public int? ServiceId { get; set; }

        // numbers at the top
        public int TodayOrders { get; set; }
        public int WaitingToStart { get; set; }
        public int InProgress { get; set; }
    }
}
