using System.ComponentModel.DataAnnotations;

#nullable disable

namespace VIER.Models
{
    // admin: add / edit a room type
    public class RoomTypeFormVM
    {
        public int Id { get; set; }             // 0 = new type
        public Guid Version { get; set; }       // concurrency check

        [Required(ErrorMessage = "Name is required.")]
        [StringLength(40, MinimumLength = 3, ErrorMessage = "Name must be 3 to 40 characters.")]
        public string Name { get; set; }

        [Required(ErrorMessage = "Description is required.")]
        [StringLength(500, MinimumLength = 10, ErrorMessage = "Description must be 10 to 500 characters.")]
        public string Description { get; set; }

        [StringLength(300, ErrorMessage = "Amenities can be up to 300 characters.")]
        public string Amenities { get; set; }

        [Required(ErrorMessage = "Capacity is required.")]
        [Range(1, 6, ErrorMessage = "Capacity must be 1 to 6.")]
        public int? Capacity { get; set; }

        [Required(ErrorMessage = "Rate is required.")]
        [Range(typeof(decimal), "1.00", "99999.99", ErrorMessage = "Rate must be RM 1.00 to RM 99,999.99.")]
        public decimal? NightlyRate { get; set; }

        // main photo (optional)
        public IFormFile Photo { get; set; }
        public string ImagePath { get; set; }

        // the 3 blocks under "View room details"
        public List<FeatureVM> Features { get; set; } = [new(), new(), new()];
    }

    // one feature block (all three fields are optional, but a block with a photo or text needs a title)
    public class FeatureVM
    {
        [StringLength(60, ErrorMessage = "Feature title can be up to 60 characters.")]
        public string Title { get; set; }

        [StringLength(300, ErrorMessage = "Feature text can be up to 300 characters.")]
        public string Text { get; set; }

        public IFormFile Photo { get; set; }
        public string ImagePath { get; set; }
    }

    // admin: add / edit a room
    public class RoomFormVM
    {
        public int Id { get; set; }             // 0 = new room
        public Guid Version { get; set; }

        [Required(ErrorMessage = "Room number is required.")]
        [RegularExpression(@"^\s*[A-Za-z0-9]{2,6}\s*$", ErrorMessage = "Room number must be 2 to 6 letters or digits.")]
        public string Number { get; set; }

        [Required(ErrorMessage = "Floor is required.")]
        [Range(1, 99, ErrorMessage = "Floor must be 1 to 99.")]
        public int? Floor { get; set; }

        [Required(ErrorMessage = "Please choose a room type.")]
        public int? RoomTypeId { get; set; }

        [StringLength(200, ErrorMessage = "Notes can be up to 200 characters.")]
        public string Notes { get; set; }
    }

    // admin: room list with filters
    public class RoomListVM
    {
        public List<Room> Rooms { get; set; } = [];
        public List<RoomType> Types { get; set; } = [];
        public HashSet<int> Occupied { get; set; } = [];         // rooms with a checked-in guest
        public Dictionary<int, int> Upcoming { get; set; } = [];  // room id -> upcoming bookings

        // filters (empty = all)
        public string Search { get; set; }      // room number or notes
        public int? Floor { get; set; }
        public int? TypeId { get; set; }
        public string Status { get; set; }      // Ready, Cleaning, Maintenance, Occupied
        public string Active { get; set; }      // yes, no
    }
}
