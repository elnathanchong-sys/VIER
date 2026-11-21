using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VIER.Controllers;

[Authorize(Roles = "Admin,Manager")]
public class DashboardController : Controller
{
    //Dashboard/Index
    public IActionResult Index()
    {
        return View();
    }
}
