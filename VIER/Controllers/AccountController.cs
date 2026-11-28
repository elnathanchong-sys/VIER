using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Testing1.Data;
using Testing1.Models;

namespace Testing1.Controllers
{
    public class AccountController(ApplicationDbContext db, IConfiguration config) : Controller
    {
        private readonly PasswordHasher<User> _passwordHasher = new();
        private static List<string>? _cachedPasswordHashes;
        private static Dictionary<string, string>? _cachedUserHashesByEmail;
        private static readonly ConcurrentDictionary<string, bool> _passwordCheckCache = new();
        private static readonly ConcurrentDictionary<string, bool> _originalPasswordCheckCache = new();
        private static readonly object _cacheLock = new();

        private static string FormatBlacklistMessage(User user)
        {
            var reason = (user.BlacklistReason ?? string.Empty).Trim();

            if (user.IsBlacklistedForever || !user.BlacklistedUntil.HasValue)
            {
                return $"{reason} Blocked until: Lifetime";
            }

            var until = user.BlacklistedUntil.Value;
            var period = until.Hour >= 12 ? "p.m." : "a.m.";
            var formattedDateTime = $"{until.ToString("d/M/yyyy, h:mm", CultureInfo.InvariantCulture)} {period}";

            return $"{reason} Blocked until: {formattedDateTime}";
        }

        private static bool IsUserCurrentlyBlacklisted(User user, DateTime now)
        {
            if (!user.IsBlacklisted)
            {
                return false;
            }

            return user.IsBlacklistedForever || (user.BlacklistedUntil.HasValue && user.BlacklistedUntil.Value > now);
        }

        private async Task<Dictionary<string, string>> GetBlacklistedEmailMessagesAsync()
        {
            var now = DateTime.Now;
            var blacklistedUsers = await db.Users
                .AsNoTracking()
                .Where(u => u.IsBlacklisted && (u.IsBlacklistedForever || (u.BlacklistedUntil != null && u.BlacklistedUntil > now)))
                .ToListAsync();

            return blacklistedUsers
                .GroupBy(u => u.Email.Trim().ToLower())
                .ToDictionary(g => g.Key, g => FormatBlacklistMessage(g.First()));
        }

        private async Task EnsureUserCachesLoadedAsync()
        {
            if (_cachedPasswordHashes != null && _cachedUserHashesByEmail != null)
            {
                return;
            }

            var users = await db.Users
                .Select(u => new { Email = u.Email.ToLower(), u.PasswordHash })
                .ToListAsync();

            lock (_cacheLock)
            {
                _cachedPasswordHashes ??= users.Select(u => u.PasswordHash).ToList();
                _cachedUserHashesByEmail ??= users
                    .GroupBy(u => u.Email)
                    .ToDictionary(g => g.Key, g => g.First().PasswordHash);
            }
        }

        private async Task<List<string>> GetPasswordHashesAsync()
        {
            await EnsureUserCachesLoadedAsync();
            return _cachedPasswordHashes!;
        }

        public static void InvalidatePasswordCache()
        {
            lock (_cacheLock)
            {
                _cachedPasswordHashes = null;
                _cachedUserHashesByEmail = null;
                _passwordCheckCache.Clear();
                _originalPasswordCheckCache.Clear();
            }
        }

        private bool VerifyPasswordFast(string hashedPassword, string providedPassword)
        {
            try
            {
                byte[] decoded = Convert.FromBase64String(hashedPassword);
                if (decoded.Length > 13 && decoded[0] == 0x01)
                {
                    int prf = (int)BinaryPrimitives.ReadUInt32BigEndian(decoded.AsSpan(1, 4));
                    int iterCount = (int)BinaryPrimitives.ReadUInt32BigEndian(decoded.AsSpan(5, 4));
                    int saltLength = (int)BinaryPrimitives.ReadUInt32BigEndian(decoded.AsSpan(9, 4));

                    if (saltLength >= 16 && decoded.Length >= 13 + saltLength + 16)
                    {
                        var salt = decoded.AsSpan(13, saltLength);
                        var expectedSubkey = decoded.AsSpan(13 + saltLength);
                        var algorithm = prf switch
                        {
                            0 => HashAlgorithmName.SHA1,
                            1 => HashAlgorithmName.SHA256,
                            _ => HashAlgorithmName.SHA512
                        };

                        byte[] actualSubkey = Rfc2898DeriveBytes.Pbkdf2(
                            providedPassword,
                            salt,
                            iterCount,
                            algorithm,
                            expectedSubkey.Length);

                        return CryptographicOperations.FixedTimeEquals(actualSubkey, expectedSubkey);
                    }
                }
            }
            catch
            {
                // Fall back to default PasswordHasher
            }

            return _passwordHasher.VerifyHashedPassword(new User(), hashedPassword, providedPassword)
                != PasswordVerificationResult.Failed;
        }

        private async Task<bool> IsPasswordAlreadyUsedAsync(string password)
        {
            if (_passwordCheckCache.TryGetValue(password, out bool cachedResult))
            {
                return cachedResult;
            }

            var existingHashes = await GetPasswordHashesAsync();
            bool exists = false;

            Parallel.ForEach(existingHashes, (hash, state) =>
            {
                if (VerifyPasswordFast(hash, password))
                {
                    exists = true;
                    state.Stop();
                }
            });

            _passwordCheckCache[password] = exists;
            return exists;
        }

        private async Task SendVerificationCodeAsync(string toEmail, string code)
        {
            var senderEmail = config["EmailSettings:SenderEmail"]!;
            var appPassword = config["EmailSettings:AppPassword"]!;
            var host = config["EmailSettings:SmtpHost"] ?? "smtp.gmail.com";
            var port = int.Parse(config["EmailSettings:SmtpPort"] ?? "587");

            using var message = new MailMessage(senderEmail, toEmail)
            {
                Subject = "Your Testing1 Verification Code",
                Body = $"Your 6-digit verification code is: {code}",
                IsBodyHtml = false
            };

            using var client = new SmtpClient(host, port)
            {
                Credentials = new NetworkCredential(senderEmail, appPassword),
                EnableSsl = true
            };

            await client.SendMailAsync(message);
        }

        private async Task LoadExistingEmailsAsync()
        {
            ViewBag.ExistingEmails = await db.Users
                .Select(u => u.Email.ToLower())
                .ToListAsync();

            var blacklistedMap = await GetBlacklistedEmailMessagesAsync();
            ViewBag.BlacklistedEmailsJson = System.Text.Json.JsonSerializer.Serialize(blacklistedMap);
        }

        public IActionResult Welcome()
        {
            return View();
        }

        [HttpGet]
        [Route("Account/Register")]
        public async Task<IActionResult> Register()
        {
            await LoadExistingEmailsAsync();
            await GetPasswordHashesAsync();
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

            bool exists = await IsPasswordAlreadyUsedAsync(password);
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

            var normalizedEmail = request.Email.Trim().ToLower();
            var cacheKey = $"{normalizedEmail}\0{request.NewPassword}";

            if (_originalPasswordCheckCache.TryGetValue(cacheKey, out bool cachedResult))
            {
                return Json(new { isOriginal = cachedResult });
            }

            await EnsureUserCachesLoadedAsync();

            bool isOriginal = false;
            if (_cachedUserHashesByEmail!.TryGetValue(normalizedEmail, out var passwordHash))
            {
                isOriginal = VerifyPasswordFast(passwordHash, request.NewPassword);
            }

            _originalPasswordCheckCache[cacheKey] = isOriginal;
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
                var existingUser = await db.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (existingUser != null)
                {
                    if (IsUserCurrentlyBlacklisted(existingUser, DateTime.Now))
                    {
                        ModelState.AddModelError(nameof(model.Email), FormatBlacklistMessage(existingUser));
                    }
                    else
                    {
                        ModelState.AddModelError(nameof(model.Email), "This email is already registered.");
                    }
                }
            }

            if (!string.IsNullOrEmpty(model.Password))
            {
                if (await IsPasswordAlreadyUsedAsync(model.Password))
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
                Email = model.Email.Trim(),
                DateCreated = DateTime.Now,
                Role = "User"
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, model.Password);

            db.Users.Add(user);
            await db.SaveChangesAsync();
            InvalidatePasswordCache();

            string code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            await SendVerificationCodeAsync(user.Email, code);

            TempData["VerifyEmail"] = user.Email;
            TempData["ExpectedCode"] = code;

            return RedirectToAction("EmailVerify");
        }

        [HttpGet]
        [Route("Login")]
        public async Task<IActionResult> Login()
        {
            await GetPasswordHashesAsync();
            var blacklistedMap = await GetBlacklistedEmailMessagesAsync();
            ViewBag.BlacklistedEmailsJson = System.Text.Json.JsonSerializer.Serialize(blacklistedMap);
            return View();
        }

        [HttpPost]
        [Route("Login")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            var blacklistedMap = await GetBlacklistedEmailMessagesAsync();
            ViewBag.BlacklistedEmailsJson = System.Text.Json.JsonSerializer.Serialize(blacklistedMap);

            if (ModelState.IsValid)
            {
                var normalizedEmail = model.Email.Trim();
                var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (user != null && IsUserCurrentlyBlacklisted(user, DateTime.Now))
                {
                    ModelState.AddModelError(nameof(model.Email), FormatBlacklistMessage(user));
                    return View(model);
                }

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

                ModelState.AddModelError(nameof(model.Password), "Wrong email or password.");
            }

            return View(model);
        }

        [HttpGet]
        [Route("SecuriPass")]
        public IActionResult SecuriPass()
        {
            return View();
        }

        [HttpPost]
        [Route("SecuriPass")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SecuriPass(string securityPass)
        {
            if (string.IsNullOrEmpty(securityPass))
            {
                ModelState.AddModelError("SecurityPass", "Incorrect credential.");
                return View();
            }

            var superAdmins = await db.Users
                .Where(u => u.Role == "SuperAdmin")
                .ToListAsync();

            var matchedSuperAdmin = superAdmins
                .FirstOrDefault(u => VerifyPasswordFast(u.PasswordHash, securityPass));

            if (matchedSuperAdmin != null)
            {
                var claims = new List<Claim>
                {
                    new(ClaimTypes.NameIdentifier, matchedSuperAdmin.Id.ToString()),
                    new(ClaimTypes.Name, matchedSuperAdmin.Name),
                    new(ClaimTypes.Email, matchedSuperAdmin.Email),
                    new(ClaimTypes.Role, "SuperAdmin")
                };

                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(identity));

                return RedirectToAction("AdminRepo", "Admin");
            }

            ModelState.AddModelError("SecurityPass", "Incorrect credential.");
            return View();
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
                var normalizedEmail = model.Email.Trim().ToLower();
                var normalizedName = model.Username.Trim();

                var superAdmin = await db.Users.FirstOrDefaultAsync(u =>
                    u.Role == "SuperAdmin" &&
                    u.Email.ToLower() == normalizedEmail &&
                    u.Name == normalizedName);

                if (superAdmin != null &&
                    VerifyPasswordFast(superAdmin.PasswordHash, model.SecurityPass))
                {
                    TempData["PendingSuperAdminId"] = superAdmin.Id;
                    return RedirectToAction("SecuriPass");
                }

                ModelState.AddModelError(string.Empty, "Invalid administrator credentials.");
            }

            return View(model);
        }

        [HttpGet]
        [Route("ForgotPassword")]
        public async Task<IActionResult> ForgotPassword()
        {
            await EnsureUserCachesLoadedAsync();
            ViewBag.UserPasswordHashesJson = System.Text.Json.JsonSerializer.Serialize(
                _cachedUserHashesByEmail ?? new Dictionary<string, string>());
            return View();
        }

        [HttpPost]
        [Route("ForgotPassword")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            await EnsureUserCachesLoadedAsync();
            ViewBag.UserPasswordHashesJson = System.Text.Json.JsonSerializer.Serialize(
                _cachedUserHashesByEmail ?? new Dictionary<string, string>());

            if (ModelState.IsValid)
            {
                var normalizedEmail = model.Email.Trim();
                var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (user == null)
                {
                    ModelState.AddModelError(nameof(model.Email), "No account found with this email.");
                    return View(model);
                }

                if (VerifyPasswordFast(user.PasswordHash, model.NewPassword))
                {
                    ModelState.AddModelError(nameof(model.NewPassword), "New password cannot be the same as your original password.");
                    return View(model);
                }

                if (await IsPasswordAlreadyUsedAsync(model.NewPassword))
                {
                    ModelState.AddModelError(nameof(model.NewPassword), "This password is already used by another account.");
                    return View(model);
                }

                string code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                await SendVerificationCodeAsync(user.Email, code);

                TempData["ResetEmail"] = user.Email;
                TempData["ResetNewPasswordHash"] = _passwordHasher.HashPassword(user, model.NewPassword);
                TempData["ResetExpectedCode"] = code;

                return RedirectToAction("NewPassVerify");
            }

            return View(model);
        }

        [HttpGet]
        [Route("EmailVerify")]
        public IActionResult EmailVerify()
        {
            TempData.Keep("VerifyEmail");
            TempData.Keep("ExpectedCode");
            return View();
        }

        [HttpPost]
        [Route("EmailVerify")]
        [ValidateAntiForgeryToken]
        public IActionResult EmailVerify(string verificationCode)
        {
            var expectedCode = TempData["ExpectedCode"]?.ToString();
            var email = TempData["VerifyEmail"]?.ToString();

            if (!string.IsNullOrEmpty(expectedCode) && verificationCode == expectedCode)
            {
                return Json(new { success = true });
            }

            TempData["VerifyEmail"] = email;
            TempData["ExpectedCode"] = expectedCode;
            return Json(new { success = false, message = "Invalid 6-digit code. Please try again." });
        }

        [HttpPost]
        [Route("Account/ResendVerificationCode")]
        public async Task<IActionResult> ResendVerificationCode()
        {
            var email = TempData["VerifyEmail"]?.ToString();
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { success = false });
            }

            string newCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            await SendVerificationCodeAsync(email, newCode);

            TempData["VerifyEmail"] = email;
            TempData["ExpectedCode"] = newCode;

            return Json(new { success = true });
        }

        [HttpGet]
        [Route("NewPassVerify")]
        public IActionResult NewPassVerify()
        {
            TempData.Keep("ResetEmail");
            TempData.Keep("ResetNewPasswordHash");
            TempData.Keep("ResetExpectedCode");
            return View();
        }

        [HttpPost]
        [Route("NewPassVerify")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> NewPassVerify(string verificationCode)
        {
            var expectedCode = TempData["ResetExpectedCode"]?.ToString();
            var email = TempData["ResetEmail"]?.ToString();
            var newPasswordHash = TempData["ResetNewPasswordHash"]?.ToString();

            if (!string.IsNullOrEmpty(expectedCode) &&
                verificationCode == expectedCode &&
                !string.IsNullOrWhiteSpace(email) &&
                !string.IsNullOrWhiteSpace(newPasswordHash))
            {
                var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());
                if (user != null)
                {
                    user.PasswordHash = newPasswordHash;
                    await db.SaveChangesAsync();
                    InvalidatePasswordCache();
                }

                return Json(new { success = true });
            }

            TempData["ResetEmail"] = email;
            TempData["ResetNewPasswordHash"] = newPasswordHash;
            TempData["ResetExpectedCode"] = expectedCode;
            return Json(new { success = false, message = "Invalid 6-digit code. Please try again." });
        }

        [HttpPost]
        [Route("Account/ResendResetVerificationCode")]
        public async Task<IActionResult> ResendResetVerificationCode()
        {
            var email = TempData["ResetEmail"]?.ToString();
            var newPasswordHash = TempData["ResetNewPasswordHash"]?.ToString();
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(newPasswordHash))
            {
                return BadRequest(new { success = false });
            }

            string newCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            await SendVerificationCodeAsync(email, newCode);

            TempData["ResetEmail"] = email;
            TempData["ResetNewPasswordHash"] = newPasswordHash;
            TempData["ResetExpectedCode"] = newCode;

            return Json(new { success = true });
        }
    }

    public class CheckOriginalPasswordRequest
    {
        public string Email { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }
}