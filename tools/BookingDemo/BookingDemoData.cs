using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using VIER.Models;
using VIER.Services;
using static VIER.Models.PaymentMethod;
using static VIER.Models.ReservationStatus;

namespace VIER.BookingDemo;

internal static class BookingDemoData
{
    public const string Actor = "Manage Booking demo · local";
    public const string RoomNote = "Fictional room for local Manage Booking demos.";

    public static Guest[] Guests()
    {
        var helper = new Helper(new HttpContextAccessor());
        // Display samples only. Never call or message these numbers.
        (string Name, string Country, string Phone, bool Vip, string Preference)[] profiles =
        [
            ("Nadia Lim", "Malaysia", "+60 12 684 7291", false, ""),
            ("Aisha Rahman", "Malaysia", "+60 11 2846 5703", true, "Prefers a quiet room."),
            ("Kenji Sato", "Japan", "+81 90 4826 7315", false, "Twin beds when available."),
            ("Mei Tan", "Singapore", "+65 8542 6197", true, "Prefers a high floor."),
            ("Daniel Wong", "Malaysia", "+60 16 735 4082", false, "Late arrival."),
            ("Priya Nair", "India", "+91 98146 27503", false, "Travelling with family."),
            ("Ella Wilson", "Australia", "+61 491 572 549", false, "Prefers natural light."),
            ("Amir Hakim", "Malaysia", "+60 17 462 8519", false, "Business traveller."),
            ("Sofia Reyes", "Philippines", "+63 917 638 5241", true, "Prefers a sea view."),
            ("Lucas Martin", "France", "+33 1 99 00 48 26", false, "Early departure."),
            ("Hana Park", "South Korea", "+82 10 3728 6415", false, "Window seat requested for breakfast."),
            ("Grace Chen", "Taiwan", "+886 912 684 357", false, "First visit."),
            ("Ravi Kumar", "Malaysia", "+60 13 596 3274", false, "Inactive example profile.")
        ];

        return profiles.Select((p, i) => new Guest
        {
            Name = p.Name,
            Email = p.Name.ToLowerInvariant().Replace(' ', '.') + ".booking@example.test",
            Phone = p.Phone,
            Country = p.Country,
            IsVip = p.Vip,
            IsActive = i != 12,
            Notes = i == 0 ? "Fictional guest for local Manage Booking demonstrations."
                : "Fictional Manage Booking guest. " + p.Preference,
            HashedPassword = helper.HashPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)))
        }).ToArray();
    }

    public static RoomType[] RoomTypes()
    {
        RoomType[] types =
        [
            new()
            {
                Name = "Garden Twin", Capacity = 2, NightlyRateCents = 24_000,
                Description = "A twin room facing the garden, with a writing desk and a reading nook.",
                Amenities = "Twin beds, Garden view, Wi-Fi"
            },
            new()
            {
                Name = "Deluxe Sea View", Capacity = 3, NightlyRateCents = 38_000,
                Description = "A bright room overlooking the sea, with a king bed and a daybed.",
                Amenities = "King bed, Sea view, Daybed, Wi-Fi"
            },
            new()
            {
                Name = "Family Suite", Capacity = 4, NightlyRateCents = 56_000,
                Description = "A suite with a separate lounge and space for a family of four.",
                Amenities = "King bed, Twin beds, Lounge, Wi-Fi"
            }
        ];

        var created = Clock.Now.AddDays(-45);
        for (int floor = 1; floor <= types.Length; floor++)
        {
            var type = types[floor - 1];
            type.CreatedAt = created;
            for (int n = 1; n <= 6; n++)
            {
                type.Rooms.Add(new Room
                {
                    Number = $"{floor}{n:00}", Floor = floor, RoomType = type, Notes = RoomNote
                });
            }
        }
        return types;
    }

    public static List<Reservation> Stays(Guest[] guests, Dictionary<int, Room> rooms, DateOnly today)
    {
        var stays = new List<Reservation>();

        // The keys stay fixed even when an existing room number requires a different display number.
        void Stay(int guest, int number, int start, int end, ReservationStatus status, string bill,
            PaymentMethod method, string request, int count = 1, int children = 0, int adjustment = 0)
        {
            var customer = guests[guest];
            var room = rooms[number];
            if (!customer.IsActive || count > room.RoomType.Capacity || count <= children || children < 0 || start >= end)
                throw new InvalidOperationException($"Invalid demo stay for {customer.Name} in room {room.Number}.");

            var arrival = today.AddDays(start);
            var departure = today.AddDays(end);
            var stay = new Reservation
            {
                Customer = customer, CustomerEmail = customer.Email, Room = room, RoomId = room.Id,
                CheckIn = arrival, CheckOut = departure, Guests = count, Children = children,
                NightlyRateCents = room.RoomType.NightlyRateCents, Status = status, Notes = "Demo · " + request,
                CreatedOn = today.AddDays(Math.Min(-1, start - 4)), Channel = "Direct",
                CheckedInAt = status is CheckedIn or CheckedOut ? arrival.ToDateTime(new TimeOnly(15, 30)) : null,
                ActualCheckOut = status == CheckedOut ? departure : null, ReadySeen = status != Confirmed
            };
            stay.Invoice = CreateInvoice(stay, stays.Count + 1, today, bill, method, adjustment);
            stays.Add(stay);
        }

        Stay(1, 101, -26, -23, CheckedOut, "Paid", Cash, "Quiet room.", 2);
        Stay(0, 201, -19, -16, CheckedOut, "Paid", Card, "Late arrival.", 2);
        Stay(3, 301, -12, -9, CheckedOut, "Paid", BankTransfer, "Family weekend.", 4, 2);
        Stay(2, 103, -9, -7, NoShow, "Paid", Card, "Prepaid non-refundable stay.");
        Stay(6, 202, -8, -4, CheckedOut, "Paid", EWallet, "Breakfast included.", 2, 0, 4800);
        Stay(7, 102, -6, -3, CheckedOut, "Paid", Cash, "Business trip.");
        Stay(8, 303, -4, -1, CheckedOut, "Paid", Card, "Family visit.", 3, 1);
        Stay(1, 201, -2, 1, CheckedIn, "Paid", Card, "Quiet floor.", 2, 0, -3000);
        Stay(5, 301, -3, 2, CheckedIn, "Partially paid", BankTransfer, "Extra towels.", 4, 2, 9600);
        Stay(2, 101, -1, 3, CheckedIn, "Paid", EWallet, "Twin beds.", 2);
        Stay(0, 202, 0, 2, Confirmed, "Partially paid", Card, "Arriving late.", 2, 0, -2000);
        Stay(4, 102, 0, 1, Confirmed, "Unpaid", Cash, "Collect payment at reception.");
        Stay(8, 303, 1, 4, Confirmed, "Paid", BankTransfer, "Family holiday.", 3, 1);
        Stay(9, 103, 1, 3, Confirmed, "Unpaid", Cash, "Early departure.");
        Stay(6, 203, 2, 5, Confirmed, "Partially paid", EWallet, "Extra pillow.", 2);
        Stay(3, 302, 4, 7, Confirmed, "Paid", Card, "High floor.", 4, 2, -5000);
        Stay(7, 101, 5, 8, Confirmed, "Unpaid", Cash, "Work desk.");
        Stay(10, 203, 3, 5, Cancelled, "Cancelled", Card, "Plans changed. Deposit refunded.", 2);
        Stay(11, 302, 2, 4, Cancelled, "Refund due", EWallet, "Cancelled before arrival. Deposit awaiting refund.", 2);
        return stays;
    }

    private static Invoice CreateInvoice(Reservation stay, int sequence, DateOnly today, string bill,
        PaymentMethod method, int adjustment)
    {
        var invoice = new Invoice
        {
            Reservation = stay, Customer = stay.Customer, CustomerEmail = stay.CustomerEmail,
            IssuedOn = stay.CreatedOn, DueOn = stay.CheckOut,
            RoomDescription = $"{stay.Room.RoomType.Name} room {stay.Room.Number}",
            Nights = stay.Nights, NightlyRateCents = stay.NightlyRateCents,
            CheckIn = stay.CheckIn, CheckOut = stay.CheckOut, IsCancelled = stay.Status == Cancelled
        };

        void History(DateOnly date, string description) => invoice.History.Add(new InvoiceEvent
        {
            Invoice = invoice, RecordedOn = date, Description = description
        });

        History(stay.CreatedOn, "Invoice created with sample reservation.");
        if (adjustment != 0)
        {
            var note = adjustment > 0 ? "Breakfast package" : "Returning guest discount";
            invoice.Adjustments.Add(new InvoiceAdjustment
            {
                Invoice = invoice, RecordedOn = stay.CreatedOn, Description = note, AmountCents = adjustment
            });
            History(stay.CreatedOn, note + " · " + BillingRules.Money(adjustment));
        }

        // The cancelled examples both paid a deposit before the cancellation credit.
        var subtotal = BillingRules.Calculate(invoice).SubtotalCents;
        long amount = bill switch
        {
            "Paid" => subtotal,
            "Unpaid" => 0,
            "Partially paid" or "Cancelled" or "Refund due" => subtotal / 2,
            _ => throw new InvalidOperationException($"Unknown demo billing status: {bill}.")
        };

        PaymentEntry Record(DateOnly date, PaymentEntry? original = null)
        {
            bool refund = original != null;
            var entry = new PaymentEntry
            {
                Invoice = invoice, Kind = refund ? TransactionKind.Refund : TransactionKind.Payment,
                AmountCents = amount, Method = method, RecordedOn = date, OriginalPayment = original,
                Reference = $"DEMO-{sequence:00}-{(refund ? "R" : "P")}",
                Notes = refund ? "Simulated cancellation refund." : "Simulated guest payment."
            };
            invoice.Transactions.Add(entry);
            History(date, $"{entry.Kind} recorded · {BillingRules.Money(amount)} via {BillingRules.MethodLabel(method)}.");
            return entry;
        }

        var payment = amount > 0 ? Record(stay.CreatedOn) : null;
        if (stay.Status is CheckedIn or CheckedOut)
            History(stay.CheckIn, $"Guest checked in to room {stay.Room.Number}.");
        if (stay.Status == CheckedOut)
            History(stay.CheckOut, "Guest checked out. Invoice settled.");
        if (stay.Status == NoShow)
            History(stay.CheckOut, "No-show: the guest never checked in.");
        if (stay.Status == Cancelled)
        {
            History(today, "Cancelled at the front desk. Full bill credited. Record any outstanding refunds separately.");
            if (bill == "Cancelled" && payment != null)
                Record(today, payment);
        }

        if (BillingRules.Calculate(invoice).Status != bill)
            throw new InvalidOperationException($"Demo invoice {sequence} should be {bill}.");
        return invoice;
    }
}
