using Microsoft.AspNetCore.Mvc;

namespace VIER.Controllers;
public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
