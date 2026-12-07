using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VIER.Controllers;

// Restrict the staff portal hub to authenticated personnel roles
[Authorize(Roles = "Admin,Manager,Housekeeper,Technician")]
public class StaffController : Controller
{
    // GET: /Staff and /Staff/Index
    [HttpGet]
    [Route("Staff")]
    public IActionResult Index()
    {
        return View();
    }
}