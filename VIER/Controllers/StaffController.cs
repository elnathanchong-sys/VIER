using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VIER.Controllers;

// only staff can open this section
[Authorize(Roles = "Admin,Manager,Supervisor,Housekeeper,Technician")]
public class StaffController : Controller
{
    // GET: /Staff/Index
    // sends each staff member to their own first page
    public IActionResult Index()
    {
        if (User.IsInRole("Housekeeper"))
        {
            return RedirectToAction("MyTasks", "Housekeeping");
        }

        if (User.IsInRole("Technician"))
        {
            return RedirectToAction("MyJobs", "Maintenance");
        }

        // the supervisor starts on the Cleaning Board
        if (User.IsInRole("Supervisor"))
        {
            return RedirectToAction("Index", "Housekeeping");
        }

        // Admin and Manager
        return RedirectToAction("Index", "Dashboard");
    }
}
