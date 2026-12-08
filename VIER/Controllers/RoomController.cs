using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER.Controllers;

// admin: Room & Inventory - the real rooms (number, floor, type)
// the status (Ready / Cleaning / Maintenance) is set by the system, not on this page
[Authorize(Roles = "Admin")]
public class RoomController(DB db) : Controller
{
    // GET: /Room/Index
    public IActionResult Index(string? search, int? floor, int? typeId, string? status, string? active)
    {
        var vm = new RoomListVM
        {
            Search = search?.Trim(),
            Floor = floor,
            TypeId = typeId,
            Status = status,
            Active = active,
            Types = db.RoomTypes.OrderBy(t => t.NightlyRateCents).ToList()
        };

        var today = DateOnly.FromDateTime(Clock.Today);

        // rooms with a checked-in guest show as Occupied ("Occupied" is never saved)
        vm.Occupied = db.Reservations
            .Where(r => r.Status == ReservationStatus.CheckedIn)
            .Select(r => r.RoomId)
            .ToHashSet();

        // bookings still coming or staying, per room
        vm.Upcoming = db.Reservations
            .Where(r => (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn) && r.CheckOut > today)
            .GroupBy(r => r.RoomId)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionary(x => x.Key, x => x.Total);

        var query = db.Rooms.Include(r => r.RoomType).AsQueryable();

        // search by room number (or the notes, e.g. "lift")
        if (!string.IsNullOrEmpty(vm.Search))
        {
            string text = vm.Search.ToUpper();
            query = query.Where(r => r.Number.Contains(text) || (r.Notes != null && r.Notes.Contains(vm.Search)));
        }

        if (floor != null)
        {
            query = query.Where(r => r.Floor == floor);
        }

        if (typeId != null)
        {
            query = query.Where(r => r.RoomTypeId == typeId);
        }

        if (active == "yes")
        {
            query = query.Where(r => r.IsActive);
        }
        else if (active == "no")
        {
            query = query.Where(r => !r.IsActive);
        }

        var rooms = query.OrderBy(r => r.Floor).ThenBy(r => r.Number).ToList();

        // status filter (Occupied is worked out, so it is filtered after loading)
        if (status == "Occupied")
        {
            rooms = rooms.Where(r => vm.Occupied.Contains(r.Id)).ToList();
        }
        else if (Enum.TryParse(status, out OperationalStatus s))
        {
            rooms = rooms.Where(r => r.OperationalStatus == s).ToList();
        }

        vm.Rooms = rooms;
        // Booking & Reservation: bookings stuck in a room under repair (no free room to move them to)
        ViewBag.NeedsRoom = BookingLinks.NeedsRoom(db, Clock.Now);

        return View(vm);
    }

    // GET: /Room/Create
    public IActionResult Create(string? returnUrl)
    {
        ViewBag.ReturnUrl = Back(returnUrl);
        FillTypes(null);
        return View("Form", new RoomFormVM());
    }

    // POST: /Room/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(RoomFormVM model, string? returnUrl)
    {
        ViewBag.ReturnUrl = Back(returnUrl);
        string number = (model.Number ?? "").Trim().ToUpper();

        // a number like 701 is on floor 7 (the last two digits are the room on that floor)
        if (model.Floor != null && number.Length is 3 or 4 && number.All(char.IsDigit) &&
            int.Parse(number[..^2]) != model.Floor)
        {
            ModelState.AddModelError("Floor", $"Room {number} should be on floor {int.Parse(number[..^2])}.");
        }

        if (ModelState.GetValidationState("Number") == Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Valid &&
            db.Rooms.Any(r => r.Number == number))
        {
            ModelState.AddModelError("Number", $"Room {number} already exists.");
        }

        CheckType(model, null);

        if (!ModelState.IsValid)
        {
            FillTypes(null);
            return View("Form", model);
        }

        var room = new Room
        {
            Number = number,
            Floor = model.Floor!.Value,
            RoomTypeId = model.RoomTypeId!.Value,
            Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim(),
            OperationalStatus = OperationalStatus.Ready,
            IsActive = true
        };

        db.Rooms.Add(room);
        db.SaveChanges();

        TempData["Info"] = $"Room {room.Number} was added. Guests can book it now.";
        return Redirect(Back(returnUrl));
    }

    // GET: /Room/Edit/5
    public IActionResult Edit(int id, string? returnUrl)
    {
        ViewBag.ReturnUrl = Back(returnUrl);
        var r = db.Rooms.Find(id);
        if (r == null)
        {
            TempData["Error"] = "Room not found.";
            return Redirect(Back(returnUrl));
        }

        FillTypes(r.RoomTypeId);
        return View("Form", new RoomFormVM
        {
            Id = r.Id,
            Version = r.Version,
            Number = r.Number,
            Floor = r.Floor,
            RoomTypeId = r.RoomTypeId,
            Notes = r.Notes
        });
    }

    // POST: /Room/Edit
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(RoomFormVM model, string? returnUrl)
    {
        ViewBag.ReturnUrl = Back(returnUrl);
        var room = db.Rooms.Include(r => r.RoomType).FirstOrDefault(r => r.Id == model.Id);
        if (room == null)
        {
            TempData["Error"] = "Room not found.";
            return Redirect(Back(returnUrl));
        }

        // the number can't change after the room is made (tasks and bookings use it)
        model.Number = room.Number;
        ModelState.Remove("Number");

        CheckType(model, room.RoomTypeId);

        // moving a room to another type would break its bookings (they were booked and priced for this type)
        if (model.RoomTypeId != null && model.RoomTypeId != room.RoomTypeId)
        {
            string? reason = BlockReason(room);
            if (reason != null)
            {
                ModelState.AddModelError("RoomTypeId", reason + " Its type can't be changed.");
            }
        }

        if (!ModelState.IsValid)
        {
            FillTypes(room.RoomTypeId);
            return View("Form", model);
        }

        db.Entry(room).Property(r => r.Version).OriginalValue = model.Version;
        room.Floor = model.Floor!.Value;
        room.RoomTypeId = model.RoomTypeId!.Value;
        room.Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim();
        room.Version = Guid.NewGuid();

        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Someone else changed this just now. Please try again.";
            return RedirectToAction("Edit", new { id = model.Id, returnUrl = Back(returnUrl) });
        }

        TempData["Info"] = $"Room {room.Number} was updated.";
        return Redirect(Back(returnUrl));
    }

    // POST: /Room/Toggle (deactivate or activate)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Toggle(int id, string? returnUrl)
    {
        string back = Back(returnUrl);

        var room = db.Rooms.Find(id);
        if (room == null)
        {
            TempData["Error"] = "Room not found.";
            return Redirect(back);
        }

        if (room.IsActive)
        {
            // only a guest staying blocks it; upcoming bookings are moved below
            string? reason = BlockReason(room, stayingOnly: true);
            if (reason != null)
            {
                TempData["Error"] = reason + " It can't be deactivated.";
                return Redirect(back);
            }
        }

        // never deleted, so old bookings and tasks stay linked
        room.IsActive = !room.IsActive;
        room.Version = Guid.NewGuid();
        db.SaveChanges();

        if (room.IsActive)
        {
            TempData["Info"] = $"Room {room.Number} is active again. Guests can book it.";
            return Redirect(back);
        }

        // Booking & Reservation link: upcoming bookings move to another room, cancelled only if none is free
        var (moved, cancelled) = BookingLinks.RoomTurnedOff(db, room, Clock.Now);
        string info = $"Room {room.Number} was deactivated. It won't be given to new bookings.";
        if (moved > 0) info += $" {moved} upcoming booking(s) were moved to another room.";
        TempData["Info"] = info;
        if (cancelled > 0)
        {
            TempData["Warning"] = $"No other room was free for {cancelled} booking(s), so they were cancelled with a full refund and the guests were told.";
        }
        return Redirect(back);
    }

    // ===================== helpers =====================

    // the rooms list with the same search, filters (and page) as before; only this list is allowed
    private string Back(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            string path = returnUrl.Split('?')[0].TrimEnd('/').ToLower();
            if (path == "/room" || path == "/room/index")
            {
                return returnUrl;
            }
        }
        return "/Room/Index";
    }

    // why a room can't be deactivated or moved to another type (null = it can)
    private string? BlockReason(Room room, bool stayingOnly = false)
    {
        var today = DateOnly.FromDateTime(Clock.Today);

        var bookings = db.Reservations
            .Where(r => r.RoomId == room.Id && r.CheckOut > today &&
                        (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn))
            .OrderBy(r => r.CheckIn)
            .ToList();

        if (bookings.Any(r => r.Status == ReservationStatus.CheckedIn))
        {
            return $"Room {room.Number} has a guest staying in it.";
        }

        if (bookings.Count > 0 && !stayingOnly)
        {
            return $"Room {room.Number} has {bookings.Count} upcoming booking(s), the next on {bookings[0].CheckIn:d MMM yyyy}.";
        }

        return null;
    }

    // the chosen type must exist and be active (a room may keep its current type even if it was deactivated)
    private void CheckType(RoomFormVM model, int? currentTypeId)
    {
        if (model.RoomTypeId != null && model.RoomTypeId != currentTypeId &&
            !db.RoomTypes.Any(t => t.Id == model.RoomTypeId && t.IsActive))
        {
            ModelState.AddModelError("RoomTypeId", "Please choose a room type.");
        }
    }

    // types for the dropdown: active ones + the room's current type
    private void FillTypes(int? currentTypeId)
    {
        ViewBag.Types = db.RoomTypes
            .Where(t => t.IsActive || t.Id == currentTypeId)
            .OrderBy(t => t.NightlyRateCents)
            .ToList();
    }
}
