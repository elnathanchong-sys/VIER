using Microsoft.AspNetCore.Mvc;
using VIER.Models;

namespace VIER.Controllers;
public class HomeController(DB db) : Controller
{
    // GET: /Home/Index
    public IActionResult Index()
    {
        // carousel: only the shown banners, max 5, in the manager's order
        var banners = db.Banner
            .Where(b => b.IsShown)
            .OrderBy(b => b.SortOrder)
            .Take(BannerController.MaxShown)
            .ToList();

        return View(banners);
    }
}
