using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using VIER.Models;

namespace VIER.Controllers
{
    public class AccountController(DB db, IConfiguration config) : Controller
    {
        private readonly PasswordHasher<User> _passwordHasher = new();
        private static List<string>? _cachedPasswordHashes;
        private static Dictionary<string, string>? _cachedUserHashesByEmail;
        private static readonly ConcurrentDictionary<string, bool> _passwordCheckCache = new();
        private static readonly ConcurrentDictionary<string, bool> _originalPasswordCheckCache = new();
        private static readonly object _cacheLock = new();

        public static readonly ConcurrentDictionary<string, PendingStaffActivation> PendingStaffActivations = new();

        private static readonly HashSet<string> ValidStaffProfessions = new(StringComparer.OrdinalIgnoreCase)
        {
            "Admin", "Manager", "Supervisor", "Housekeeper", "Technician"
        };

        private static bool IsGuestAccount(User user) =>
            user is Guest ||
            string.Equals(user.Role, "Guest", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(user.Role);

        private async Task<List<string>> GetNonGuestEmailsAsync()
        {
            var allUsers = await db.User
                .AsNoTracking()
                .Select(u => new { u.Email, u.Role })
                .ToListAsync();

            var staffEmails = allUsers
                .Where(u => !string.Equals(u.Role, "Guest", StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrEmpty(u.Role))
                .Select(u => u.Email.Trim().ToLower())
                .ToHashSet();

            var superAdminEmail = config["SuperAdminSettings:Email"]?.Trim().ToLower();
            if (!string.IsNullOrWhiteSpace(superAdminEmail))
            {
                staffEmails.Add(superAdminEmail);
            }

            return staffEmails.ToList();
        }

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
            var blacklistedUsers = await db.User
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

            var users = await db.User
                .AsNoTracking()
                .Select(u => new { Email = u.Email.ToLower(), u.HashedPassword })
                .ToListAsync();

            lock (_cacheLock)
            {
                _cachedPasswordHashes ??= users.Select(u => u.HashedPassword).ToList();
                _cachedUserHashesByEmail ??= users
                    .GroupBy(u => u.Email)
                    .ToDictionary(g => g.Key, g => g.First().HashedPassword);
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

        private async Task LoadAuthSecurityDataAsync()
        {
            await EnsureUserCachesLoadedAsync();
            ViewBag.UserPasswordHashesJson = JsonSerializer.Serialize(
                _cachedUserHashesByEmail ?? new Dictionary<string, string>());

            ViewBag.ExistingEmails = await db.User
                .AsNoTracking()
                .Select(u => u.Email.Trim().ToLower())
                .ToListAsync();

            var blacklistedMap = await GetBlacklistedEmailMessagesAsync();
            ViewBag.BlacklistedEmailsJson = JsonSerializer.Serialize(blacklistedMap);

            var guestEmails = await db.Guest
                .AsNoTracking()
                .Select(g => g.Email.Trim().ToLower())
                .ToListAsync();
            ViewBag.GuestEmailsJson = JsonSerializer.Serialize(guestEmails);

            var staffEmails = await GetNonGuestEmailsAsync();
            ViewBag.StaffEmailsJson = JsonSerializer.Serialize(staffEmails);
        }

        private async Task LoadRegistrationDataAsync()
        {
            ViewBag.ExistingEmails = await db.User
                .AsNoTracking()
                .Select(u => u.Email.ToLower())
                .ToListAsync();

            var blacklistedMap = await GetBlacklistedEmailMessagesAsync();
            ViewBag.BlacklistedEmailsJson = JsonSerializer.Serialize(blacklistedMap);

            var staffEmails = await GetNonGuestEmailsAsync();
            ViewBag.StaffEmailsJson = JsonSerializer.Serialize(staffEmails);
        }

        private async Task SignInUserAsync(string email, string name, string role)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, email),
                new(ClaimTypes.Name, name),
                new(ClaimTypes.Email, email),
                new(ClaimTypes.Role, role)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));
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

            return _passwordHasher.VerifyHashedPassword(new Guest(), hashedPassword, providedPassword)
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
            var senderEmail = config["EmailSettings:SenderEmail"];
            var appPassword = config["EmailSettings:AppPassword"];
            var host = config["EmailSettings:SmtpHost"] ?? "smtp.gmail.com";
            var port = int.TryParse(config["EmailSettings:SmtpPort"], out var parsedPort) ? parsedPort : 587;

            if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(appPassword))
            {
                throw new InvalidOperationException(
                    "EmailSettings:SenderEmail and EmailSettings:AppPassword must be configured in appsettings.json or User Secrets.");
            }

            using var message = new MailMessage(senderEmail, toEmail)
            {
                Subject = "Your VIER Verification Code",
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

        // ===================== PASSWORD CHECK ENDPOINTS =====================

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
        [Route("Account/CheckOtherAccountPassword")]
        public async Task<IActionResult> CheckOtherAccountPassword([FromBody] CheckOtherAccountPasswordRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.Password))
            {
                return Json(new { exists = false });
            }

            await EnsureUserCachesLoadedAsync();
            var normalizedEmail = (request.Email ?? string.Empty).Trim().ToLower();

            foreach (var (ownerEmail, hash) in _cachedUserHashesByEmail!)
            {
                if (ownerEmail != normalizedEmail && VerifyPasswordFast(hash, request.Password))
                {
                    return Json(new { exists = true });
                }
            }

            return Json(new { exists = false });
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

        // ===================== GUEST REGISTRATION =====================

        [HttpGet]
        [Route("Register")]
        public async Task<IActionResult> Register()
        {
            await LoadRegistrationDataAsync();
            await GetPasswordHashesAsync();
            return View();
        }

        [HttpPost]
        [Route("Register")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!string.IsNullOrWhiteSpace(model.Email))
            {
                var normalizedEmail = model.Email.Trim();
                var superAdminEmail = config["SuperAdminSettings:Email"]?.Trim();

                if (!string.IsNullOrWhiteSpace(superAdminEmail) &&
                    string.Equals(normalizedEmail, superAdminEmail, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError(nameof(model.Email), "Staff accounts are prohibited from entering the guest portal page.");
                }
                else
                {
                    var existingUser = await db.User
                        .AsNoTracking()
                        .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                    if (existingUser != null)
                    {
                        if (IsUserCurrentlyBlacklisted(existingUser, DateTime.Now))
                        {
                            ModelState.AddModelError(nameof(model.Email), FormatBlacklistMessage(existingUser));
                        }
                        else if (!IsGuestAccount(existingUser))
                        {
                            ModelState.AddModelError(nameof(model.Email), "Staff accounts are prohibited from entering the guest portal page.");
                        }
                        else
                        {
                            ModelState.AddModelError(nameof(model.Email), "This email is already registered.");
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(model.Password) && await IsPasswordAlreadyUsedAsync(model.Password))
            {
                ModelState.AddModelError(nameof(model.Password), "This password is already used by another account.");
            }

            if (!ModelState.IsValid)
            {
                await LoadRegistrationDataAsync();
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
                await LoadRegistrationDataAsync();
                return View(model);
            }

            var guest = new Guest
            {
                Email = model.Email.Trim(),
                Name = model.Name.Trim(),
                DateOfBirth = dob,
                Gender = model.Gender,
                Country = model.Country,
                Phone = $"{model.CountryCode} {model.PhoneNumber.Trim()}",
                DateCreated = DateTime.Now
            };
            guest.HashedPassword = _passwordHasher.HashPassword(guest, model.Password);

            string code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            try
            {
                await SendVerificationCodeAsync(guest.Email, code);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, $"Unable to send verification email: {ex.Message}");
                await LoadRegistrationDataAsync();
                return View(model);
            }

            db.Guest.Add(guest);
            await db.SaveChangesAsync();
            InvalidatePasswordCache();

            TempData["VerifyEmail"] = guest.Email;
            TempData["ExpectedCode"] = code;

            return RedirectToAction("EmailVerify");
        }

        // ===================== EDIT PROFILE =====================

        [HttpGet]
        [Authorize]
        [Route("EditProfile")]
        public async Task<IActionResult> EditProfile()
        {
            var email = User.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrWhiteSpace(email))
            {
                return RedirectToAction("Login");
            }

            var user = await db.User
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());

            var model = new EditProfileViewModel();
            if (user != null)
            {
                model.Name = user.Name;

                if (user is Guest guest)
                {
                    DateTime? dob = guest.DateOfBirth;
                    if (dob.HasValue && dob.Value != default)
                    {
                        model.DobDay = dob.Value.Day;
                        model.DobMonth = dob.Value.Month;
                        model.DobYear = dob.Value.Year;
                    }

                    model.Gender = guest.Gender ?? string.Empty;
                    model.Country = guest.Country ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(guest.Phone))
                    {
                        var parts = guest.Phone.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length == 2)
                        {
                            model.CountryCode = parts[0];
                            model.PhoneNumber = parts[1];
                        }
                        else
                        {
                            model.PhoneNumber = guest.Phone.Trim();
                        }
                    }
                }
            }
            else
            {
                model.Name = User.Identity?.Name ?? string.Empty;
            }

            return View(model);
        }

        [HttpPost]
        [Authorize]
        [Route("EditProfile")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(EditProfileViewModel model)
        {
            var email = User.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrWhiteSpace(email))
            {
                return Unauthorized(new { success = false, message = "Session expired. Please sign in again." });
            }

            if (string.IsNullOrWhiteSpace(model.Name) ||
                !model.DobDay.HasValue ||
                !model.DobMonth.HasValue ||
                !model.DobYear.HasValue ||
                string.IsNullOrWhiteSpace(model.Gender) ||
                string.IsNullOrWhiteSpace(model.Country) ||
                string.IsNullOrWhiteSpace(model.PhoneNumber))
            {
                return BadRequest(new { success = false, message = "Please complete all profile fields." });
            }

            DateTime dob;
            try
            {
                dob = new DateTime(model.DobYear.Value, model.DobMonth.Value, model.DobDay.Value);
            }
            catch (ArgumentOutOfRangeException)
            {
                return BadRequest(new { success = false, message = "Invalid date of birth." });
            }

            var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());
            if (user == null)
            {
                return NotFound(new { success = false, message = "Account not found." });
            }

            var trimmedName = model.Name.Trim();
            var formattedPhone = $"{(model.CountryCode ?? "+60").Trim()} {model.PhoneNumber.Trim()}";

            user.Name = trimmedName;
            if (user is Guest guest)
            {
                guest.DateOfBirth = dob;
                guest.Gender = model.Gender.Trim();
                guest.Country = model.Country.Trim();
                guest.Phone = formattedPhone;
            }

            await db.SaveChangesAsync();

            var currentRole = User.FindFirstValue(ClaimTypes.Role) ?? user.Role;
            await SignInUserAsync(user.Email, user.Name, currentRole);

            return Json(new { success = true });
        }

        // ===================== GUEST SIGN IN =====================

        [HttpGet]
        [Route("Login")]
        public async Task<IActionResult> Login()
        {
            await LoadAuthSecurityDataAsync();
            return View();
        }

        [HttpPost]
        [Route("Login")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            await LoadAuthSecurityDataAsync();

            if (ModelState.IsValid)
            {
                var normalizedEmail = model.Email.Trim();
                var superAdminEmail = config["SuperAdminSettings:Email"]?.Trim();

                if (!string.IsNullOrWhiteSpace(superAdminEmail) &&
                    string.Equals(normalizedEmail, superAdminEmail, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError(nameof(model.Email), "Staff accounts are prohibited from entering the guest portal page.");
                    return View(model);
                }

                var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (user != null && !IsGuestAccount(user))
                {
                    ModelState.AddModelError(nameof(model.Email), "Staff accounts are prohibited from entering the guest portal page.");
                    return View(model);
                }

                if (user != null && IsUserCurrentlyBlacklisted(user, DateTime.Now))
                {
                    ModelState.AddModelError(nameof(model.Email), FormatBlacklistMessage(user));
                    return View(model);
                }

                if (user != null && VerifyPasswordFast(user.HashedPassword, model.Password))
                {
                    await SignInUserAsync(user.Email, user.Name, user.Role);
                    return RedirectToAction("Index", "Home");
                }

                ModelState.AddModelError(nameof(model.Password), "Wrong email or password.");
            }

            return View(model);
        }

        // ===================== STAFF ACTIVATION & PASSWORD RESET REQUEST ENDPOINTS =====================

        [HttpPost]
        [Route("Account/RequestStaffActivation")]
        public async Task<IActionResult> RequestStaffActivation([FromBody] StaffActivationRequestDto dto)
        {
            if (dto == null ||
                string.IsNullOrWhiteSpace(dto.Name) ||
                string.IsNullOrWhiteSpace(dto.Email) ||
                string.IsNullOrWhiteSpace(dto.Profession) ||
                string.IsNullOrEmpty(dto.Password))
            {
                return BadRequest(new { success = false, message = "Incomplete registration details." });
            }

            var matchedProfession = ValidStaffProfessions.FirstOrDefault(
                p => p.Equals(dto.Profession.Trim(), StringComparison.OrdinalIgnoreCase));
            if (matchedProfession == null)
            {
                return BadRequest(new { success = false, message = "Invalid profession." });
            }

            var normalizedEmail = dto.Email.Trim().ToLower();
            bool emailExists = await db.User.AsNoTracking().AnyAsync(u => u.Email.ToLower() == normalizedEmail);
            if (emailExists)
            {
                return BadRequest(new { success = false, message = "This email is already registered." });
            }

            foreach (var existing in PendingStaffActivations.Values
                .Where(r => !r.IsCompleted && r.Email.Equals(dto.Email.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                PendingStaffActivations.TryRemove(existing.RequestId, out _);
            }

            var request = new PendingStaffActivation
            {
                RequestType = "NewAccount",
                Name = dto.Name.Trim(),
                DobDay = dto.DobDay,
                DobMonth = dto.DobMonth,
                DobYear = dto.DobYear,
                Gender = dto.Gender.Trim(),
                Country = dto.Country.Trim(),
                CountryCode = string.IsNullOrWhiteSpace(dto.CountryCode) ? "+60" : dto.CountryCode.Trim(),
                PhoneNumber = dto.PhoneNumber.Trim(),
                Email = dto.Email.Trim(),
                Profession = matchedProfession,
                Password = dto.Password
            };

            PendingStaffActivations[request.RequestId] = request;
            return Json(new { success = true, requestId = request.RequestId });
        }

        [HttpPost]
        [Route("Account/RequestStaffPasswordReset")]
        public async Task<IActionResult> RequestStaffPasswordReset([FromBody] StaffPasswordResetRequestDto dto)
        {
            if (dto == null ||
                string.IsNullOrWhiteSpace(dto.Email) ||
                string.IsNullOrEmpty(dto.NewPassword))
            {
                return BadRequest(new { success = false, message = "Please enter your email and new password." });
            }

            if (dto.NewPassword.Length < 10 || dto.NewPassword.Length > 16)
            {
                return BadRequest(new { success = false, message = "Wrong format." });
            }

            var normalizedEmail = dto.Email.Trim();
            var user = await db.User
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

            if (user is Guest)
            {
                return BadRequest(new { success = false, message = "Guest accounts are prohibited from entering the staff portal page." });
            }

            if (user != null && IsUserCurrentlyBlacklisted(user, DateTime.Now))
            {
                return BadRequest(new { success = false, message = FormatBlacklistMessage(user) });
            }

            if (user == null)
            {
                return BadRequest(new { success = false, message = "No account found with this email." });
            }

            if (VerifyPasswordFast(user.HashedPassword, dto.NewPassword))
            {
                return BadRequest(new { success = false, message = "New password cannot be the same as your original password." });
            }

            if (await IsPasswordAlreadyUsedAsync(dto.NewPassword))
            {
                return BadRequest(new { success = false, message = "This password is already used by another account." });
            }

            foreach (var existing in PendingStaffActivations.Values
                .Where(r => !r.IsCompleted && r.Email.Equals(user.Email, StringComparison.OrdinalIgnoreCase)))
            {
                PendingStaffActivations.TryRemove(existing.RequestId, out _);
            }

            var request = new PendingStaffActivation
            {
                RequestType = "PasswordReset",
                Name = user.Name,
                Email = user.Email,
                Profession = user.Role,
                Password = dto.NewPassword
            };

            PendingStaffActivations[request.RequestId] = request;
            return Json(new { success = true, requestId = request.RequestId });
        }

        [HttpGet]
        [Route("Account/CheckStaffActivation")]
        public IActionResult CheckStaffActivation(string requestId)
        {
            if (string.IsNullOrWhiteSpace(requestId) ||
                !PendingStaffActivations.TryGetValue(requestId, out var request))
            {
                return NotFound(new { success = false });
            }

            return Json(new
            {
                success = true,
                code = request.ActivationCode,
                completed = request.IsCompleted
            });
        }

        [HttpPost]
        [Route("Account/CompleteStaffActivation")]
        public async Task<IActionResult> CompleteStaffActivation([FromBody] CompleteStaffActivationDto dto)
        {
            if (dto == null ||
                string.IsNullOrWhiteSpace(dto.RequestId) ||
                string.IsNullOrWhiteSpace(dto.Code) ||
                !PendingStaffActivations.TryGetValue(dto.RequestId, out var request))
            {
                return BadRequest(new { success = false, message = "Activation request not found." });
            }

            if (string.IsNullOrEmpty(request.ActivationCode) || request.ActivationCode != dto.Code.Trim())
            {
                return BadRequest(new { success = false, message = "Invalid activation code." });
            }

            if (request.IsCompleted)
            {
                return Json(new { success = true });
            }

            var normalizedEmail = request.Email.ToLower();
            var alreadyExists = await db.User.AsNoTracking().AnyAsync(u => u.Email.ToLower() == normalizedEmail);
            if (alreadyExists)
            {
                request.IsCompleted = true;
                return Json(new { success = true });
            }

            DateTime dob;
            try
            {
                dob = new DateTime(request.DobYear, request.DobMonth, request.DobDay);
            }
            catch (ArgumentOutOfRangeException)
            {
                return BadRequest(new { success = false, message = "Invalid date of birth." });
            }

            User staffUser = request.Profession switch
            {
                "Admin" => new Admin(),
                "Manager" => new Manager(),
                "Supervisor" => new Supervisor(),
                "Housekeeper" => new Housekeeper(),
                "Technician" => new Technician(),
                _ => throw new InvalidOperationException("Invalid staff profession.")
            };

            staffUser.Email = request.Email;
            staffUser.Name = request.Name;
            staffUser.DateOfBirth = dob;
            staffUser.Gender = request.Gender;
            staffUser.Country = request.Country;
            staffUser.Phone = $"{request.CountryCode} {request.PhoneNumber}";
            staffUser.DateCreated = DateTime.Now;
            staffUser.HashedPassword = _passwordHasher.HashPassword(staffUser, request.Password);

            db.User.Add(staffUser);
            await db.SaveChangesAsync();
            InvalidatePasswordCache();

            request.IsCompleted = true;
            return Json(new { success = true });
        }

        [HttpPost]
        [Route("Account/CompleteStaffPasswordReset")]
        public async Task<IActionResult> CompleteStaffPasswordReset([FromBody] CompleteStaffActivationDto dto)
        {
            if (dto == null ||
                string.IsNullOrWhiteSpace(dto.RequestId) ||
                string.IsNullOrWhiteSpace(dto.Code) ||
                !PendingStaffActivations.TryGetValue(dto.RequestId, out var request) ||
                request.RequestType != "PasswordReset")
            {
                return BadRequest(new { success = false, message = "Password reset request not found." });
            }

            if (string.IsNullOrEmpty(request.ActivationCode) || request.ActivationCode != dto.Code.Trim())
            {
                return BadRequest(new { success = false, message = "Invalid activation code." });
            }

            if (request.IsCompleted)
            {
                return Json(new { success = true });
            }

            var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower());
            if (user == null)
            {
                return NotFound(new { success = false, message = "Account not found." });
            }

            user.HashedPassword = _passwordHasher.HashPassword(user, request.Password);
            await db.SaveChangesAsync();
            InvalidatePasswordCache();

            request.IsCompleted = true;
            return Json(new { success = true });
        }

        // ===================== STAFF SIGN UP & SIGN IN =====================

        [HttpGet]
        [Route("StaffLogin")]
        public async Task<IActionResult> StaffLogin(string? mode = null)
        {
            await LoadAuthSecurityDataAsync();
            var model = new StaffLoginViewModel
            {
                IsExistingStaff = string.Equals(mode, "signin", StringComparison.OrdinalIgnoreCase)
            };
            return View(model);
        }

        [HttpPost]
        [Route("StaffLogin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StaffLogin(StaffLoginViewModel model)
        {
            await LoadAuthSecurityDataAsync();

            // Mode 1: "Already a staff?" -> Sign in with Email & Password only
            if (model.IsExistingStaff)
            {
                if (string.IsNullOrWhiteSpace(model.Email) || string.IsNullOrEmpty(model.Password))
                {
                    ModelState.AddModelError(nameof(model.Password), "Please enter your email and password.");
                    return View(model);
                }

                var normalizedEmail = model.Email.Trim();

                // 1. Check SuperAdminSettings from secrets.json / configuration
                var superAdminEmail = config["SuperAdminSettings:Email"]?.Trim();
                var superAdminName = config["SuperAdminSettings:Name"]?.Trim() ?? "Super Admin";
                var superAdminPass = config["SuperAdminSettings:SecurityPass"];

                if (!string.IsNullOrWhiteSpace(superAdminEmail) &&
                    !string.IsNullOrEmpty(superAdminPass) &&
                    string.Equals(normalizedEmail, superAdminEmail, StringComparison.OrdinalIgnoreCase) &&
                    model.Password == superAdminPass)
                {
                    await SignInUserAsync(superAdminEmail, superAdminName, "Admin");
                    return RedirectToAction("Index", "Staff");
                }

                // 2. Check database accounts
                var existingAccount = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (existingAccount is Guest)
                {
                    ModelState.AddModelError(nameof(model.Email), "Guest accounts are prohibited from entering the staff portal page.");
                    return View(model);
                }

                if (existingAccount != null && IsUserCurrentlyBlacklisted(existingAccount, DateTime.Now))
                {
                    ModelState.AddModelError(nameof(model.Email), FormatBlacklistMessage(existingAccount));
                    return View(model);
                }

                if (existingAccount != null && VerifyPasswordFast(existingAccount.HashedPassword, model.Password))
                {
                    await SignInUserAsync(existingAccount.Email, existingAccount.Name, existingAccount.Role);
                    return RedirectToAction("Index", "Staff");
                }

                ModelState.AddModelError(nameof(model.Password), "Wrong staff email or password.");
                return View(model);
            }

            // Mode 2: New staff account creation (fallback if submitted directly)
            var matchedProfession = ValidStaffProfessions.FirstOrDefault(
                p => p.Equals(model.Profession?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrWhiteSpace(model.Name) ||
                !model.DobDay.HasValue ||
                !model.DobMonth.HasValue ||
                !model.DobYear.HasValue ||
                string.IsNullOrWhiteSpace(model.Gender) ||
                string.IsNullOrWhiteSpace(model.Country) ||
                string.IsNullOrWhiteSpace(model.PhoneNumber) ||
                string.IsNullOrWhiteSpace(model.Email) ||
                matchedProfession == null ||
                string.IsNullOrEmpty(model.Password) ||
                model.Password != model.ConfirmPassword ||
                !model.AgreeToTerms)
            {
                ModelState.AddModelError(string.Empty, "Please complete all required staff registration fields.");
                return View(model);
            }

            var staffEmail = model.Email.Trim();
            var existingUser = await db.User
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email.ToLower() == staffEmail.ToLower());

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
                return View(model);
            }

            if (await IsPasswordAlreadyUsedAsync(model.Password))
            {
                ModelState.AddModelError(nameof(model.Password), "This password is already used by another account.");
                return View(model);
            }

            DateTime dob;
            try
            {
                dob = new DateTime(model.DobYear.Value, model.DobMonth.Value, model.DobDay.Value);
            }
            catch (ArgumentOutOfRangeException)
            {
                ModelState.AddModelError(string.Empty, "Invalid date of birth.");
                return View(model);
            }

            User staffUser = matchedProfession switch
            {
                "Admin" => new Admin(),
                "Manager" => new Manager(),
                "Supervisor" => new Supervisor(),
                "Housekeeper" => new Housekeeper(),
                "Technician" => new Technician(),
                _ => throw new InvalidOperationException("Invalid staff profession.")
            };

            staffUser.Email = staffEmail;
            staffUser.Name = model.Name.Trim();
            staffUser.DateOfBirth = dob;
            staffUser.Gender = model.Gender.Trim();
            staffUser.Country = model.Country.Trim();
            staffUser.Phone = $"{(model.CountryCode ?? "+60").Trim()} {model.PhoneNumber.Trim()}";
            staffUser.DateCreated = DateTime.Now;
            staffUser.HashedPassword = _passwordHasher.HashPassword(staffUser, model.Password);

            db.User.Add(staffUser);
            await db.SaveChangesAsync();
            InvalidatePasswordCache();

            await SignInUserAsync(staffUser.Email, staffUser.Name, staffUser.Role);
            return RedirectToAction("Index", "Staff");
        }

        // ===================== SIGN OUT & ACCESS DENIED =====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        [Route("AccessDenied")]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // ===================== PASSWORD RESET =====================

        private async Task<Dictionary<string, string>> GetFreshUserPasswordHashesByEmailAsync()
        {
            var users = await db.User
                .AsNoTracking()
                .Select(u => new { Email = u.Email.Trim().ToLower(), u.HashedPassword })
                .ToListAsync();

            return users
                .GroupBy(u => u.Email)
                .ToDictionary(g => g.Key, g => g.First().HashedPassword);
        }

        private async Task LoadStaffResetSecurityDataAsync()
        {
            var userHashesByEmail = await GetFreshUserPasswordHashesByEmailAsync();
            ViewBag.UserPasswordHashesJson = JsonSerializer.Serialize(userHashesByEmail);

            var blacklistedMap = await GetBlacklistedEmailMessagesAsync();
            ViewBag.BlacklistedEmailsJson = JsonSerializer.Serialize(blacklistedMap);

            var guestEmails = await db.Guest
                .AsNoTracking()
                .Select(g => g.Email.Trim().ToLower())
                .ToListAsync();
            ViewBag.GuestEmailsJson = JsonSerializer.Serialize(guestEmails);
        }

        [HttpGet]
        [Route("ForgotPassword")]
        public async Task<IActionResult> ForgotPassword()
        {
            var userHashesByEmail = await GetFreshUserPasswordHashesByEmailAsync();
            ViewBag.UserPasswordHashesJson = JsonSerializer.Serialize(userHashesByEmail);

            var blacklistedMap = await GetBlacklistedEmailMessagesAsync();
            ViewBag.BlacklistedEmailsJson = JsonSerializer.Serialize(blacklistedMap);

            var staffEmails = await GetNonGuestEmailsAsync();
            ViewBag.StaffEmailsJson = JsonSerializer.Serialize(staffEmails);
            return View();
        }

        [HttpPost]
        [Route("ForgotPassword")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            var userHashesByEmail = await GetFreshUserPasswordHashesByEmailAsync();
            ViewBag.UserPasswordHashesJson = JsonSerializer.Serialize(userHashesByEmail);

            var blacklistedMap = await GetBlacklistedEmailMessagesAsync();
            ViewBag.BlacklistedEmailsJson = JsonSerializer.Serialize(blacklistedMap);

            var staffEmails = await GetNonGuestEmailsAsync();
            ViewBag.StaffEmailsJson = JsonSerializer.Serialize(staffEmails);

            if (ModelState.IsValid)
            {
                var normalizedEmail = model.Email.Trim();
                var superAdminEmail = config["SuperAdminSettings:Email"]?.Trim();

                if (!string.IsNullOrWhiteSpace(superAdminEmail) &&
                    string.Equals(normalizedEmail, superAdminEmail, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError(nameof(model.Email), "Staff accounts are prohibited from entering the guest portal page.");
                    return View(model);
                }

                var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (user != null && !IsGuestAccount(user))
                {
                    ModelState.AddModelError(nameof(model.Email), "Staff accounts are prohibited from entering the guest portal page.");
                    return View(model);
                }

                if (user == null)
                {
                    ModelState.AddModelError(nameof(model.Email), "No account found with this email.");
                    return View(model);
                }

                if (IsUserCurrentlyBlacklisted(user, DateTime.Now))
                {
                    ModelState.AddModelError(nameof(model.Email), FormatBlacklistMessage(user));
                    return View(model);
                }

                if (VerifyPasswordFast(user.HashedPassword, model.NewPassword))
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
                TempData["ResetSource"] = "ForgotPassword";

                return RedirectToAction("NewPassVerify");
            }

            return View(model);
        }

        [HttpGet]
        [Route("StaffForgotPassword")]
        public async Task<IActionResult> StaffForgotPassword()
        {
            await LoadStaffResetSecurityDataAsync();
            return View();
        }

        [HttpPost]
        [Route("StaffForgotPassword")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StaffForgotPassword(ForgotPasswordViewModel model)
        {
            await LoadStaffResetSecurityDataAsync();

            if (!string.IsNullOrEmpty(model.NewPassword) &&
                (model.NewPassword.Length < 10 || model.NewPassword.Length > 16))
            {
                ModelState.AddModelError(nameof(model.NewPassword), "Wrong format.");
            }

            if (ModelState.IsValid)
            {
                var normalizedEmail = model.Email.Trim();
                var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (user is Guest)
                {
                    ModelState.AddModelError(nameof(model.Email), "Guest accounts are prohibited from entering the staff portal page.");
                    return View(model);
                }

                if (user != null && IsUserCurrentlyBlacklisted(user, DateTime.Now))
                {
                    ModelState.AddModelError(nameof(model.Email), FormatBlacklistMessage(user));
                    return View(model);
                }

                if (user == null)
                {
                    ModelState.AddModelError(nameof(model.Email), "No account found with this email.");
                    return View(model);
                }

                if (VerifyPasswordFast(user.HashedPassword, model.NewPassword))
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
                TempData["ResetSource"] = "StaffForgotPassword";

                return RedirectToAction("NewPassVerify");
            }

            return View(model);
        }

        // ===================== EMAIL & PASSWORD VERIFICATION =====================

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

            if (string.IsNullOrEmpty(expectedCode) || string.IsNullOrWhiteSpace(email))
            {
                return Json(new
                {
                    success = false,
                    message = "Verification session expired. Please request a new code or register again."
                });
            }

            if (verificationCode?.Trim() == expectedCode)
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
            var resetSource = TempData.Peek("ResetSource")?.ToString();
            if (TempData.Peek("ResetEmail") == null || TempData.Peek("ResetExpectedCode") == null)
            {
                return RedirectToAction(resetSource == "StaffForgotPassword" ? "StaffForgotPassword" : "ForgotPassword");
            }

            TempData.Keep("ResetEmail");
            TempData.Keep("ResetNewPasswordHash");
            TempData.Keep("ResetExpectedCode");
            TempData.Keep("ResetSource");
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
            var resetSource = TempData["ResetSource"]?.ToString();

            if (string.IsNullOrEmpty(expectedCode) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(newPasswordHash))
            {
                return Json(new
                {
                    success = false,
                    message = "Verification session expired. Please request a new password reset."
                });
            }

            if (verificationCode?.Trim() == expectedCode)
            {
                var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());
                if (user != null)
                {
                    user.HashedPassword = newPasswordHash;
                    await db.SaveChangesAsync();
                    InvalidatePasswordCache();
                }

                return Json(new { success = true });
            }

            TempData["ResetEmail"] = email;
            TempData["ResetNewPasswordHash"] = newPasswordHash;
            TempData["ResetExpectedCode"] = expectedCode;
            if (!string.IsNullOrEmpty(resetSource))
            {
                TempData["ResetSource"] = resetSource;
            }
            return Json(new { success = false, message = "Invalid 6-digit code. Please try again." });
        }

        [HttpPost]
        [Route("Account/ResendResetVerificationCode")]
        public async Task<IActionResult> ResendResetVerificationCode()
        {
            var email = TempData["ResetEmail"]?.ToString();
            var newPasswordHash = TempData["ResetNewPasswordHash"]?.ToString();
            var resetSource = TempData["ResetSource"]?.ToString();
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(newPasswordHash))
            {
                return BadRequest(new { success = false });
            }

            string newCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            await SendVerificationCodeAsync(email, newCode);

            TempData["ResetEmail"] = email;
            TempData["ResetNewPasswordHash"] = newPasswordHash;
            TempData["ResetExpectedCode"] = newCode;
            if (!string.IsNullOrEmpty(resetSource))
            {
                TempData["ResetSource"] = resetSource;
            }

            return Json(new { success = true });
        }
    }

    public class PendingStaffActivation
    {
        public string RequestId { get; set; } = Guid.NewGuid().ToString("N");
        public string RequestType { get; set; } = "NewAccount";
        public string Name { get; set; } = string.Empty;
        public int DobDay { get; set; }
        public int DobMonth { get; set; }
        public int DobYear { get; set; }
        public string Gender { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string CountryCode { get; set; } = "+60";
        public string PhoneNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Profession { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? ActivationCode { get; set; }
        public bool IsCompleted { get; set; }
        public DateTime RequestedAt { get; set; } = DateTime.Now;
    }

    public class StaffActivationRequestDto
    {
        public string Name { get; set; } = string.Empty;
        public int DobDay { get; set; }
        public int DobMonth { get; set; }
        public int DobYear { get; set; }
        public string Gender { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string CountryCode { get; set; } = "+60";
        public string PhoneNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Profession { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class StaffPasswordResetRequestDto
    {
        public string Email { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class CompleteStaffActivationDto
    {
        public string RequestId { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }

    public class CheckOriginalPasswordRequest
    {
        public string Email { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class CheckOtherAccountPasswordRequest
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
}

namespace VIER.Models
{
    public class StaffLoginViewModel
    {
        public bool IsExistingStaff { get; set; }

        [Display(Name = "Name")]
        public string? Name { get; set; }

        public int? DobDay { get; set; }
        public int? DobMonth { get; set; }
        public int? DobYear { get; set; }

        [Display(Name = "Gender")]
        public string? Gender { get; set; }

        [Display(Name = "Country")]
        public string? Country { get; set; }

        public string CountryCode { get; set; } = "+60";

        [Display(Name = "Phone Number")]
        public string? PhoneNumber { get; set; }

        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Display(Name = "Profession")]
        public string? Profession { get; set; }

        [Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Confirm Password")]
        public string? ConfirmPassword { get; set; }

        public bool AgreeToTerms { get; set; }
    }
}