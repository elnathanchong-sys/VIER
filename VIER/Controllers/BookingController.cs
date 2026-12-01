using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using VIER.Models;

namespace VIER.Controllers;

// guest: Booking & Reservation (Figure 2.22) - 1 dates, 2 rooms, 3 extras, 4 pay, 5 confirmation
// steps 1-3 can be used without signing in; paying needs a guest account
public class BookingController(DB db) : Controller
{
    private const string CartKey = "BookingCart";

    // ===================== step 1: dates =====================

    // GET: /Booking/Index (typeId: "Reserve" was pressed on a room before choosing dates)
    public IActionResult Index(int? typeId)
    {
        ViewBag.TypeId = typeId;
        var cart = LoadCart();
        var model = new BookingDatesVM
        {
            CheckIn = cart.CheckIn?.ToDateTime(TimeOnly.MinValue),
            CheckOut = cart.CheckOut?.ToDateTime(TimeOnly.MinValue),
            Adults = cart.Adults,
            Children = cart.Children
        };

        return View(model);
    }

    // POST: /Booking/Index
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Index(BookingDatesVM model, int? typeId)
    {
        ViewBag.TypeId = typeId;

        if (model.CheckIn != null && model.CheckOut != null)
        {
            string? error = BookingRules.CheckDates(DateOnly.FromDateTime(model.CheckIn.Value), DateOnly.FromDateTime(model.CheckOut.Value), DateTime.Now);
            if (error != null)
            {
                ModelState.AddModelError("CheckOut", error);
            }
        }

        if (model.Adults + model.Children > 6)
        {
            ModelState.AddModelError("Children", "A room takes up to 6 guests.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // a new search starts a new booking (rooms and extras depend on the dates)
        var cart = new BookingCart
        {
            CheckIn = DateOnly.FromDateTime(model.CheckIn!.Value),
            CheckOut = DateOnly.FromDateTime(model.CheckOut!.Value),
            Adults = model.Adults,
            Children = model.Children
        };
        SaveCart(cart);

        // always start at the top of the rooms page (the step bar and the stay box)
        return RedirectToAction("Rooms");
    }

    // GET: /Booking/SoldOut?from=2026-12-01 (JSON for the calendar: days with no free room)
    public IActionResult SoldOut(DateTime? from)
    {
        var start = DateOnly.FromDateTime(from ?? DateTime.Today);
        var days = BookingRules.SoldOutDays(db, start, start.AddDays(62));
        return Json(days.Select(d => d.ToString("yyyy-MM-dd")));
    }

    // ===================== step 2: rooms =====================

    // GET: /Booking/Select (the "Rooms" link in the menu)
    public IActionResult Select()
    {
        return RedirectToAction("Rooms");
    }

    // GET: /Booking/Rooms
    public IActionResult Rooms()
    {
        var cart = LoadCart();
        return View(BuildRooms(cart));
    }

    // POST: /Booking/Occupancy (who the next room is for)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Occupancy(int adults, int children)
    {
        var cart = LoadCart();
        cart.Adults = Math.Clamp(adults, 1, 6);
        cart.Children = Math.Clamp(children, 0, 5);
        SaveCart(cart);

        return RedirectToAction("Rooms");
    }

    // POST: /Booking/Reserve (add one room of this type to the booking)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Reserve(int typeId)
    {
        var cart = LoadCart();
        if (!cart.HasDates)
        {
            TempData["Warning"] = "Please choose your dates first.";
            return RedirectToAction("Index");
        }

        var type = db.RoomTypes.FirstOrDefault(t => t.Id == typeId && t.IsActive);
        if (type == null)
        {
            TempData["Error"] = "This room type is not available.";
            return RedirectToAction("Rooms");
        }

        if (cart.EditIndex == null && cart.Rooms.Count >= BookingRules.MaxRoomsPerBooking)
        {
            TempData["Error"] = $"One booking can have up to {BookingRules.MaxRoomsPerBooking} rooms.";
            return RedirectToAction("Rooms");
        }

        int guests = cart.Adults + cart.Children;
        if (guests > type.Capacity)
        {
            TempData["Error"] = $"{type.Name} rooms take up to {type.Capacity} guests.";
            return RedirectToAction("Rooms");
        }

        // editing a room: that room's place is given back first
        int? edit = cart.EditIndex != null && cart.EditIndex < cart.Rooms.Count ? cart.EditIndex : null;

        // free rooms minus the ones already in this cart
        int inCart = cart.Rooms.Where((r, i) => i != edit).Count(r => r.TypeId == type.Id);
        int left = BookingRules.FreeRooms(db, type.Id, cart.CheckIn!.Value, cart.CheckOut!.Value).Count - inCart;
        if (left <= 0)
        {
            TempData["Error"] = $"Sorry, no {type.Name} rooms are left for these dates.";
            return RedirectToAction("Rooms");
        }

        var room = new CartRoom { TypeId = type.Id, Adults = cart.Adults, Children = cart.Children };
        int number;

        if (edit != null)
        {
            // same place in the list, so its extras stay with it (they are checked again when paying)
            cart.Rooms[edit.Value] = room;
            number = edit.Value + 1;
        }
        else
        {
            cart.Rooms.Add(room);
            number = cart.Rooms.Count;
        }

        // close the "Select room for" bar until "Add another room" or "Edit"
        cart.Picking = false;
        cart.EditIndex = null;
        cart.Adults = 2;
        cart.Children = 0;
        SaveCart(cart);

        TempData["Info"] = $"Room {number}: {type.Name} chosen.";
        return RedirectToAction("Rooms");
    }

    // POST: /Booking/AddRoom ("Add another room")
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult AddRoom()
    {
        var cart = LoadCart();
        if (cart.Rooms.Count >= BookingRules.MaxRoomsPerBooking)
        {
            TempData["Error"] = $"One booking can have up to {BookingRules.MaxRoomsPerBooking} rooms.";
            return RedirectToAction("Rooms");
        }

        cart.Picking = true;
        cart.EditIndex = null;
        cart.Adults = 2;
        cart.Children = 0;
        SaveCart(cart);

        return RedirectToAction("Rooms");
    }

    // POST: /Booking/EditRoom (change the guests or the type of a chosen room)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult EditRoom(int index)
    {
        var cart = LoadCart();
        if (index >= 0 && index < cart.Rooms.Count)
        {
            cart.Picking = true;
            cart.EditIndex = index;
            cart.Adults = cart.Rooms[index].Adults;
            cart.Children = cart.Rooms[index].Children;
            SaveCart(cart);
        }

        return RedirectToAction("Rooms");
    }

    // POST: /Booking/CancelPick (close the "Select room for" bar without choosing)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult CancelPick()
    {
        var cart = LoadCart();
        if (cart.Rooms.Count > 0)
        {
            cart.Picking = false;
            cart.EditIndex = null;
            SaveCart(cart);
        }

        return RedirectToAction("Rooms");
    }

    // POST: /Booking/RemoveRoom
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult RemoveRoom(int index)
    {
        var cart = LoadCart();
        if (index >= 0 && index < cart.Rooms.Count)
        {
            cart.Rooms.RemoveAt(index);

            // extras of that room go too, and later rooms move up one place
            cart.Extras.RemoveAll(e => e.RoomIndex == index);
            foreach (var e in cart.Extras.Where(x => x.RoomIndex > index))
            {
                e.RoomIndex--;
            }

            // no rooms left: open the "Select room for" bar again
            cart.EditIndex = null;
            cart.Picking = cart.Picking || cart.Rooms.Count == 0;

            SaveCart(cart);
        }

        return RedirectToAction("Rooms");
    }

    // ===================== step 3: extras =====================

    // GET: /Booking/Extras
    public IActionResult Extras()
    {
        var cart = LoadCart();
        if (!cart.HasDates || cart.Rooms.Count == 0)
        {
            TempData["Warning"] = "Please choose at least one room.";
            return RedirectToAction("Rooms");
        }

        return View(BuildExtras(cart));
    }

    // POST: /Booking/AddExtra
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult AddExtra([Bind(Prefix = "Form")] BookingExtraVM model)
    {
        var cart = LoadCart();
        if (!cart.HasDates || cart.Rooms.Count == 0)
        {
            return RedirectToAction("Rooms");
        }

        var service = db.Service.FirstOrDefault(s => s.Id == model.ServiceId && s.IsActive);
        if (service == null)
        {
            TempData["Error"] = "This service is not available.";
            return RedirectToAction("Extras");
        }

        if (model.RoomIndex < 0 || model.RoomIndex >= cart.Rooms.Count)
        {
            ModelState.AddModelError("Form.RoomIndex", "Please choose a room.");
        }

        if (model.ServiceSlot != null && !ServiceRules.TimeSlots(service).Contains(model.ServiceSlot))
        {
            ModelState.AddModelError("Form.ServiceSlot", "Please choose a time from the list.");
        }

        // only per night / per day services use Days
        if (!ServiceRules.UsesDays(service.ChargeUnit))
        {
            model.Days = 1;
        }

        if (ModelState.IsValid)
        {
            var extra = new CartExtra
            {
                ServiceId = service.Id,
                RoomIndex = model.RoomIndex,
                Time = model.ServiceDate!.Value.Date.Add(TimeSpan.Parse(model.ServiceSlot)),
                Quantity = model.Quantity,
                Days = model.Days,
                Note = model.Note
            };

            var type = db.RoomTypes.Find(cart.Rooms[model.RoomIndex].TypeId)!;
            var sameService = cart.Extras.Where(e => e.ServiceId == service.Id).ToList();

            string? reason = BookingRules.CheckExtra(db, cart, extra, service, type, sameService, DateTime.Now);
            if (reason != null)
            {
                ModelState.AddModelError("Form.ServiceSlot", reason);
            }
            else
            {
                cart.Extras.Add(extra);
                SaveCart(cart);

                TempData["Info"] = $"{service.Name} added to your stay.";
                return RedirectToAction("Extras");
            }
        }

        // show the page again with the form of this service open and the errors inside
        var vm = BuildExtras(cart);
        vm.Form = model;
        vm.OpenServiceId = service.Id;
        return View("Extras", vm);
    }

    // POST: /Booking/RemoveExtra
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult RemoveExtra(int index)
    {
        var cart = LoadCart();
        if (index >= 0 && index < cart.Extras.Count)
        {
            cart.Extras.RemoveAt(index);
            SaveCart(cart);
        }

        return RedirectToAction("Extras");
    }

    // ===================== step 4: guest details + pay =====================

    // GET: /Booking/Pay
    [Authorize(Roles = "Guest")]
    public IActionResult Pay()
    {
        var cart = LoadCart();
        if (!cart.HasDates || cart.Rooms.Count == 0)
        {
            TempData["Warning"] = "Please choose at least one room.";
            return RedirectToAction("Rooms");
        }

        return View(BuildPay(cart));
    }

    // POST: /Booking/Pay
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Guest")]
    public IActionResult Pay([Bind(Prefix = "Form")] BookingPayVM model)
    {
        var cart = LoadCart();
        if (!cart.HasDates || cart.Rooms.Count == 0)
        {
            TempData["Warning"] = "Please choose at least one room.";
            return RedirectToAction("Rooms");
        }

        // card check (same rules as Additional Services: 16 digits, Visa / MasterCard, Luhn, expiry, CVV)
        string cardType = "", last4 = "";
        if (ModelState.IsValid)
        {
            string? cardError = ServiceRules.CheckCard(model.CardNumber, model.CardExpiry, model.CardCvv, out cardType, out last4);
            if (cardError != null)
            {
                ModelState.AddModelError("Form.CardNumber", cardError);
            }
        }

        if (!ModelState.IsValid)
        {
            var vm = BuildPay(cart);
            vm.Form = model;
            ClearCard(vm.Form);
            return View(vm);
        }

        var guest = db.Guest.Find(CurrentEmail());
        if (guest == null)
        {
            TempData["Error"] = "Please sign in with a guest account to book.";
            return RedirectToAction("Rooms");
        }

        try
        {
            string bookingRef = BookingRules.Create(db, guest, cart, cardType, last4, model.SpecialRequest, DateTime.Now);

            // the booking is saved, so the cart is finished
            HttpContext.Session.Remove(CartKey);

            TempData["Info"] = $"Payment successful. Your booking {bookingRef} is confirmed.";
            return RedirectToAction("Confirmation", new { id = bookingRef });
        }
        catch (BookingException error)
        {
            // e.g. someone else took the last room: back to the rooms with the reason
            TempData["Error"] = error.Message;
            return RedirectToAction("Rooms");
        }
        catch (DbUpdateException)
        {
            // rare: an order number was taken at the same moment, nothing was saved
            TempData["Error"] = "Something went wrong while saving. You were not charged, please try again.";
            return RedirectToAction("Pay");
        }
    }

    // ===================== step 5: confirmation =====================

    // GET: /Booking/Confirmation/BK-251202-001
    [Authorize(Roles = "Guest")]
    public IActionResult Confirmation(string id)
    {
        var vm = LoadDetails(id);
        if (vm == null)
        {
            TempData["Error"] = "Booking not found.";
            return RedirectToAction("Index", "Home");
        }

        return View(vm);
    }

    // ===================== the guest's booking (opened from My Stay) =====================

    // GET: /Booking/Details/BK-251202-001 (or VR-0012 for a front-desk booking)
    [Authorize(Roles = "Guest")]
    public IActionResult Details(string id)
    {
        var vm = LoadDetails(id);
        if (vm == null)
        {
            TempData["Error"] = "Booking not found.";
            return RedirectToAction("MyStay", "Order");
        }

        return View(vm);
    }

    // GET: /Booking/Invoice/BK-251202-001 (one printable invoice for the whole booking)
    [Authorize(Roles = "Guest")]
    public IActionResult Invoice(string id)
    {
        var vm = LoadDetails(id);
        if (vm == null)
        {
            TempData["Error"] = "Booking not found.";
            return RedirectToAction("MyStay", "Order");
        }

        return View(vm);
    }

    // ===================== helpers =====================

    // every room of one booking of the signed-in guest, with invoices and extras (null = not theirs / not found)
    private BookingDetailsVM? LoadDetails(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        string email = CurrentEmail();
        var query = db.Reservations
            .Include(r => r.Room).ThenInclude(m => m.RoomType)
            .Include(r => r.Invoice).ThenInclude(i => i.Transactions)
            .Include(r => r.Invoice).ThenInclude(i => i.Adjustments)
            .Where(r => r.CustomerEmail == email);

        // front-desk bookings have no BK code, they are shown as VR-0012 (the reservation id)
        if (id.StartsWith("VR-") && int.TryParse(id.Substring(3), out int reservationId))
        {
            query = query.Where(r => r.Id == reservationId && r.BookingRef == null);
        }
        else
        {
            query = query.Where(r => r.BookingRef == id);
        }

        var rooms = query.OrderBy(r => r.Id).ToList();
        if (rooms.Count == 0)
        {
            return null;
        }

        var ids = rooms.Select(r => r.Id).ToList();
        var extras = db.ServiceOrder
            .Include(o => o.Service)
            .Where(o => o.ReservationId != null && ids.Contains(o.ReservationId.Value))
            .OrderBy(o => o.ServiceTime)
            .ToList();

        var payment = rooms
            .Where(r => r.Invoice != null)
            .SelectMany(r => r.Invoice.Transactions)
            .FirstOrDefault(t => t.Kind == TransactionKind.Payment);

        return new BookingDetailsVM
        {
            BookingRef = id,
            Guest = db.User.Find(email),
            Rooms = rooms,
            Extras = extras,
            CardText = payment?.Reference ?? "",
            FreeCancelUntil = BookingRules.FreeCancelUntil(rooms[0].CheckIn)
        };
    }

    private string CurrentEmail()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }

    // the cart is kept in the session as JSON
    private BookingCart LoadCart()
    {
        string? json = HttpContext.Session.GetString(CartKey);
        return json == null ? new BookingCart() : JsonSerializer.Deserialize<BookingCart>(json) ?? new BookingCart();
    }

    private void SaveCart(BookingCart cart)
    {
        HttpContext.Session.SetString(CartKey, JsonSerializer.Serialize(cart));
    }

    private Dictionary<int, RoomType> AllTypes()
    {
        return db.RoomTypes.Include(t => t.Features).ToDictionary(t => t.Id);
    }

    // step 2 data: every active type, with how many are left for the dates
    private BookingRoomsVM BuildRooms(BookingCart cart)
    {
        var vm = new BookingRoomsVM { Cart = cart, Types = AllTypes() };
        int guests = cart.Adults + cart.Children;

        foreach (var type in vm.Types.Values.Where(t => t.IsActive).OrderBy(t => t.NightlyRateCents))
        {
            int left = 0;
            if (cart.HasDates)
            {
                left = BookingRules.FreeRooms(db, type.Id, cart.CheckIn!.Value, cart.CheckOut!.Value).Count -
                       cart.Rooms.Count(r => r.TypeId == type.Id);
            }

            vm.Cards.Add(new TypeCard { Type = type, Left = Math.Max(0, left), Fits = guests <= type.Capacity });
        }

        // types that fit the guests first, then the rest (greyed out)
        vm.Cards = vm.Cards.OrderByDescending(c => c.Fits).ToList();
        return vm;
    }

    private BookingExtrasVM BuildExtras(BookingCart cart)
    {
        var services = db.Service.Where(s => s.IsActive).OrderBy(s => s.Category).ThenBy(s => s.Name).ToList();

        return new BookingExtrasVM
        {
            Cart = cart,
            Services = services,
            Types = AllTypes(),
            ServiceById = db.Service.ToDictionary(s => s.Id),
            Form = new BookingExtraVM { ServiceDate = cart.CheckIn?.ToDateTime(TimeOnly.MinValue) }
        };
    }

    private BookingPayPageVM BuildPay(BookingCart cart)
    {
        return new BookingPayPageVM
        {
            Cart = cart,
            Types = AllTypes(),
            ServiceById = db.Service.ToDictionary(s => s.Id),
            Guest = db.User.Find(CurrentEmail())
        };
    }

    // never send the card number or CVV back to the page
    private static void ClearCard(BookingPayVM model)
    {
        model.CardNumber = "";
        model.CardExpiry = "";
        model.CardCvv = "";
    }
}
