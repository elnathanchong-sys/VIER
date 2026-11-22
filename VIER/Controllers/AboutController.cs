using Microsoft.AspNetCore.Mvc;

namespace VIER.Controllers;

public class AboutController : Controller
{
    // GET: /About
    public IActionResult Index()
    {
        return View();
    }
}
