using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VIER.Models;

namespace VIER.Controllers;

// manager page: photos for the homepage carousel
[Authorize(Roles = "Admin,Manager")]
public class BannerController(DB db, IWebHostEnvironment en) : Controller
{
    // banner rules
    public const int MaxShown = 5;
    private const long MaxBytes = 5 * 1024 * 1024; // 5 MB
    private static readonly string[] AllowedTypes = [".jpg", ".jpeg", ".png", ".webp"];

    // GET: /Banner/Index
    public IActionResult Index()
    {
        var banners = db.Banner.OrderBy(b => b.SortOrder).ToList();
        ViewBag.ShownCount = banners.Count(b => b.IsShown);
        return View(banners);
    }

    // POST: /Banner/Upload
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Upload(IFormFile? photo, string? title, string? subtitle)
    {
        // check the photo
        if (photo == null || photo.Length == 0)
        {
            TempData["Error"] = "Please choose a photo.";
            return RedirectToAction("Index");
        }

        string ext = Path.GetExtension(photo.FileName).ToLower();
        if (!AllowedTypes.Contains(ext) || !photo.ContentType.StartsWith("image/"))
        {
            TempData["Error"] = "Only JPG, PNG or WEBP photos are allowed.";
            return RedirectToAction("Index");
        }

        if (photo.Length > MaxBytes)
        {
            TempData["Error"] = "The photo must be 5 MB or smaller.";
            return RedirectToAction("Index");
        }

        // check the text
        string? error = CheckText(title, subtitle);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction("Index");
        }

        // save the file with a random name so two photos never clash
        string fileName = Guid.NewGuid().ToString("N") + ext;
        string folder = Path.Combine(en.WebRootPath, "uploads", "banners");
        Directory.CreateDirectory(folder);

        using (var stream = new FileStream(Path.Combine(folder, fileName), FileMode.Create))
        {
            photo.CopyTo(stream);
        }

        // new banner goes to the end of the list
        int lastOrder = db.Banner.Any() ? db.Banner.Max(b => b.SortOrder) : 0;
        bool hasRoom = db.Banner.Count(b => b.IsShown) < MaxShown;

        db.Banner.Add(new Banner
        {
            ImageFile = fileName,
            Title = title!.Trim(),
            Subtitle = string.IsNullOrWhiteSpace(subtitle) ? null : subtitle.Trim(),
            IsShown = hasRoom,
            SortOrder = lastOrder + 1,
            UploadedAt = DateTime.Now
        });
        db.SaveChanges();

        if (hasRoom)
        {
            TempData["Info"] = "Banner uploaded and shown on the homepage.";
        }
        else
        {
            TempData["Warning"] = $"Banner uploaded but hidden. Only {MaxShown} banners can be shown at once.";
        }

        return RedirectToAction("Index");
    }

    // POST: /Banner/Edit
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, string? title, string? subtitle)
    {
        var banner = db.Banner.Find(id);
        if (banner == null)
        {
            TempData["Error"] = "Banner not found.";
            return RedirectToAction("Index");
        }

        string? error = CheckText(title, subtitle);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction("Index");
        }

        banner.Title = title!.Trim();
        banner.Subtitle = string.IsNullOrWhiteSpace(subtitle) ? null : subtitle.Trim();
        db.SaveChanges();

        TempData["Info"] = "Banner updated.";
        return RedirectToAction("Index");
    }

    // POST: /Banner/Toggle (show or hide)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Toggle(int id)
    {
        var banner = db.Banner.Find(id);
        if (banner == null)
        {
            TempData["Error"] = "Banner not found.";
            return RedirectToAction("Index");
        }

        // showing one more must stay within the limit
        if (!banner.IsShown && db.Banner.Count(b => b.IsShown) >= MaxShown)
        {
            TempData["Error"] = $"Only {MaxShown} banners can be shown at once. Hide one first.";
            return RedirectToAction("Index");
        }

        banner.IsShown = !banner.IsShown;
        db.SaveChanges();

        TempData["Info"] = banner.IsShown ? "Banner is now shown on the homepage." : "Banner is now hidden.";
        return RedirectToAction("Index");
    }

    // POST: /Banner/Move (up or down one place)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Move(int id, string? direction)
    {
        var banner = db.Banner.Find(id);
        if (banner == null)
        {
            TempData["Error"] = "Banner not found.";
            return RedirectToAction("Index");
        }

        // find the banner just above or just below this one
        Banner? other;
        if (direction == "up")
        {
            other = db.Banner.Where(b => b.SortOrder < banner.SortOrder).OrderByDescending(b => b.SortOrder).FirstOrDefault();
        }
        else
        {
            other = db.Banner.Where(b => b.SortOrder > banner.SortOrder).OrderBy(b => b.SortOrder).FirstOrDefault();
        }

        // already at the top / bottom
        if (other == null)
        {
            return RedirectToAction("Index");
        }

        // swap the two positions
        int temp = banner.SortOrder;
        banner.SortOrder = other.SortOrder;
        other.SortOrder = temp;
        db.SaveChanges();

        return RedirectToAction("Index");
    }

    // POST: /Banner/Delete (hidden banners only)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Delete(int id)
    {
        var banner = db.Banner.Find(id);
        if (banner == null)
        {
            TempData["Error"] = "Banner not found.";
            return RedirectToAction("Index");
        }

        if (banner.IsShown)
        {
            TempData["Error"] = "Hide the banner before deleting it.";
            return RedirectToAction("Index");
        }

        // remove the photo file too
        string path = Path.Combine(en.WebRootPath, "uploads", "banners", banner.ImageFile);
        if (System.IO.File.Exists(path))
        {
            System.IO.File.Delete(path);
        }

        db.Banner.Remove(banner);
        db.SaveChanges();

        TempData["Info"] = "Banner deleted.";
        return RedirectToAction("Index");
    }

    // title 3-60 characters, subtitle up to 120 (null = no problem)
    private static string? CheckText(string? title, string? subtitle)
    {
        title = title?.Trim();

        if (string.IsNullOrEmpty(title) || title.Length < 3 || title.Length > 60)
        {
            return "Title must be 3 to 60 characters.";
        }

        if (subtitle != null && subtitle.Trim().Length > 120)
        {
            return "Subtitle can be up to 120 characters.";
        }

        return null;
    }
}
