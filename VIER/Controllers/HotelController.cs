using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using VIER.Models;
using VIER.Services;

namespace VIER.Controllers;

[Authorize(Roles = "Admin")]
[AutoValidateAntiforgeryToken]
public abstract class HotelController : Controller
{
    protected string StaffEmail => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    protected string Actor => User.Identity?.Name ?? StaffEmail;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // Only accept a staff identity linked to an actual VIER admin account.
        var db = HttpContext.RequestServices.GetRequiredService<DB>();
        if (string.IsNullOrWhiteSpace(StaffEmail) || !await db.Admin.AnyAsync(a => a.Email == StaffEmail))
        {
            context.Result = Forbid();
            return;
        }

        await base.OnActionExecutionAsync(context, next);
    }

    protected void AddError(Exception error) => ModelState.AddModelError("", error is DbUpdateConcurrencyException ? "The record changed in another request. Reload it and try again." : error.Message);
    protected async Task<IActionResult> Act(Func<Task> operation, string success, string action, string controller, int id)
    {
        try { await operation(); TempData["Info"] = success; }
        catch (Exception error) when (error is BusinessRuleException or DbUpdateConcurrencyException) { TempData["Error"] = error is DbUpdateConcurrencyException ? "This record changed. Reload and try again." : error.Message; }
        return RedirectToAction(action, controller, new { id });
    }
}
