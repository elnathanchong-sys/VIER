using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VierHotel.Web.Services;

namespace VierHotel.Web.Controllers;

public abstract class HotelController : Controller
{
    protected string Actor => "Front desk (demo)";
    protected void AddError(Exception error) => ModelState.AddModelError("", error is DbUpdateConcurrencyException ? "The record changed in another request. Reload it and try again." : error.Message);
    protected async Task<IActionResult> Act(Func<Task> operation, string success, string action, string controller, int id)
    {
        try { await operation(); TempData["Success"] = success; }
        catch (Exception error) when (error is BusinessRuleException or DbUpdateConcurrencyException) { TempData["Error"] = error is DbUpdateConcurrencyException ? "This record changed. Reload and try again." : error.Message; }
        return RedirectToAction(action, controller, new { id });
    }
}
