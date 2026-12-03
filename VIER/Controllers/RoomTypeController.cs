using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER.Controllers;

// admin: Room & Inventory - room types (name, photo, price, capacity, feature blocks)
[Authorize(Roles = "Admin")]
public class RoomTypeController(DB db, IWebHostEnvironment en) : Controller
{
    // photo rules (same as services and banners)
    private const long MaxBytes = 5 * 1024 * 1024; // 5 MB
    private static readonly string[] AllowedTypes = [".jpg", ".jpeg", ".png", ".webp"];

    // GET: /RoomType/Index
    public IActionResult Index()
    {
        var types = db.RoomTypes
            .Include(t => t.Rooms)
            .OrderByDescending(t => t.IsActive)
            .ThenBy(t => t.NightlyRateCents)
            .ToList();

        ViewBag.Upcoming = UpcomingByType();
        return View(types);
    }

    // GET: /RoomType/Create
    public IActionResult Create()
    {
        return View("Form", new RoomTypeFormVM());
    }

    // POST: /RoomType/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(RoomTypeFormVM model)
    {
        CheckForm(model);

        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var type = new RoomType { IsActive = true, CreatedAt = Clock.Now };
        CopyForm(model, type);
        db.RoomTypes.Add(type);
        db.SaveChanges();

        TempData["Info"] = $"{type.Name} was added. Add rooms of this type on the Rooms page.";
        return RedirectToAction("Index");
    }

    // GET: /RoomType/Edit/5
    public IActionResult Edit(int id)
    {
        var t = db.RoomTypes.Include(x => x.Features).FirstOrDefault(x => x.Id == id);
        if (t == null)
        {
            TempData["Error"] = "Room type not found.";
            return RedirectToAction("Index");
        }

        var model = new RoomTypeFormVM
        {
            Id = t.Id,
            Version = t.Version,
            Name = t.Name,
            Description = t.Description,
            Amenities = t.Amenities,
            Capacity = t.Capacity,
            NightlyRate = t.NightlyRate,
            ImagePath = t.ImagePath
        };

        // the 3 feature blocks (empty ones stay empty)
        foreach (var f in t.Features)
        {
            if (f.SortOrder >= 1 && f.SortOrder <= 3)
            {
                model.Features[f.SortOrder - 1] = new FeatureVM { Title = f.Title, Text = f.Text, ImagePath = f.ImagePath };
            }
        }

        return View("Form", model);
    }

    // POST: /RoomType/Edit
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(RoomTypeFormVM model)
    {
        var type = db.RoomTypes.Include(x => x.Features).FirstOrDefault(x => x.Id == model.Id);
        if (type == null)
        {
            TempData["Error"] = "Room type not found.";
            return RedirectToAction("Index");
        }

        CheckForm(model);

        if (!ModelState.IsValid)
        {
            // keep showing the photos that are already saved
            model.ImagePath = type.ImagePath;
            KeepFeaturePhotos(model, type);
            return View("Form", model);
        }

        // someone else saved this type since the form was opened
        db.Entry(type).Property(x => x.Version).OriginalValue = model.Version;

        // old bookings keep the price they paid (Reservation.NightlyRateCents)
        CopyForm(model, type);

        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Someone else changed this just now. Please try again.";
            return RedirectToAction("Edit", new { id = model.Id });
        }

        TempData["Info"] = $"{type.Name} was updated.";
        return RedirectToAction("Index");
    }

    // POST: /RoomType/Toggle (deactivate or activate)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Toggle(int id)
    {
        var type = db.RoomTypes.Find(id);
        if (type == null)
        {
            TempData["Error"] = "Room type not found.";
            return RedirectToAction("Index");
        }

        // never deleted, so old bookings stay linked
        type.IsActive = !type.IsActive;
        type.Version = Guid.NewGuid();
        db.SaveChanges();

        // Booking & Reservation link: upcoming bookings are cancelled and refunded (guests staying now stay)
        if (type.IsActive)
        {
            int told = BookingLinks.RoomTypeTurnedOn(db, type);
            TempData["Info"] = $"{type.Name} is active again. Guests can book it." +
                               (told > 0 ? $" {told} guest(s) were told it is back." : "");
        }
        else
        {
            var (rooms, guests) = BookingLinks.RoomTypeTurnedOff(db, type, Clock.Now);
            TempData["Info"] = $"{type.Name} was deactivated. Guests can't see it, old bookings are kept.";
            if (rooms > 0)
            {
                TempData["Warning"] = $"{rooms} upcoming room booking(s) were cancelled with a full refund (extras included). {guests} guest(s) were told.";
            }
        }
        return RedirectToAction("Index");
    }

    // ===================== helpers =====================

    // upcoming bookings (not finished, check-out after today) per room type
    private Dictionary<int, int> UpcomingByType()
    {
        var today = DateOnly.FromDateTime(Clock.Today);

        return db.Reservations
            .Where(r => (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn) && r.CheckOut > today)
            .GroupBy(r => r.Room.RoomTypeId)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionary(x => x.Key, x => x.Total);
    }

    // rules that the data annotations can't check by themselves
    private void CheckForm(RoomTypeFormVM model)
    {
        // name must be unique (not counting this type when editing)
        if (!string.IsNullOrWhiteSpace(model.Name))
        {
            string name = model.Name.Trim().ToLower();
            if (db.RoomTypes.Any(t => t.Name.ToLower() == name && t.Id != model.Id))
            {
                ModelState.AddModelError("Name", "Name already used.");
            }
        }

        // a type can't hold fewer guests than a booking that is still coming
        if (model.Id != 0 && model.Capacity != null)
        {
            var today = DateOnly.FromDateTime(Clock.Today);
            int biggest = db.Reservations
                .Where(r => r.Room.RoomTypeId == model.Id && r.CheckOut > today &&
                            (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn))
                .Select(r => (int?)r.Guests)
                .Max() ?? 0;

            if (model.Capacity < biggest)
            {
                ModelState.AddModelError("Capacity", $"An upcoming booking has {biggest} guests, so capacity can't be lower than {biggest}.");
            }
        }

        CheckPhoto(model.Photo, "Photo");

        for (int i = 0; i < model.Features.Count && i < 3; i++)
        {
            var f = model.Features[i];
            CheckPhoto(f.Photo, $"Features[{i}].Photo");

            // a block with a photo or text needs a title
            bool used = !string.IsNullOrWhiteSpace(f.Text) || f.Photo != null || f.ImagePath != null;
            if (used && string.IsNullOrWhiteSpace(f.Title))
            {
                ModelState.AddModelError($"Features[{i}].Title", "Please give this feature a title.");
            }
        }
    }

    // photo is optional, but must be a small JPG / PNG / WEBP
    private void CheckPhoto(IFormFile? photo, string field)
    {
        if (photo == null)
        {
            return;
        }

        string ext = Path.GetExtension(photo.FileName).ToLower();
        if (!AllowedTypes.Contains(ext) || !photo.ContentType.StartsWith("image/"))
        {
            ModelState.AddModelError(field, "Only JPG, PNG or WEBP photos are allowed.");
        }
        else if (photo.Length > MaxBytes)
        {
            ModelState.AddModelError(field, "The photo must be 5 MB or smaller.");
        }
    }

    // copy the form into the table row (+ save new photos)
    private void CopyForm(RoomTypeFormVM model, RoomType type)
    {
        type.Name = model.Name.Trim();
        type.Description = model.Description.Trim();
        type.Amenities = string.IsNullOrWhiteSpace(model.Amenities) ? null : model.Amenities.Trim();
        type.Capacity = model.Capacity!.Value;
        type.NightlyRateCents = (long)Math.Round(model.NightlyRate!.Value * 100);
        type.Version = Guid.NewGuid();

        // a new main photo replaces the old one
        if (model.Photo != null)
        {
            DeletePhoto(type.ImagePath);
            type.ImagePath = SavePhoto(model.Photo);
        }

        // feature blocks 1 to 3
        for (int i = 0; i < 3; i++)
        {
            var form = model.Features.ElementAtOrDefault(i) ?? new FeatureVM();
            var row = type.Features.FirstOrDefault(f => f.SortOrder == i + 1);
            bool empty = string.IsNullOrWhiteSpace(form.Title);

            // emptied block: remove it (and its photo)
            if (empty)
            {
                if (row != null)
                {
                    DeletePhoto(row.ImagePath);
                    type.Features.Remove(row);
                }
                continue;
            }

            if (row == null)
            {
                row = new RoomTypeFeature { SortOrder = i + 1 };
                type.Features.Add(row);
            }

            row.Title = form.Title.Trim();
            row.Text = string.IsNullOrWhiteSpace(form.Text) ? "" : form.Text.Trim();

            if (form.Photo != null)
            {
                DeletePhoto(row.ImagePath);
                row.ImagePath = SavePhoto(form.Photo);
            }
        }
    }

    // show the saved feature photos again when the form has errors
    private static void KeepFeaturePhotos(RoomTypeFormVM model, RoomType type)
    {
        foreach (var f in type.Features)
        {
            if (f.SortOrder >= 1 && f.SortOrder <= 3 && model.Features.Count >= f.SortOrder)
            {
                model.Features[f.SortOrder - 1].ImagePath = f.ImagePath;
            }
        }
    }

    // shrink the photo and save it with a random name
    private string SavePhoto(IFormFile photo)
    {
        string folder = Path.Combine(en.WebRootPath, "uploads", "rooms");
        return "/uploads/rooms/" + ImageHelper.SavePhoto(photo, folder);
    }

    // only uploaded photos are deleted
    private void DeletePhoto(string? imagePath)
    {
        if (imagePath == null || !imagePath.StartsWith("/uploads/rooms/"))
        {
            return;
        }

        string file = Path.Combine(en.WebRootPath, "uploads", "rooms", Path.GetFileName(imagePath));
        if (System.IO.File.Exists(file))
        {
            System.IO.File.Delete(file);
        }
    }
}
