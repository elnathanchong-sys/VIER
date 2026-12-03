using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using VIER.Models;

namespace VIER.Controllers;

// admin: manage the service list (Figure 2.10)
[Authorize(Roles = "Admin")]
public class ServiceController(DB db, IWebHostEnvironment en) : Controller
{
    // photo rules (same as the homepage banners)
    private const long MaxBytes = 5 * 1024 * 1024; // 5 MB
    private static readonly string[] AllowedTypes = [".jpg", ".jpeg", ".png", ".webp"];

    // GET: /Service/Index
    public IActionResult Index()
    {
        var services = db.Service
            .OrderByDescending(s => s.IsActive)
            .ThenBy(s => s.Name)
            .ToList();

        // how many orders each service has (to show that deactivated ones keep their orders)
        ViewBag.OrderCounts = db.ServiceOrder
            .GroupBy(o => o.ServiceId)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionary(x => x.Key, x => x.Total);

        return View(services);
    }

    // GET: /Service/Create
    public IActionResult Create()
    {
        return View("Form", new ServiceFormVM());
    }

    // POST: /Service/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(ServiceFormVM model)
    {
        CheckForm(model);

        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var service = new Service
        {
            IsActive = true,
            CreatedAt = Clock.Now
        };
        CopyForm(model, service);

        if (model.Photo != null)
        {
            service.ImagePath = SavePhoto(model.Photo);
        }

        db.Service.Add(service);
        db.SaveChanges();

        TempData["Info"] = $"{service.Name} was added. Guests can order it now.";
        return RedirectToAction("Index");
    }

    // GET: /Service/Edit/5
    public IActionResult Edit(int id)
    {
        var s = db.Service.Find(id);
        if (s == null)
        {
            TempData["Error"] = "Service not found.";
            return RedirectToAction("Index");
        }

        var model = new ServiceFormVM
        {
            Id = s.Id,
            Name = s.Name,
            Description = s.Description,
            Price = s.Price,
            ChargeUnit = s.ChargeUnit,
            LimitType = s.LimitType,
            LimitValue = s.LimitValue,
            MaxPerOrder = s.MaxPerOrder,
            CutOffHours = s.CutOffHours,
            StandardMinutes = s.StandardMinutes,
            IsRefundable = s.IsRefundable,
            IsTracked = s.IsTracked,
            HandledBy = s.HandledBy,
            Category = s.Category,
            ImagePath = s.ImagePath,
            OpensAt = s.OpensAt,
            ClosesAt = s.ClosesAt
        };

        return View("Form", model);
    }

    // POST: /Service/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(ServiceFormVM model)
    {
        var service = db.Service.Find(model.Id);
        if (service == null)
        {
            TempData["Error"] = "Service not found.";
            return RedirectToAction("Index");
        }

        CheckForm(model);

        if (!ModelState.IsValid)
        {
            // keep showing the photo that is already saved
            model.ImagePath = service.ImagePath;
            return View("Form", model);
        }

        // old orders keep the price they paid (ServiceOrder.UnitPrice)
        CopyForm(model, service);

        // a new photo replaces the old one
        if (model.Photo != null)
        {
            DeletePhoto(service.ImagePath);
            service.ImagePath = SavePhoto(model.Photo);
        }
        db.SaveChanges();

        TempData["Info"] = $"{service.Name} was updated.";
        return RedirectToAction("Index");
    }

    // POST: /Service/Toggle (deactivate or activate)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Toggle(int id)
    {
        var service = db.Service.Find(id);
        if (service == null)
        {
            TempData["Error"] = "Service not found.";
            return RedirectToAction("Index");
        }

        // never deleted, so old orders stay linked
        service.IsActive = !service.IsActive;
        db.SaveChanges();

        // Booking & Reservation link: orders that haven't started are cancelled and refunded, guests are told
        if (service.IsActive)
        {
            int told = BookingLinks.ServiceTurnedOn(db, service);
            TempData["Info"] = $"{service.Name} is active again. Guests can order it." +
                               (told > 0 ? $" {told} guest(s) were told it is back." : "");
        }
        else
        {
            string byEmail = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var (orders, guests) = BookingLinks.ServiceTurnedOff(db, service, byEmail, Clock.Now);
            TempData["Info"] = $"{service.Name} was deactivated. Guests can't order it." +
                               (orders > 0 ? $" {orders} order(s) that hadn't started were cancelled and refunded, {guests} guest(s) were told." : "");
        }

        return RedirectToAction("Index");
    }

    // ===================== helpers =====================

    // rules that the data annotations can't check by themselves
    private void CheckForm(ServiceFormVM model)
    {
        if (model.ChargeUnit != null && !ServiceRules.ChargeUnits.Contains(model.ChargeUnit))
        {
            ModelState.AddModelError("ChargeUnit", "Please choose a valid charge unit.");
        }

        if (model.LimitType != null && !ServiceRules.LimitTypes.Contains(model.LimitType))
        {
            ModelState.AddModelError("LimitType", "Please choose a valid limit type.");
        }

        if (model.HandledBy != null && !ServiceRules.Handlers.Contains(model.HandledBy))
        {
            ModelState.AddModelError("HandledBy", "Please choose who handles it.");
        }

        if (model.Category != null && !ServiceRules.Categories.Contains(model.Category))
        {
            ModelState.AddModelError("Category", "Please choose a valid category.");
        }

        // opening hours: both or none, on the half hour, between 7:00 am and 10:00 pm
        CheckHours(model);

        // photo is optional, but must be a small JPG / PNG / WEBP
        if (model.Photo != null)
        {
            string ext = Path.GetExtension(model.Photo.FileName).ToLower();
            if (!AllowedTypes.Contains(ext) || !model.Photo.ContentType.StartsWith("image/"))
            {
                ModelState.AddModelError("Photo", "Only JPG, PNG or WEBP photos are allowed.");
            }
            else if (model.Photo.Length > MaxBytes)
            {
                ModelState.AddModelError("Photo", "The photo must be 5 MB or smaller.");
            }
        }

        // a limit needs a number, "None" does not
        if (model.LimitType != null && model.LimitType != "None" && model.LimitValue == null)
        {
            ModelState.AddModelError("LimitValue", "Please enter the limit.");
        }

        // name must be unique (not counting this service when editing)
        if (!string.IsNullOrWhiteSpace(model.Name))
        {
            string name = model.Name.Trim().ToLower();
            if (db.Service.Any(s => s.Name.ToLower() == name && s.Id != model.Id))
            {
                ModelState.AddModelError("Name", "Another service already has this name.");
            }
        }
    }

    // copy the form into the table row
    private static void CopyForm(ServiceFormVM model, Service service)
    {
        service.Name = model.Name.Trim();
        service.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        service.Price = model.Price!.Value;
        service.ChargeUnit = model.ChargeUnit;
        service.LimitType = model.LimitType;
        service.LimitValue = model.LimitType == "None" ? null : model.LimitValue;
        service.MaxPerOrder = model.MaxPerOrder!.Value;
        service.CutOffHours = model.CutOffHours!.Value;
        service.StandardMinutes = model.StandardMinutes!.Value;
        service.IsRefundable = model.IsRefundable;
        service.HandledBy = model.HandledBy;
        service.Category = model.Category;
        service.OpensAt = model.OpensAt;
        service.ClosesAt = model.ClosesAt;

        // housekeeper services always show live stages (they follow a housekeeping task)
        service.IsTracked = model.HandledBy == "Housekeeper" || model.IsTracked;
    }

    // opening hours rules (null = not set)
    private void CheckHours(ServiceFormVM model)
    {
        if (model.OpensAt == null && model.ClosesAt == null)
        {
            return;
        }

        if (model.OpensAt == null || model.ClosesAt == null)
        {
            ModelState.AddModelError("ClosesAt", "Set both times, or leave both empty for 7:00 am to 10:00 pm.");
            return;
        }

        TimeSpan first = new TimeSpan(ServiceRules.FirstHour, 0, 0);
        TimeSpan last = new TimeSpan(ServiceRules.LastHour, 0, 0);

        foreach (var t in new[] { model.OpensAt.Value, model.ClosesAt.Value })
        {
            if (t < first || t > last || (t.Minutes != 0 && t.Minutes != 30) || t.Seconds != 0)
            {
                ModelState.AddModelError("ClosesAt", "Times must be on the hour or half hour, between 7:00 am and 10:00 pm.");
                return;
            }
        }

        if (model.OpensAt.Value >= model.ClosesAt.Value)
        {
            ModelState.AddModelError("ClosesAt", "The last time must be later than the first time.");
        }
    }

    // shrink the photo and save it with a random name so two photos never clash
    private string SavePhoto(IFormFile photo)
    {
        string folder = Path.Combine(en.WebRootPath, "uploads", "services");
        string fileName = ImageHelper.SavePhoto(photo, folder);
        return "/uploads/services/" + fileName;
    }

    // only uploaded photos are deleted (the starter photos in /images are shared with the homepage)
    private void DeletePhoto(string? imagePath)
    {
        if (imagePath == null || !imagePath.StartsWith("/uploads/services/"))
        {
            return;
        }

        string file = Path.Combine(en.WebRootPath, "uploads", "services", Path.GetFileName(imagePath));
        if (System.IO.File.Exists(file))
        {
            System.IO.File.Delete(file);
        }
    }
}
