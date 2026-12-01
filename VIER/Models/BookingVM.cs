using System.ComponentModel.DataAnnotations;

#nullable disable

namespace VIER.Models
{
    // ===================== the guest's booking while it is being made =====================
    // kept in the session (as JSON) between the steps: dates -> rooms -> extras -> pay

    public class BookingCart
    {
        public DateOnly? CheckIn { get; set; }
        public DateOnly? CheckOut { get; set; }

        // who the next room is for (step 2 "Room 2: 2 adults, 0 children")
        public int Adults { get; set; } = 2;
        public int Children { get; set; } = 0;

        public List<CartRoom> Rooms { get; set; } = [];
        public List<CartExtra> Extras { get; set; } = [];

        // step 2: true = the "Select room for" bar is open (first room, "Add another room" or "Edit")
        public bool Picking { get; set; } = true;

        // step 2: the room being changed with "Edit" (null = adding a new room)
        public int? EditIndex { get; set; }

        public bool HasDates => CheckIn != null && CheckOut != null;
        public int Nights => HasDates ? CheckOut.Value.DayNumber - CheckIn.Value.DayNumber : 0;
    }

    // one reserved room (the real room number is given when the booking is paid)
    public class CartRoom
    {
        public int TypeId { get; set; }
        public int Adults { get; set; }
        public int Children { get; set; }
        public int Guests => Adults + Children;
    }

    // one extra (Additional Service) for one of the reserved rooms
    public class CartExtra
    {
        public int ServiceId { get; set; }
        public int RoomIndex { get; set; }      // 0 = first room in the cart
        public DateTime Time { get; set; }
        public int Quantity { get; set; }
        public int Days { get; set; }
        public string Note { get; set; }
    }

    // ===================== forms =====================

    // step 1: dates + who is staying in the first room
    public class BookingDatesVM
    {
        [Required(ErrorMessage = "Please choose your arrival date.")]
        public DateTime? CheckIn { get; set; }

        [Required(ErrorMessage = "Please choose your departure date.")]
        public DateTime? CheckOut { get; set; }

        [Range(1, 6, ErrorMessage = "Adults must be 1 to 6.")]
        public int Adults { get; set; } = 2;

        [Range(0, 5, ErrorMessage = "Children must be 0 to 5.")]
        public int Children { get; set; } = 0;
    }

    // step 3: add one extra
    public class BookingExtraVM
    {
        [Required(ErrorMessage = "Please choose a service.")]
        public int? ServiceId { get; set; }

        public int RoomIndex { get; set; }

        [Required(ErrorMessage = "Please choose a date.")]
        public DateTime? ServiceDate { get; set; }

        [Required(ErrorMessage = "Please choose a time.")]
        public string ServiceSlot { get; set; }

        [Range(1, 99, ErrorMessage = "Quantity must be 1 or more.")]
        public int Quantity { get; set; } = 1;

        [Range(1, 60, ErrorMessage = "Days must be 1 or more.")]
        public int Days { get; set; } = 1;

        [StringLength(200, ErrorMessage = "Note can be up to 200 characters.")]
        public string Note { get; set; }
    }

    // step 4: guest details + card
    public class BookingPayVM
    {
        [StringLength(200, ErrorMessage = "Special request can be up to 200 characters.")]
        public string SpecialRequest { get; set; }

        // card details are only checked, never saved (only card type + last 4 digits)
        [Required(ErrorMessage = "Card number is required.")]
        public string CardNumber { get; set; }

        [Required(ErrorMessage = "Expiry date is required.")]
        public string CardExpiry { get; set; }

        [Required(ErrorMessage = "CVV is required.")]
        public string CardCvv { get; set; }
    }

    // ===================== pages =====================

    // one room type card on step 2
    public class TypeCard
    {
        public RoomType Type { get; set; }
        public int Left { get; set; }           // free rooms for the dates (minus rooms already in the cart)
        public bool Fits { get; set; }          // the guests of the next room fit in this type
    }

    // step 2: room selection
    public class BookingRoomsVM
    {
        public BookingCart Cart { get; set; }
        public List<TypeCard> Cards { get; set; } = [];
        public Dictionary<int, RoomType> Types { get; set; } = [];   // for the cart summary
    }

    // step 3: extras
    public class BookingExtrasVM
    {
        public BookingCart Cart { get; set; }
        public List<Service> Services { get; set; } = [];
        public Dictionary<int, RoomType> Types { get; set; } = [];
        public Dictionary<int, Service> ServiceById { get; set; } = [];
        public BookingExtraVM Form { get; set; } = new();
        public int? OpenServiceId { get; set; }   // re-open the form of this service after an error
    }

    // step 4: pay
    public class BookingPayPageVM
    {
        public BookingCart Cart { get; set; }
        public Dictionary<int, RoomType> Types { get; set; } = [];
        public Dictionary<int, Service> ServiceById { get; set; } = [];
        public BookingPayVM Form { get; set; } = new();
        public User Guest { get; set; }
    }

    // one whole booking (all its rooms): confirmation, booking details and the printed invoice
    public class BookingDetailsVM
    {
        public string BookingRef { get; set; }
        public User Guest { get; set; }
        public List<Reservation> Rooms { get; set; } = [];
        public List<ServiceOrder> Extras { get; set; } = [];
        public string CardText { get; set; }
        public DateTime FreeCancelUntil { get; set; }

        public Reservation First => Rooms[0];

        // ---------- money (RM) ----------

        // a room's charge: nights x rate + adjustments
        // (a cancelled room only keeps what was not refunded)
        public static decimal RoomCharge(Reservation r)
        {
            var inv = r.Invoice;
            if (inv == null)
            {
                return r.NightlyRateCents * r.Nights / 100m;
            }

            if (inv.IsCancelled || r.Status == ReservationStatus.Cancelled)
            {
                return (PaidCents(inv) - RefundedCents(inv)) / 100m;
            }

            return (inv.NightlyRateCents * inv.Nights + inv.Adjustments.Sum(a => a.AmountCents)) / 100m;
        }

        // an extra's charge (a cancelled one only keeps what was not refunded)
        public static decimal ExtraCharge(ServiceOrder o)
        {
            return o.Status == "Cancelled" ? o.TotalPaid - (o.RefundAmount ?? 0) : o.TotalPaid;
        }

        public static long PaidCents(Invoice inv) => inv.Transactions.Where(t => t.Kind == TransactionKind.Payment).Sum(t => t.AmountCents);
        public static long RefundedCents(Invoice inv) => inv.Transactions.Where(t => t.Kind == TransactionKind.Refund).Sum(t => t.AmountCents);

        public decimal RoomsTotal => Rooms.Sum(RoomCharge);
        public decimal ExtrasTotal => Extras.Sum(ExtraCharge);
        public decimal Total => RoomsTotal + ExtrasTotal;

        public decimal Paid => Rooms.Where(r => r.Invoice != null).Sum(r => PaidCents(r.Invoice) / 100m) + Extras.Sum(o => o.TotalPaid);
        public decimal Refunded => Rooms.Where(r => r.Invoice != null).Sum(r => RefundedCents(r.Invoice) / 100m) + Extras.Sum(o => o.RefundAmount ?? 0);

        // what is still owed (0 for online bookings, they are paid in full)
        public decimal Balance => Total - (Paid - Refunded);

        // ---------- status of the whole booking ----------

        // Cancelled, Staying now, Completed or Upcoming (a translation key)
        public string StatusKey
        {
            get
            {
                if (Rooms.All(r => r.Status == ReservationStatus.Cancelled)) return "Cancelled";
                if (Rooms.Any(r => r.Status == ReservationStatus.CheckedIn)) return "StayingNow";
                if (Rooms.All(r => r.Status != ReservationStatus.Confirmed)) return "Completed";
                return "Upcoming";
            }
        }
    }
}
