using Microsoft.AspNetCore.Mvc;
using VIER.Models;

namespace VIER.Controllers;

// TEMPORARY: test login, replaced by the User & Account module's login later
public class TestLoginController(DB db, Helper hp) : Controller
{
    // GET: /TestLogin/Login
    [HttpGet]
    public IActionResult Login()
    {
        return View();
    }

    // POST: /TestLogin/Login
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(TestLoginVM model, string? returnURL)
    {
        if (ModelState.IsValid)
        {
            // Get user record based on email (PK)
            var u = db.User.Find(model.Email.Trim());

            // verify password
            if (u == null || !hp.VerifyPassword(u.HashedPassword, model.Password))
            {
                ModelState.AddModelError("", "Login failed. Please check your email and password.");
                return View(model);
            }

            TempData["Info"] = "Login successful!";

            // Sign In
            await hp.SignIn(u.Email, u.Name, u.Role, model.RememberMe);

            // go back to the page the user wanted to open
            if (!string.IsNullOrEmpty(returnURL) && Url.IsLocalUrl(returnURL))
            {
                return Redirect(returnURL);
            }

            // guest goes to home page, staff goes to the staff section
            if (u.Role == "Guest")
            {
                return RedirectToAction("Index", "Home");
            }

            return RedirectToAction("Index", "Staff");
        }

        return View(model);
    }

    // POST: /TestLogin/Logout
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        TempData["Info"] = "Logout successful!";

        // Sign out
        await hp.SignOut();

        return RedirectToAction("Index", "Home");
    }

    // GET: /TestLogin/AccessDenied
    public IActionResult AccessDenied()
    {
        return View();
    }
}
