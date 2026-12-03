using Microsoft.AspNetCore.Authentication;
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
        var notGuest = NeedGuest(typeId == null ? "/Booking/Index" : "/Booking/Index?typeId=" + typeId);
        if (notGuest != null)
        {
            return notGuest;
        }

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
        var notGuest = NeedGuest("/Booking/Index");
        if (notGuest != null)
        {
            return notGuest;
        }

        ViewBag.TypeId = typeId;

        if (model.CheckIn != null && model.CheckOut != null)
        {
            string? error = BookingRules.CheckDates(DateOnly.FromDateTime(model.CheckIn.Value), DateOnly.FromDateTime(model.CheckOut.Value), Clock.Now);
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
        var start = DateOnly.FromDateTime(from ?? Clock.Today);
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
        var notGuest = NeedGuest("/Booking/Rooms");
        if (notGuest != null)
        {
            return notGuest;
        }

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
        var notGuest = NeedGuest("/Booking/Rooms");
        if (notGuest != null)
        {
            return notGuest;
        }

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
        var notGuest = NeedGuest("/Booking/Rooms");
        if (notGuest != null)
        {
            return notGuest;
        }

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
        var notGuest = NeedGuest("/Booking/Rooms");
        if (notGuest != null)
        {
            return notGuest;
        }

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
        var notGuest = NeedGuest("/Booking/Extras");
        if (notGuest != null)
        {
            return notGuest;
        }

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
        var notGuest = NeedGuest("/Booking/Extras");
        if (notGuest != null)
        {
            return notGuest;
        }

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

            string? reason = BookingRules.CheckExtra(db, cart, extra, service, type, sameService, Clock.Now);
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
            string bookingRef = BookingRules.Create(db, guest, cart, cardType, last4, model.SpecialRequest, Clock.Now);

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
            return RedirectToAction("Mine");
        }

        // check-in / cancel buttons and messages
        DateTime now = Clock.Now;
        foreach (var r in vm.Rooms)
        {
            // arriving today in a room under repair: move to another free room first (the guest never sees the number)
            BookingLinks.FixRoomForArrival(db, r, now);

            string? block = BookingLinks.CheckInBlock(db, r, now);
            if (block != null)
            {
                vm.CheckInBlocks[r.Id] = block;
            }
        }

        vm.CancelBlock = BookingLinks.CancelBlock(vm.Rooms, now);
        vm.CancelRefund = BookingLinks.CancelRefund(vm.Rooms, vm.Extras, now);
        vm.FreeCancel = now <= vm.FreeCancelUntil;

        return View(vm);
    }

    // GET: /Booking/Mine?tab=upcoming&page=1 (My bookings)
    [Authorize(Roles = "Guest")]
    public IActionResult Mine(string? tab, int? page)
    {
        const int perPage = 10;
        string email = CurrentEmail();

        // "Your room is ready" boxes (until the guest checks in)
        ViewBag.ReadyRooms = BookingLinks.ReadyNotices(db, email, Clock.Now).ToList();

        var rooms = db.Reservations
            .Include(r => r.Room).ThenInclude(m => m.RoomType)
            .Include(r => r.Invoice).ThenInclude(i => i.Transactions)
            .Include(r => r.Invoice).ThenInclude(i => i.Adjustments)
            .Where(r => r.CustomerEmail == email)
            .ToList();

        var ids = rooms.Select(r => r.Id).ToList();
        var extras = db.ServiceOrder
            .Where(o => o.ReservationId != null && ids.Contains(o.ReservationId.Value))
            .ToList();

        // one card per booking (online: BK code, front desk: VR code)
        var all = rooms
            .GroupBy(r => r.BookingRef ?? r.Code)
            .Select(g => new BookingDetailsVM
            {
                BookingRef = g.Key,
                Rooms = g.OrderBy(r => r.Id).ToList(),
                Extras = extras.Where(o => g.Any(r => r.Id == o.ReservationId)).ToList(),
                FreeCancelUntil = BookingRules.FreeCancelUntil(g.First().CheckIn)
            })
            .ToList();

        // which tab each booking belongs to
        string TabOf(BookingDetailsVM b) => b.StatusKey == "Cancelled" ? "cancelled"
                                          : b.StatusKey == "StayingNow" ? "now"
                                          : b.StatusKey == "Upcoming" ? "upcoming"
                                          : "past";

        // no tab chosen: "Now" if the guest is staying, else "Upcoming"
        if (tab != "now" && tab != "upcoming" && tab != "past" && tab != "cancelled")
        {
            tab = all.Any(b => TabOf(b) == "now") ? "now" : "upcoming";
        }

        var list = all.Where(b => TabOf(b) == tab).ToList();
        list = tab == "upcoming" || tab == "now"
            ? list.OrderBy(b => b.First.CheckIn).ToList()
            : list.OrderByDescending(b => b.First.CheckIn).ToList();

        int pageNo = PagerVM.Fix(page, list.Count, perPage);

        return View(new MyBookingsVM
        {
            Tab = tab,
            Bookings = list.Skip((pageNo - 1) * perPage).Take(perPage).ToList(),
            Counts = new Dictionary<string, int>
            {
                ["now"] = all.Count(b => TabOf(b) == "now"),
                ["upcoming"] = all.Count(b => TabOf(b) == "upcoming"),
                ["past"] = all.Count(b => TabOf(b) == "past"),
                ["cancelled"] = all.Count(b => TabOf(b) == "cancelled")
            },
            Pager = new PagerVM { Page = pageNo, PerPage = perPage, Total = list.Count, Link = "/Booking/Mine?tab=" + tab + "&page={0}" }
        });
    }

    // POST: /Booking/CheckIn (online check-in of one room, from 3:00 pm when the room is Ready)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Guest")]
    public IActionResult CheckIn(int id)
    {
        var r = FindRoom(id);
        var guest = db.Guest.Find(CurrentEmail());
        if (r == null || guest == null)
        {
            TempData["Error"] = "Booking not found.";
            return RedirectToAction("Mine");
        }

        string code = r.BookingRef ?? r.Code;

        // the room is being repaired: try to give the guest another free room first
        BookingLinks.FixRoomForArrival(db, r, Clock.Now);

        string? block = BookingLinks.CheckInBlock(db, r, Clock.Now);
        if (block != null)
        {
            TempData["Warning"] = block == "" ? "This room can't be checked in online." : block;
            return RedirectToAction("Details", new { id = code });
        }

        try
        {
            BookingLinks.CheckIn(db, r, guest, Clock.Now);
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Someone else changed this just now. Please try again.";
            return RedirectToAction("Details", new { id = code });
        }

        TempData["Info"] = $"Welcome to VIER! You are checked in to room {r.Room.Number}. Your key card is ready at the front desk.";
        return RedirectToAction("Details", new { id = code });
    }

    // POST: /Booking/CheckOut (the guest leaves, early is fine)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Guest")]
    public IActionResult CheckOut(int id)
    {
        var r = FindRoom(id);
        var guest = db.Guest.Find(CurrentEmail());
        if (r == null || guest == null)
        {
            TempData["Error"] = "Booking not found.";
            return RedirectToAction("Mine");
        }

        string code = r.BookingRef ?? r.Code;
        if (r.Status != ReservationStatus.CheckedIn)
        {
            TempData["Error"] = $"Room {r.Room.Number} is not checked in.";
            return RedirectToAction("Details", new { id = code });
        }

        try
        {
            BookingLinks.CheckOut(db, r, guest.Email, guest.Name, Clock.Now);
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Someone else changed this just now. Please try again.";
            return RedirectToAction("Details", new { id = code });
        }

        TempData["Info"] = $"You have checked out of room {r.Room.Number}. Thank you for staying with us!";
        return RedirectToAction("Details", new { id = code });
    }

    // POST: /Booking/CheckInAll (the big button: every room of the booking that is ready)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Guest")]
    public IActionResult CheckInAll(string id)
    {
        var vm = LoadDetails(id);
        var guest = db.Guest.Find(CurrentEmail());
        if (vm == null || guest == null)
        {
            TempData["Error"] = "Booking not found.";
            return RedirectToAction("Mine");
        }

        DateTime now = Clock.Now;
        List<string> numbers = [];

        try
        {
            foreach (var r in vm.Rooms)
            {
                BookingLinks.FixRoomForArrival(db, r, now);
                if (BookingLinks.CheckInBlock(db, r, now) == null)
                {
                    BookingLinks.CheckIn(db, r, guest, now);
                    numbers.Add(r.Room.Number);
                }
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Someone else changed this just now. Please try again.";
            return RedirectToAction("Details", new { id });
        }

        if (numbers.Count == 0)
        {
            TempData["Warning"] = "None of the rooms can be checked in right now.";
        }
        else
        {
            TempData["Info"] = $"Welcome to VIER! You are checked in to room {string.Join(", ", numbers)}. Your key cards are ready at the front desk.";
        }
        return RedirectToAction("Details", new { id });
    }

    // POST: /Booking/CheckOutAll (the big button: every room still checked in)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Guest")]
    public IActionResult CheckOutAll(string id)
    {
        var vm = LoadDetails(id);
        var guest = db.Guest.Find(CurrentEmail());
        if (vm == null || guest == null)
        {
            TempData["Error"] = "Booking not found.";
            return RedirectToAction("Mine");
        }

        var staying = vm.Rooms.Where(r => r.Status == ReservationStatus.CheckedIn).ToList();
        if (staying.Count == 0)
        {
            TempData["Error"] = "No room of this booking is checked in.";
            return RedirectToAction("Details", new { id });
        }

        try
        {
            foreach (var r in staying)
            {
                BookingLinks.CheckOut(db, r, guest.Email, guest.Name, Clock.Now);
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Someone else changed this just now. Please try again.";
            return RedirectToAction("Details", new { id });
        }

        TempData["Info"] = "You have checked out. Thank you for staying with us!";
        return RedirectToAction("Details", new { id });
    }

    // POST: /Booking/Cancel (the whole booking, every room)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Guest")]
    public IActionResult Cancel(string id)
    {
        var vm = LoadDetails(id);
        var guest = db.Guest.Find(CurrentEmail());
        if (vm == null || guest == null)
        {
            TempData["Error"] = "Booking not found.";
            return RedirectToAction("Mine");
        }

        DateTime now = Clock.Now;
        string? block = BookingLinks.CancelBlock(vm.Rooms, now);
        if (block != null)
        {
            TempData["Error"] = block;
            return RedirectToAction("Details", new { id });
        }

        decimal back = BookingLinks.CancelRefund(vm.Rooms, vm.Extras, now);

        try
        {
            BookingLinks.Cancel(db, vm.Rooms, guest, now);
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Someone else changed this just now. Please try again.";
            return RedirectToAction("Details", new { id });
        }

        if (back > 0)
        {
            TempData["Info"] = $"{id} is cancelled. {Helper.RM(back)} will be refunded to your card.";
        }
        else
        {
            TempData["Warning"] = $"{id} is cancelled. It was after the free cancellation time, so there is no refund.";
        }
        return RedirectToAction("Details", new { id });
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

    // Booking & Reservation: only a signed-in guest can reserve (anyone may look at the rooms).
    // Signed out: sign in first, then come back here. Staff account: told to use a guest account.
    private IActionResult? NeedGuest(string backTo)
    {
        if (User.IsInRole("Guest"))
        {
            return null;
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            TempData["Warning"] = "Rooms are reserved with a guest account. Please sign in as a guest.";
            return RedirectToAction("Rooms");
        }

        TempData["Info"] = "Please sign in or join as a guest to reserve a room.";
        return Challenge(new AuthenticationProperties { RedirectUri = backTo });
    }

    // one room (reservation) of the signed-in guest, with its room and invoice
    private Reservation? FindRoom(int id)
    {
        string email = CurrentEmail();
        return db.Reservations
            .Include(r => r.Room)
            .Include(r => r.Invoice).ThenInclude(i => i.Transactions)
            .Include(r => r.Invoice).ThenInclude(i => i.Adjustments)
            .FirstOrDefault(r => r.Id == id && r.CustomerEmail == email);
    }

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
        var types = AllTypes();

        // each service's form starts on its first free time in the stay (room 1, 1 person / item, 1 day)
        // e.g. breakfast: the morning after check-in, not check-in day (check-in is 3 pm)
        Dictionary<int, DateTime> firstTimes = [];
        if (cart.HasDates && cart.Rooms.Count > 0 && types.TryGetValue(cart.Rooms[0].TypeId, out var firstType))
        {
            var stay = BookingRules.CartStay(cart, 0, firstType);
            foreach (var s in services)
            {
                var others = ServiceRules.OtherOrders(db, s.Id, null);
                foreach (var e in cart.Extras.Where(e => e.ServiceId == s.Id))
                {
                    others.Add(new ServiceOrder { ServiceId = s.Id, ServiceTime = e.Time, Quantity = e.Quantity, Days = e.Days, Status = "Confirmed" });
                }

                DateTime? first = ServiceRules.NextAvailable(s, stay, 1, 1, others, Clock.Now);
                if (first != null)
                {
                    firstTimes[s.Id] = first.Value;
                }
            }
        }

        return new BookingExtrasVM
        {
            Cart = cart,
            Services = services,
            Types = types,
            ServiceById = db.Service.ToDictionary(s => s.Id),
            Form = new BookingExtraVM { ServiceDate = cart.CheckIn?.ToDateTime(TimeOnly.MinValue) },
            FirstTimes = firstTimes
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
