using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Testing1.Data;
using Testing1.Models;

namespace Testing1.Controllers
{
    public class AccountController(ApplicationDbContext db) : Controller
    {
        private readonly PasswordHasher<User> _passwordHasher = new();

        private async Task LoadExistingEmailsAsync()
        {
            ViewBag.ExistingEmails = await db.Users
                .Select(u => u.Email.ToLower())
                .ToListAsync();
        }

        public IActionResult Welcome()
        {
            return View();
        }

        [HttpGet]
        [Route("Register")]
        public async Task<IActionResult> Register()
        {
            await LoadExistingEmailsAsync();
            return View();
        }

        [HttpPost]
        [Route("Account/CheckPassword")]
        public async Task<IActionResult> CheckPassword([FromBody] string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return Json(new { exists = false });
            }

            var existingHashes = await db.Users.Select(u => u.PasswordHash).ToListAsync();
            var tempUser = new User();
            bool exists = existingHashes.Any(hash =>
                _passwordHasher.VerifyHashedPassword(tempUser, hash, password) != PasswordVerificationResult.Failed);

            return Json(new { exists });
        }

        [HttpPost]
        [Route("Account/CheckOriginalPassword")]
        public async Task<IActionResult> CheckOriginalPassword([FromBody] CheckOriginalPasswordRequest request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrEmpty(request.NewPassword))
            {
                return Json(new { isOriginal = false });
            }

            var normalizedEmail = request.Email.Trim();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

            bool isOriginal = user != null &&
                _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.NewPassword) != PasswordVerificationResult.Failed;

            return Json(new { isOriginal });
        }

        [HttpPost]
        [Route("Register")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!string.IsNullOrWhiteSpace(model.Email))
            {
                var normalizedEmail = model.Email.Trim();
                if (await db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail.ToLower()))
                {
                    ModelState.AddModelError(nameof(model.Email), "This email is already registered.");
                }
            }

            if (!string.IsNullOrEmpty(model.Password))
            {
                var existingHashes = await db.Users.Select(u => u.PasswordHash).ToListAsync();
                var tempUser = new User();
                bool isPasswordUsed = existingHashes.Any(hash =>
                    _passwordHasher.VerifyHashedPassword(tempUser, hash, model.Password) != PasswordVerificationResult.Failed);

                if (isPasswordUsed)
                {
                    ModelState.AddModelError(nameof(model.Password), "This password is already used by another account.");
                }
            }

            if (!ModelState.IsValid)
            {
                await LoadExistingEmailsAsync();
                return View(model);
            }

            DateTime dob;
            try
            {
                dob = new DateTime(model.DobYear!.Value, model.DobMonth!.Value, model.DobDay!.Value);
            }
            catch (ArgumentOutOfRangeException)
            {
                ModelState.AddModelError(string.Empty, "Invalid date of birth.");
                await LoadExistingEmailsAsync();
                return View(model);
            }

            var user = new User
            {
                Name = model.Name.Trim(),
                DateOfBirth = dob,
                Gender = model.Gender,
                Country = model.Country,
                CountryCode = model.CountryCode,
                PhoneNumber = model.PhoneNumber.Trim(),
                Email = model.Email.Trim()
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);

            db.Users.Add(user);
            await db.SaveChangesAsync();

            ModelState.Clear();
            ViewBag.ShowSuccessModal = true;
            await LoadExistingEmailsAsync();
            return View(new RegisterViewModel());
        }

        [HttpGet]
        [Route("Login")]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [Route("Login")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var normalizedEmail = model.Email.Trim();
                var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (user != null &&
                    _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, model.Password) != PasswordVerificationResult.Failed)
                {
                    var claims = new List<Claim>
                    {
                        new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                        new(ClaimTypes.Name, user.Name),
                        new(ClaimTypes.Email, user.Email),
                        new(ClaimTypes.Role, "User")
                    };

                    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                    await HttpContext.SignInAsync(
                        CookieAuthenticationDefaults.AuthenticationScheme,
                        new ClaimsPrincipal(identity));

                    return RedirectToAction("Welcome");
                }

                ViewBag.ShowLoginErrorModal = true;
            }

            return View(model);
        }

        [HttpGet]
        [Route("AdminLogin")]
        public IActionResult AdminLogin()
        {
            return View();
        }

        [HttpPost]
        [Route("AdminLogin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdminLogin(AdminLoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var claims = new List<Claim>
                {
                    new(ClaimTypes.Name, model.Email),
                    new(ClaimTypes.Email, model.Email),
                    new(ClaimTypes.Role, "Admin")
                };

                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(identity));

                return RedirectToAction("Admin");
            }

            return View(model);
        }

        [HttpGet]
        [Route("Admin")]
        public IActionResult Admin()
        {
            return View();
        }

        [HttpGet]
        [Route("ForgotPassword")]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        [Route("ForgotPassword")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (ModelState.IsValid)
            {
                var normalizedEmail = model.Email.Trim();
                var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (user == null)
                {
                    ModelState.AddModelError(nameof(model.Email), "No account found with this email.");
                    return View(model);
                }

                if (_passwordHasher.VerifyHashedPassword(user, user.PasswordHash, model.NewPassword) != PasswordVerificationResult.Failed)
                {
                    ModelState.AddModelError(nameof(model.NewPassword), "New password cannot be the same as your original password.");
                    return View(model);
                }

                user.PasswordHash = _passwordHasher.HashPassword(user, model.NewPassword);
                await db.SaveChangesAsync();

                ModelState.Clear();
                ViewBag.ShowSuccessModal = true;
                return View(new ForgotPasswordViewModel());
            }

            return View(model);
        }
    }

    public class CheckOriginalPasswordRequest
    {
        public string Email { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }
}