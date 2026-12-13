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
        public static readonly ConcurrentDictionary<string, PendingStaffProfileDraft> PendingStaffProfiles = new(StringComparer.OrdinalIgnoreCase);
        public static string? LatestPendingStaffEmail { get; set; }

        private static readonly HashSet<string> ValidStaffProfessions = new(StringComparer.OrdinalIgnoreCase)
        {
            "Admin", "Manager", "Supervisor", "Housekeeper", "Technician"
        };

        private static bool IsGuestAccount(User user)
        {
            if (user is Guest)
            {
                return true;
            }

            if (string.Equals(user.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(user.Role) && ValidStaffProfessions.Contains(user.Role.Trim())))
            {
                return false;
            }

            return string.Equals(user.Role?.Trim(), "Guest", StringComparison.OrdinalIgnoreCase) ||
                   string.IsNullOrWhiteSpace(user.Role);
        }

        private async Task<List<string>> GetNonGuestEmailsAsync()
        {
            var allUsers = await db.User
                .AsNoTracking()
                .ToListAsync();

            var staffEmails = allUsers
                .Where(u => !IsGuestAccount(u))
                .Select(u => u.Email.Trim().ToLower())
                .ToHashSet();

            foreach (var pending in PendingStaffProfiles.Values)
            {
                if (!string.IsNullOrWhiteSpace(pending.Email))
                {
                    staffEmails.Add(pending.Email.Trim().ToLower());
                }
            }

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
            var allUsers = await db.User
                .AsNoTracking()
                .ToListAsync();

            ViewBag.ExistingEmails = allUsers
                .Select(u => u.Email.ToLower())
                .ToList();

            var existingGuestNames = allUsers
                .Where(u => !string.Equals(u.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase) && IsGuestAccount(u))
                .Where(u => !string.IsNullOrWhiteSpace(u.Name))
                .Select(u => u.Name.Trim().ToLower())
                .Distinct()
                .ToList();
            ViewBag.ExistingGuestNamesJson = JsonSerializer.Serialize(existingGuestNames);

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

            var encodedCode = WebUtility.HtmlEncode(code);

            string htmlBody = $"""
                <!DOCTYPE html>
                <html>
                <head>
                    <meta charset="utf-8" />
                </head>
                <body style="margin:0; padding:24px; background-color:#0c0b0a; font-family:'PT Serif', Georgia, 'Times New Roman', serif; color:#f5f0e8;">
                    <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0">
                        <tr>
                            <td align="center">
                                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0"
                                       style="max-width:520px; background-color:#141311; border:1px solid rgba(198,164,103,0.45); padding:32px 28px; text-align:center;">
                                    <tr>
                                        <td style="padding-bottom:20px;">
                                            <span style="font-family:'PT Serif', Georgia, 'Times New Roman', serif; font-size:32px; font-weight:400; letter-spacing:0.18em; text-transform:uppercase; color:#ffffff; text-decoration:none;">
                                                Vier
                                            </span>
                                        </td>
                                    </tr>
                                    <tr>
                                        <td style="font-family:'PT Serif', Georgia, 'Times New Roman', serif; font-size:15px; line-height:1.65; color:#f5f0e8; padding-bottom:26px;">
                                            Your 6-digit verification code is:
                                        </td>
                                    </tr>
                                    <tr>
                                        <td align="center">
                                            <span style="display:inline-block; padding:11px 26px; background-color:#c6a467; border:1px solid #c6a467; color:#141311; font-family:'PT Serif', Georgia, 'Times New Roman', serif; font-size:20px; font-weight:700; letter-spacing:0.24em;">
                                                {encodedCode}
                                            </span>
                                        </td>
                                    </tr>
                                </table>
                            </td>
                        </tr>
                    </table>
                </body>
                </html>
                """;

            using var message = new MailMessage(senderEmail, toEmail)
            {
                Subject = "Your VIER Verification Code",
                Body = htmlBody,
                IsBodyHtml = true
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
            if (!string.IsNullOrWhiteSpace(model.Name))
            {
                var normalizedName = model.Name.Trim();
                var allUsers = await db.User
                    .AsNoTracking()
                    .ToListAsync();

                bool isGuestNameTaken = allUsers.Any(u =>
                    !string.Equals(u.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase) &&
                    IsGuestAccount(u) &&
                    !string.IsNullOrWhiteSpace(u.Name) &&
                    string.Equals(u.Name.Trim(), normalizedName, StringComparison.OrdinalIgnoreCase));

                if (isGuestNameTaken)
                {
                    ModelState.AddModelError(
                        nameof(model.Name),
                        "An account has already contain the same name that you're entered.");
                }
            }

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

        // ===================== STAFF PROFILE VERIFICATION ENDPOINTS =====================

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
                return BadRequest(new { success = false, message = "Incomplete verification details." });
            }

            if (!string.Equals(dto.RequestType, "VerifyProfile", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { success = false, message = "Invalid activation request type." });
            }

            var matchedProfession = ValidStaffProfessions.FirstOrDefault(
                p => p.Equals(dto.Profession.Trim(), StringComparison.OrdinalIgnoreCase));
            if (matchedProfession == null)
            {
                return BadRequest(new { success = false, message = "Invalid profession." });
            }

            var trimmedEmail = dto.Email.Trim();
            var normalizedEmail = trimmedEmail.ToLower();
            var originalEmail = (dto.OriginalEmail ?? trimmedEmail).Trim();
            var normalizedOriginalEmail = originalEmail.ToLower();

            var targetUser = await db.User
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedOriginalEmail);

            if (targetUser == null || IsGuestAccount(targetUser))
            {
                return BadRequest(new { success = false, message = "Staff profile record not found." });
            }

            if (normalizedEmail != normalizedOriginalEmail)
            {
                bool emailTakenByOther = await db.User
                    .AsNoTracking()
                    .AnyAsync(u => u.Email.ToLower() == normalizedEmail);

                if (emailTakenByOther)
                {
                    return BadRequest(new { success = false, message = "This email is already registered." });
                }
            }

            foreach (var existing in PendingStaffActivations.Values
                .Where(r => !r.IsCompleted &&
                            (r.Email.Equals(trimmedEmail, StringComparison.OrdinalIgnoreCase) ||
                             (!string.IsNullOrWhiteSpace(r.OriginalEmail) &&
                              r.OriginalEmail.Equals(originalEmail, StringComparison.OrdinalIgnoreCase)))))
            {
                PendingStaffActivations.TryRemove(existing.RequestId, out _);
            }

            var verifyRequest = new PendingStaffActivation
            {
                RequestType = "VerifyProfile",
                OriginalEmail = originalEmail,
                Name = dto.Name.Trim(),
                DobDay = dto.DobDay,
                DobMonth = dto.DobMonth,
                DobYear = dto.DobYear,
                Gender = dto.Gender.Trim(),
                Country = dto.Country.Trim(),
                CountryCode = string.IsNullOrWhiteSpace(dto.CountryCode) ? "+60" : dto.CountryCode.Trim(),
                PhoneNumber = dto.PhoneNumber.Trim(),
                Email = trimmedEmail,
                Profession = matchedProfession,
                Password = dto.Password
            };

            PendingStaffActivations[verifyRequest.RequestId] = verifyRequest;
            return Json(new { success = true, requestId = verifyRequest.RequestId });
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
                return BadRequest(new { success = false, message = "Wrong code." });
            }

            if (request.IsCompleted)
            {
                return Json(new { success = true });
            }

            if (!string.Equals(request.RequestType, "VerifyProfile", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { success = false, message = "Invalid activation request type." });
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

            var lookupEmail = (request.OriginalEmail ?? request.Email).Trim().ToLower();
            var existingStaff = await db.User
                .FirstOrDefaultAsync(u => u.Email.ToLower() == lookupEmail);

            if (existingStaff == null || IsGuestAccount(existingStaff))
            {
                return NotFound(new { success = false, message = "Staff account not found." });
            }

            var updatedNormalizedEmail = request.Email.Trim().ToLower();
            if (updatedNormalizedEmail != lookupEmail)
            {
                bool emailConflict = await db.User
                    .AsNoTracking()
                    .AnyAsync(u => u.Email.ToLower() == updatedNormalizedEmail);

                if (emailConflict)
                {
                    return BadRequest(new { success = false, message = "This email is already registered." });
                }
            }

            var formattedPhone = $"{request.CountryCode} {request.PhoneNumber}";

            if (string.Equals(existingStaff.Role, request.Profession, StringComparison.OrdinalIgnoreCase))
            {
                existingStaff.Email = request.Email.Trim();
                existingStaff.Name = request.Name.Trim();
                existingStaff.DateOfBirth = dob;
                existingStaff.Gender = request.Gender;
                existingStaff.Country = request.Country;
                existingStaff.Phone = formattedPhone;
                existingStaff.HashedPassword = _passwordHasher.HashPassword(existingStaff, request.Password);
            }
            else
            {
                User replacementStaff = request.Profession switch
                {
                    "Admin" => new Admin(),
                    "Manager" => new Manager(),
                    "Supervisor" => new Supervisor(),
                    "Housekeeper" => new Housekeeper(),
                    "Technician" => new Technician(),
                    _ => throw new InvalidOperationException("Invalid staff profession.")
                };

                replacementStaff.Email = request.Email.Trim();
                replacementStaff.Name = request.Name.Trim();
                replacementStaff.DateOfBirth = dob;
                replacementStaff.Gender = request.Gender;
                replacementStaff.Country = request.Country;
                replacementStaff.Phone = formattedPhone;
                replacementStaff.DateCreated = existingStaff.DateCreated;
                replacementStaff.HashedPassword = _passwordHasher.HashPassword(replacementStaff, request.Password);

                db.User.Remove(existingStaff);
                await db.SaveChangesAsync();
                db.User.Add(replacementStaff);
            }

            await db.SaveChangesAsync();
            InvalidatePasswordCache();

            PendingStaffProfileDraft? verifiedDraft = null;
            if (PendingStaffProfiles.TryRemove(lookupEmail, out var oldDraft))
            {
                verifiedDraft = oldDraft;
            }
            if (updatedNormalizedEmail != lookupEmail &&
                PendingStaffProfiles.TryRemove(updatedNormalizedEmail, out var newDraft))
            {
                verifiedDraft ??= newDraft;
            }

            verifiedDraft ??= new PendingStaffProfileDraft();
            verifiedDraft.Name = request.Name.Trim();
            verifiedDraft.DobDay = request.DobDay;
            verifiedDraft.DobMonth = request.DobMonth;
            verifiedDraft.DobYear = request.DobYear;
            verifiedDraft.Gender = request.Gender;
            verifiedDraft.Country = request.Country;
            verifiedDraft.CountryCode = request.CountryCode;
            verifiedDraft.PhoneNumber = request.PhoneNumber;
            verifiedDraft.Email = request.Email.Trim();
            verifiedDraft.Profession = request.Profession;
            verifiedDraft.IsVerified = true;

            PendingStaffProfiles[updatedNormalizedEmail] = verifiedDraft;

            if (!string.IsNullOrWhiteSpace(LatestPendingStaffEmail) &&
                (LatestPendingStaffEmail.Equals(lookupEmail, StringComparison.OrdinalIgnoreCase) ||
                 LatestPendingStaffEmail.Equals(updatedNormalizedEmail, StringComparison.OrdinalIgnoreCase)))
            {
                LatestPendingStaffEmail = null;
            }

            request.IsCompleted = true;
            return Json(new { success = true });
        }

        // ===================== STAFF SIGN IN =====================

        [HttpGet]
        [Route("StaffLogin")]
        public async Task<IActionResult> StaffLogin()
        {
            await LoadAuthSecurityDataAsync();
            return View(new StaffLoginViewModel());
        }

        [HttpPost]
        [Route("StaffLogin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StaffLogin(StaffLoginViewModel model)
        {
            await LoadAuthSecurityDataAsync();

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

        // ===================== VERIFY STAFF PROFILE =====================

        [HttpGet]
        [Route("VerifyProfile")]
        public async Task<IActionResult> VerifyProfile(string? email = null)
        {
            await LoadAuthSecurityDataAsync();

            var lookupEmail = !string.IsNullOrWhiteSpace(email)
                ? email.Trim()
                : LatestPendingStaffEmail;

            var model = new VerifyProfileViewModel();

            if (!string.IsNullOrWhiteSpace(lookupEmail) &&
                PendingStaffProfiles.TryGetValue(lookupEmail, out var draft))
            {
                model.Name = draft.Name;
                model.DobDay = draft.DobDay;
                model.DobMonth = draft.DobMonth;
                model.DobYear = draft.DobYear;
                model.Gender = draft.Gender;
                model.Country = draft.Country;
                model.CountryCode = draft.CountryCode;
                model.PhoneNumber = draft.PhoneNumber;
                model.Email = draft.Email;
                model.Profession = draft.Profession;
                ViewBag.TargetStaffEmail = draft.Email.Trim().ToLower();
            }
            else
            {
                User? staffUser = null;

                if (!string.IsNullOrWhiteSpace(lookupEmail))
                {
                    var candidateUser = await db.User
                        .AsNoTracking()
                        .FirstOrDefaultAsync(u => u.Email.ToLower() == lookupEmail.ToLower());

                    if (candidateUser != null && !IsGuestAccount(candidateUser))
                    {
                        staffUser = candidateUser;
                    }
                }
                else
                {
                    staffUser = await db.User
                        .AsNoTracking()
                        .Where(u => u.Role != null && u.Role != "Guest" && u.Role != "SuperAdmin")
                        .OrderByDescending(u => u.DateCreated)
                        .FirstOrDefaultAsync();
                }

                if (staffUser != null)
                {
                    model.Name = staffUser.Name;

                    if (staffUser.DateOfBirth.HasValue && staffUser.DateOfBirth.Value != default)
                    {
                        model.DobDay = staffUser.DateOfBirth.Value.Day;
                        model.DobMonth = staffUser.DateOfBirth.Value.Month;
                        model.DobYear = staffUser.DateOfBirth.Value.Year;
                    }

                    model.Gender = staffUser.Gender ?? string.Empty;
                    model.Country = staffUser.Country ?? string.Empty;
                    model.Email = staffUser.Email;
                    model.Profession = staffUser.Role ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(staffUser.Phone))
                    {
                        var parts = staffUser.Phone.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length == 2)
                        {
                            model.CountryCode = parts[0];
                            model.PhoneNumber = parts[1];
                        }
                        else
                        {
                            model.PhoneNumber = staffUser.Phone.Trim();
                        }
                    }

                    ViewBag.TargetStaffEmail = staffUser.Email.Trim().ToLower();
                }
                else
                {
                    model.Email = string.Empty;
                    ViewBag.TargetStaffEmail = string.Empty;
                }
            }

            model.Password = string.Empty;
            model.ConfirmPassword = string.Empty;

            return View(model);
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
                    ModelState.AddModelError(nameof(model.Email), "Staff accounts are prohibited from using this feature.");
                    return View(model);
                }

                var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail.ToLower());

                if (user != null && !IsGuestAccount(user))
                {
                    ModelState.AddModelError(nameof(model.Email), "Staff accounts are prohibited from using this feature.");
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

                return RedirectToAction("NewStaffPassVerify");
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

        [HttpGet]
        [Route("NewStaffPassVerify")]
        public IActionResult NewStaffPassVerify()
        {
            if (TempData.Peek("ResetEmail") == null || TempData.Peek("ResetExpectedCode") == null)
            {
                return RedirectToAction("StaffForgotPassword");
            }

            TempData.Keep("ResetEmail");
            TempData.Keep("ResetNewPasswordHash");
            TempData.Keep("ResetExpectedCode");
            TempData.Keep("ResetSource");
            return View();
        }

        [HttpPost]
        [Route("NewStaffPassVerify")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> NewStaffPassVerify(string verificationCode)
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

    public class PendingStaffProfileDraft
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
        public bool IsVerified { get; set; } = false;
    }

    public class PendingStaffActivation
    {
        public string RequestId { get; set; } = Guid.NewGuid().ToString("N");
        public string RequestType { get; set; } = "VerifyProfile";
        public string? OriginalEmail { get; set; }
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
        public string RequestType { get; set; } = "VerifyProfile";
        public string? OriginalEmail { get; set; }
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
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;
    }

    public class VerifyProfileViewModel
    {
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