using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VIER.Controllers;

// manager side of payment & billing
[Authorize(Roles = "Admin,Manager")]
public class PaymentAdminController : Controller
{
    // GET: /PaymentAdmin/Index (search payments)
    public IActionResult Index()
    {
        return View();
    }

    // GET: /PaymentAdmin/Report (best-selling rooms / sales report)
    public IActionResult Report()
    {
        return View();
    }
}
