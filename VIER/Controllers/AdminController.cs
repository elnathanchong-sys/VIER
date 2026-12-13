using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Text.Json;
using VIER.Models;

namespace VIER.Controllers
{
    public class AdminController(DB db, IConfiguration config) : Controller
    {
        private static readonly object ArchiveFileLock = new();
        private static readonly object StaffArchiveFileLock = new();

        private static readonly HashSet<string> ValidRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            "Guest", "Admin", "Manager", "Supervisor", "Housekeeper", "Technician"
        };

        private static readonly HashSet<string> ValidStaffProfessions = new(StringComparer.OrdinalIgnoreCase)
        {
            "Admin", "Manager", "Supervisor", "Housekeeper", "Technician"
        };

        private static readonly HashSet<string> ValidStaffIdPrefixes = new(StringComparer.OrdinalIgnoreCase)
        {
            "ADM", "MGR", "SUP", "HSK", "TCH"
        };

        private static string GetStaffIdPrefix(string role) => role.Trim() switch
        {
            var r when r.Equals("Admin", StringComparison.OrdinalIgnoreCase) => "ADM",
            var r when r.Equals("Manager", StringComparison.OrdinalIgnoreCase) => "MGR",
            var r when r.Equals("Supervisor", StringComparison.OrdinalIgnoreCase) => "SUP",
            var r when r.Equals("Housekeeper", StringComparison.OrdinalIgnoreCase) => "HSK",
            var r when r.Equals("Technician", StringComparison.OrdinalIgnoreCase) => "TCH",
            _ => "STF"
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

        private static string GetArchivedGuestsFilePath()
        {
            var appDataDir = Path.Combine(Directory.GetCurrentDirectory(), "App_Data");
            Directory.CreateDirectory(appDataDir);
            return Path.Combine(appDataDir, "archived_guests.json");
        }

        private static List<ArchivedGuestRecord> LoadArchivedGuests()
        {
            lock (ArchiveFileLock)
            {
                var filePath = GetArchivedGuestsFilePath();
                if (!System.IO.File.Exists(filePath))
                {
                    return [];
                }

                try
                {
                    var json = System.IO.File.ReadAllText(filePath);
                    var records = JsonSerializer.Deserialize<List<ArchivedGuestRecord>>(json) ?? [];
                    return records
                        .Where(r => !string.IsNullOrWhiteSpace(r.GuestId) &&
                                    r.GuestId.Trim().StartsWith("GST", StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }
                catch
                {
                    return [];
                }
            }
        }

        private static void SaveArchivedGuest(ArchivedGuestRecord record)
        {
            if (string.IsNullOrWhiteSpace(record.GuestId) ||
                !record.GuestId.Trim().StartsWith("GST", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            lock (ArchiveFileLock)
            {
                var records = LoadArchivedGuests();
                records.Add(record);
                var json = JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true });
                System.IO.File.WriteAllText(GetArchivedGuestsFilePath(), json);
            }
        }

        private static ArchivedGuestRecord? RemoveArchivedGuestByEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            var normalizedEmail = email.Trim().ToLowerInvariant();

            lock (ArchiveFileLock)
            {
                var records = LoadArchivedGuests();
                var index = records.FindIndex(r =>
                    !string.IsNullOrWhiteSpace(r.Email) &&
                    r.Email.Trim().Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase));

                if (index < 0)
                {
                    return null;
                }

                var removed = records[index];
                records.RemoveAt(index);

                var json = JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true });
                System.IO.File.WriteAllText(GetArchivedGuestsFilePath(), json);

                return removed;
            }
        }

        private static string GetArchivedStaffFilePath()
        {
            var appDataDir = Path.Combine(Directory.GetCurrentDirectory(), "App_Data");
            Directory.CreateDirectory(appDataDir);
            return Path.Combine(appDataDir, "archived_staff.json");
        }

        private static List<ArchivedStaffRecord> LoadArchivedStaff()
        {
            lock (StaffArchiveFileLock)
            {
                var filePath = GetArchivedStaffFilePath();
                if (!System.IO.File.Exists(filePath))
                {
                    return [];
                }

                try
                {
                    var json = System.IO.File.ReadAllText(filePath);
                    var records = JsonSerializer.Deserialize<List<ArchivedStaffRecord>>(json) ?? [];
                    return records
                        .Where(r => !string.IsNullOrWhiteSpace(r.StaffId) &&
                                    r.StaffId.Trim().Length >= 4 &&
                                    ValidStaffIdPrefixes.Contains(r.StaffId.Trim()[..3]))
                        .ToList();
                }
                catch
                {
                    return [];
                }
            }
        }

        private static void SaveArchivedStaff(ArchivedStaffRecord record)
        {
            if (string.IsNullOrWhiteSpace(record.StaffId) ||
                record.StaffId.Trim().Length < 4 ||
                !ValidStaffIdPrefixes.Contains(record.StaffId.Trim()[..3]))
            {
                return;
            }

            lock (StaffArchiveFileLock)
            {
                var records = LoadArchivedStaff();
                records.Add(record);
                var json = JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true });
                System.IO.File.WriteAllText(GetArchivedStaffFilePath(), json);
            }
        }

        private static ArchivedStaffRecord? RemoveArchivedStaffByEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            var normalizedEmail = email.Trim().ToLowerInvariant();

            lock (StaffArchiveFileLock)
            {
                var records = LoadArchivedStaff();
                var index = records.FindIndex(r =>
                    !string.IsNullOrWhiteSpace(r.Email) &&
                    r.Email.Trim().Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase));

                if (index < 0)
                {
                    return null;
                }

                var removed = records[index];
                records.RemoveAt(index);

                var json = JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true });
                System.IO.File.WriteAllText(GetArchivedStaffFilePath(), json);

                return removed;
            }
        }

        private static DateTime ParseArchivedDateTime12Hour(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return DateTime.Now;
            }

            var normalized = value.Trim()
                .Replace("a.m.", "AM", StringComparison.OrdinalIgnoreCase)
                .Replace("p.m.", "PM", StringComparison.OrdinalIgnoreCase);

            if (DateTime.TryParseExact(
                normalized,
                ["d/M/yyyy h:mm tt", "dd/MM/yyyy h:mm tt", "d/M/yyyy hh:mm tt", "dd/MM/yyyy hh:mm tt"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
            {
                return parsed;
            }

            return DateTime.Now;
        }

        private static string FormatDateTime12Hour(DateTime dt)
        {
            var period = dt.Hour >= 12 ? "p.m." : "a.m.";
            return $"{dt.ToString("d/M/yyyy h:mm", CultureInfo.InvariantCulture)} {period}";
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

        private async Task SendStaffProfileVerificationNoticeAsync(string toEmail)
        {
            var senderEmail = config["EmailSettings:SenderEmail"];
            var appPassword = config["EmailSettings:AppPassword"];
            var host = config["EmailSettings:SmtpHost"] ?? "smtp.gmail.com";
            var port = int.TryParse(config["EmailSettings:SmtpPort"], out var parsedPort) ? parsedPort : 587;

            if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(appPassword))
            {
                throw new InvalidOperationException(
                    "EmailSettings:SenderEmail and EmailSettings:AppPassword must be configured in secrets.json.");
            }

            var verifyUrl = $"https://localhost:7038/VerifyProfile?email={Uri.EscapeDataString(toEmail.Trim())}";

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
                                            A link has been sent to you by us for you to verify whether the profiles created are accurate or not. Click on the link to verify your profile and create a new password, to be followed by sending activation request to the management in order for the account to be fully verified.
                                        </td>
                                    </tr>
                                    <tr>
                                        <td align="center">
                                            <a href="{verifyUrl}"
                                               target="_blank"
                                               rel="noopener noreferrer"
                                               style="display:inline-block; padding:11px 26px; background-color:#c6a467; border:1px solid #c6a467; color:#141311; font-family:'PT Serif', Georgia, 'Times New Roman', serif; font-size:13px; font-weight:700; text-transform:uppercase; letter-spacing:0.1em; text-decoration:none; cursor:pointer;">
                                                Verify Profile
                                            </a>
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
                Subject = "Verify Your VIER Staff Profile",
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

        [HttpGet]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("AccountRepo")]
        public async Task<IActionResult> AccountRepo(string? role = null)
        {
            var selectedRole = !string.IsNullOrWhiteSpace(role)
                ? ValidRoles.FirstOrDefault(r => r.Equals(role, StringComparison.OrdinalIgnoreCase))
                : null;

            var allUsers = await db.User
                .AsNoTracking()
                .ToListAsync();

            var now = DateTime.Now;
            var existingEmails = allUsers
                .Select(u => u.Email.Trim().ToLower())
                .ToHashSet();

            var superAdminEmail = config["SuperAdminSettings:Email"]?.Trim().ToLower();
            if (!string.IsNullOrWhiteSpace(superAdminEmail))
            {
                existingEmails.Add(superAdminEmail);
            }

            var guestEmails = allUsers
                .Where(IsGuestAccount)
                .Select(u => u.Email.Trim().ToLower())
                .Distinct()
                .ToList();

            var blacklistedMap = allUsers
                .Where(u => u.IsBlacklisted && (u.IsBlacklistedForever || (u.BlacklistedUntil != null && u.BlacklistedUntil > now)))
                .GroupBy(u => u.Email.Trim().ToLower())
                .ToDictionary(g => g.Key, g => FormatBlacklistMessage(g.First()));

            ViewBag.ExistingEmailsJson = JsonSerializer.Serialize(existingEmails);
            ViewBag.GuestEmailsJson = JsonSerializer.Serialize(guestEmails);
            ViewBag.BlacklistedEmailsJson = JsonSerializer.Serialize(blacklistedMap);
            ViewBag.ArchivedGuests = string.Equals(selectedRole, "Guest", StringComparison.OrdinalIgnoreCase)
                ? LoadArchivedGuests()
                : new List<ArchivedGuestRecord>();
            ViewBag.ArchivedStaff = selectedRole != null && !string.Equals(selectedRole, "Guest", StringComparison.OrdinalIgnoreCase)
                ? LoadArchivedStaff()
                : new List<ArchivedStaffRecord>();

            if (selectedRole == null)
            {
                ViewBag.SelectedRole = null;
                return View(Enumerable.Empty<User>());
            }

            var users = allUsers
                .Where(u => !string.Equals(u.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
                .Where(u => selectedRole == "Guest"
                    ? IsGuestAccount(u)
                    : string.Equals(u.Role, selectedRole, StringComparison.OrdinalIgnoreCase))
                .OrderBy(u => u.DateCreated)
                .ThenBy(u => u.Email)
                .ToList();

            ViewBag.SelectedRole = selectedRole;
            return View(users);
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/CreateStaff")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStaff(
            string name,
            int dobDay,
            int dobMonth,
            int dobYear,
            string gender,
            string country,
            string countryCode,
            string phoneNumber,
            string email,
            string profession)
        {
            if (string.IsNullOrWhiteSpace(name) ||
                string.IsNullOrWhiteSpace(gender) ||
                string.IsNullOrWhiteSpace(country) ||
                string.IsNullOrWhiteSpace(phoneNumber) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(profession))
            {
                return BadRequest(new { success = false, message = "Please complete all required staff registration fields." });
            }

            var matchedProfession = ValidStaffProfessions.FirstOrDefault(
                p => p.Equals(profession.Trim(), StringComparison.OrdinalIgnoreCase));
            if (matchedProfession == null)
            {
                return BadRequest(new { success = false, message = "Invalid profession selected." });
            }

            var trimmedPhone = phoneNumber.Trim();
            if (trimmedPhone.Length < 7 || trimmedPhone.Length > 15 || !trimmedPhone.All(char.IsDigit))
            {
                return BadRequest(new { success = false, message = "Invalid phone number format." });
            }

            var trimmedEmail = email.Trim();
            var normalizedEmail = trimmedEmail.ToLower();
            var superAdminEmail = config["SuperAdminSettings:Email"]?.Trim();

            if (!string.IsNullOrWhiteSpace(superAdminEmail) &&
                string.Equals(trimmedEmail, superAdminEmail, StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { success = false, message = "This email is already registered." });
            }

            var existingUser = await db.User
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (existingUser != null)
            {
                if (IsGuestAccount(existingUser))
                {
                    return BadRequest(new { success = false, message = "Guest accounts are prohibited from entering the staff portal page." });
                }

                if (existingUser.IsBlacklisted &&
                    (existingUser.IsBlacklistedForever || (existingUser.BlacklistedUntil.HasValue && existingUser.BlacklistedUntil.Value > DateTime.Now)))
                {
                    return BadRequest(new { success = false, message = FormatBlacklistMessage(existingUser) });
                }

                return BadRequest(new { success = false, message = "This email is already registered." });
            }

            DateTime dob;
            try
            {
                dob = new DateTime(dobYear, dobMonth, dobDay);
            }
            catch (ArgumentOutOfRangeException)
            {
                return BadRequest(new { success = false, message = "Invalid date of birth." });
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

            var resolvedCountryCode = string.IsNullOrWhiteSpace(countryCode) ? "+60" : countryCode.Trim();
            var hasher = new PasswordHasher<User>();
            staffUser.Email = trimmedEmail;
            staffUser.Name = name.Trim();
            staffUser.DateOfBirth = dob;
            staffUser.Gender = gender.Trim();
            staffUser.Country = country.Trim();
            staffUser.Phone = $"{resolvedCountryCode} {trimmedPhone}";
            staffUser.DateCreated = DateTime.Now;
            staffUser.HashedPassword = hasher.HashPassword(staffUser, $"{Guid.NewGuid():N}Aa1!");

            try
            {
                await SendStaffProfileVerificationNoticeAsync(staffUser.Email);
            }
            catch
            {
                return BadRequest(new { success = false, message = "Failure sending link." });
            }

            db.User.Add(staffUser);
            await db.SaveChangesAsync();
            AccountController.InvalidatePasswordCache();

            AccountController.PendingStaffProfiles[normalizedEmail] = new PendingStaffProfileDraft
            {
                Name = name.Trim(),
                DobDay = dobDay,
                DobMonth = dobMonth,
                DobYear = dobYear,
                Gender = gender.Trim(),
                Country = country.Trim(),
                CountryCode = resolvedCountryCode,
                PhoneNumber = trimmedPhone,
                Email = trimmedEmail,
                Profession = matchedProfession,
                IsVerified = false
            };
            AccountController.LatestPendingStaffEmail = normalizedEmail;

            return Json(new { success = true, profession = matchedProfession });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/ModifyStaff")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ModifyStaff(
            string email,
            string name,
            int dobDay,
            int dobMonth,
            int dobYear,
            string gender,
            string country,
            string countryCode,
            string phoneNumber,
            string profession)
        {
            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(name) ||
                string.IsNullOrWhiteSpace(gender) ||
                string.IsNullOrWhiteSpace(country) ||
                string.IsNullOrWhiteSpace(phoneNumber) ||
                string.IsNullOrWhiteSpace(profession))
            {
                return BadRequest(new { success = false, message = "Please complete all required staff profile fields." });
            }

            var matchedProfession = ValidStaffProfessions.FirstOrDefault(
                p => p.Equals(profession.Trim(), StringComparison.OrdinalIgnoreCase));
            if (matchedProfession == null)
            {
                return BadRequest(new { success = false, message = "Invalid profession selected." });
            }

            var trimmedPhone = phoneNumber.Trim();
            if (trimmedPhone.Length < 7 || trimmedPhone.Length > 15 || !trimmedPhone.All(char.IsDigit))
            {
                return BadRequest(new { success = false, message = "Invalid phone number format." });
            }

            DateTime dob;
            try
            {
                dob = new DateTime(dobYear, dobMonth, dobDay);
            }
            catch (ArgumentOutOfRangeException)
            {
                return BadRequest(new { success = false, message = "Invalid date of birth." });
            }

            var normalizedEmail = email.Trim().ToLowerInvariant();
            var existingStaff = await db.User
                .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (existingStaff == null ||
                IsGuestAccount(existingStaff) ||
                string.Equals(existingStaff.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new { success = false, message = "Staff account not found." });
            }

            var resolvedCountryCode = string.IsNullOrWhiteSpace(countryCode) ? "+60" : countryCode.Trim();
            var formattedPhone = $"{resolvedCountryCode} {trimmedPhone}";
            var trimmedName = name.Trim();
            var trimmedGender = gender.Trim();
            var trimmedCountry = country.Trim();
            var preservedEmail = existingStaff.Email;

            if (string.Equals(existingStaff.Role, matchedProfession, StringComparison.OrdinalIgnoreCase))
            {
                existingStaff.Name = trimmedName;
                existingStaff.DateOfBirth = dob;
                existingStaff.Gender = trimmedGender;
                existingStaff.Country = trimmedCountry;
                existingStaff.Phone = formattedPhone;
            }
            else
            {
                User replacementStaff = matchedProfession switch
                {
                    "Admin" => new Admin(),
                    "Manager" => new Manager(),
                    "Supervisor" => new Supervisor(),
                    "Housekeeper" => new Housekeeper(),
                    "Technician" => new Technician(),
                    _ => throw new InvalidOperationException("Invalid staff profession.")
                };

                replacementStaff.Email = preservedEmail;
                replacementStaff.Name = trimmedName;
                replacementStaff.DateOfBirth = dob;
                replacementStaff.Gender = trimmedGender;
                replacementStaff.Country = trimmedCountry;
                replacementStaff.Phone = formattedPhone;
                replacementStaff.DateCreated = existingStaff.DateCreated;
                replacementStaff.HashedPassword = existingStaff.HashedPassword;
                replacementStaff.IsBlacklisted = existingStaff.IsBlacklisted;
                replacementStaff.IsBlacklistedForever = existingStaff.IsBlacklistedForever;
                replacementStaff.BlacklistedUntil = existingStaff.BlacklistedUntil;
                replacementStaff.BlacklistReason = existingStaff.BlacklistReason;

                db.User.Remove(existingStaff);
                await db.SaveChangesAsync();
                db.User.Add(replacementStaff);
            }

            await db.SaveChangesAsync();
            AccountController.InvalidatePasswordCache();

            if (AccountController.PendingStaffProfiles.TryGetValue(normalizedEmail, out var draft))
            {
                draft.Name = trimmedName;
                draft.DobDay = dobDay;
                draft.DobMonth = dobMonth;
                draft.DobYear = dobYear;
                draft.Gender = trimmedGender;
                draft.Country = trimmedCountry;
                draft.CountryCode = resolvedCountryCode;
                draft.PhoneNumber = trimmedPhone;
                draft.Profession = matchedProfession;
            }

            return Json(new
            {
                success = true,
                staff = new
                {
                    email = preservedEmail,
                    name = trimmedName,
                    dateOfBirth = dob.ToString("dd/MM/yyyy"),
                    dobDay,
                    dobMonth,
                    dobYear,
                    gender = trimmedGender,
                    country = trimmedCountry,
                    countryCode = resolvedCountryCode,
                    phoneNumber = trimmedPhone,
                    phone = formattedPhone,
                    profession = matchedProfession
                }
            });
        }

        [HttpGet]
        [Authorize(Roles = "Admin,SuperAdmin,Manager,Supervisor")]
        [Route("LostItems")]
        public async Task<IActionResult> LostItems()
        {
            var items = await db.LostItem
                .AsNoTracking()
                .OrderBy(i => i.DateFound)
                .ThenBy(i => i.Id)
                .ToListAsync();

            return View(items);
        }

        [HttpGet]
        [AllowAnonymous]
        [Route("Admin/GetLostItemsFeed")]
        public async Task<IActionResult> GetLostItemsFeed()
        {
            var rawItems = await db.LostItem
                .AsNoTracking()
                .OrderByDescending(i => i.Id)
                .ToListAsync();

            var items = rawItems.Select(i => new
            {
                id = i.Id,
                itemName = i.ItemName,
                location = i.Location,
                description = i.Description,
                dateFound = i.DateFound.ToString("d/M/yyyy"),
                pictureUrl = !string.IsNullOrWhiteSpace(i.ImageFile)
                    ? $"/uploads/lostitems/{i.ImageFile}"
                    : ""
            }).ToList();

            return Json(new { items });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin,Manager,Supervisor")]
        [Route("Admin/AddLostItem")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddLostItem(
            string itemName,
            string location,
            string description,
            int day,
            int month,
            int year,
            IFormFile? picture)
        {
            if (string.IsNullOrWhiteSpace(itemName) ||
                string.IsNullOrWhiteSpace(location) ||
                string.IsNullOrWhiteSpace(description))
            {
                return BadRequest(new { success = false, message = "Name, location, and description are required." });
            }

            if (month < 1 || month > 12 || year < 2000 || day < 1 || day > DateTime.DaysInMonth(year, month))
            {
                return BadRequest(new { success = false, message = "Invalid date found selected." });
            }

            var dateFound = new DateTime(year, month, day);
            if (dateFound.Date > DateTime.Today)
            {
                return BadRequest(new { success = false, message = "Date found cannot be in the future." });
            }

            string? savedFileName = null;
            if (picture != null && picture.Length > 0)
            {
                var ext = Path.GetExtension(picture.FileName).ToLowerInvariant();
                string[] allowedExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp"];
                if (!allowedExtensions.Contains(ext))
                {
                    return BadRequest(new { success = false, message = "Please upload a valid image file." });
                }

                var uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "lostitems");
                Directory.CreateDirectory(uploadDir);

                savedFileName = $"{Guid.NewGuid():N}{ext}";
                var filePath = Path.Combine(uploadDir, savedFileName);

                await using var stream = new FileStream(filePath, FileMode.Create);
                await picture.CopyToAsync(stream);
            }

            var newItem = new LostItem
            {
                ItemName = itemName.Trim(),
                Location = location.Trim(),
                Description = description.Trim(),
                ImageFile = savedFileName,
                DateFound = dateFound
            };

            db.LostItem.Add(newItem);
            await db.SaveChangesAsync();

            return Json(new
            {
                success = true,
                item = new
                {
                    id = newItem.Id,
                    itemName = newItem.ItemName,
                    location = newItem.Location,
                    description = newItem.Description,
                    dateFound = newItem.DateFound.ToString("d/M/yyyy"),
                    pictureUrl = !string.IsNullOrWhiteSpace(newItem.ImageFile)
                        ? $"/uploads/lostitems/{newItem.ImageFile}"
                        : ""
                }
            });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin,Manager,Supervisor")]
        [Route("Admin/EditLostItem")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditLostItem(
            int id,
            string itemName,
            string location,
            string description,
            int day,
            int month,
            int year,
            IFormFile? picture,
            bool removePicture = false)
        {
            var item = await db.LostItem.FindAsync(id);
            if (item == null)
            {
                return NotFound(new { success = false, message = "Lost item record not found." });
            }

            if (string.IsNullOrWhiteSpace(itemName) ||
                string.IsNullOrWhiteSpace(location) ||
                string.IsNullOrWhiteSpace(description))
            {
                return BadRequest(new { success = false, message = "Name, location, and description are required." });
            }

            if (month < 1 || month > 12 || year < 2000 || day < 1 || day > DateTime.DaysInMonth(year, month))
            {
                return BadRequest(new { success = false, message = "Invalid date found selected." });
            }

            var dateFound = new DateTime(year, month, day);
            if (dateFound.Date > DateTime.Today)
            {
                return BadRequest(new { success = false, message = "Date found cannot be in the future." });
            }

            var uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "lostitems");

            if (picture != null && picture.Length > 0)
            {
                var ext = Path.GetExtension(picture.FileName).ToLowerInvariant();
                string[] allowedExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp"];
                if (!allowedExtensions.Contains(ext))
                {
                    return BadRequest(new { success = false, message = "Please upload a valid image file." });
                }

                Directory.CreateDirectory(uploadDir);

                if (!string.IsNullOrWhiteSpace(item.ImageFile))
                {
                    var oldPath = Path.Combine(uploadDir, item.ImageFile);
                    if (System.IO.File.Exists(oldPath))
                    {
                        System.IO.File.Delete(oldPath);
                    }
                }

                var savedFileName = $"{Guid.NewGuid():N}{ext}";
                var newPath = Path.Combine(uploadDir, savedFileName);

                await using var stream = new FileStream(newPath, FileMode.Create);
                await picture.CopyToAsync(stream);

                item.ImageFile = savedFileName;
            }
            else if (removePicture && !string.IsNullOrWhiteSpace(item.ImageFile))
            {
                var oldPath = Path.Combine(uploadDir, item.ImageFile);
                if (System.IO.File.Exists(oldPath))
                {
                    System.IO.File.Delete(oldPath);
                }
                item.ImageFile = null;
            }

            item.ItemName = itemName.Trim();
            item.Location = location.Trim();
            item.Description = description.Trim();
            item.DateFound = dateFound;

            await db.SaveChangesAsync();

            return Json(new
            {
                success = true,
                item = new
                {
                    id = item.Id,
                    itemName = item.ItemName,
                    location = item.Location,
                    description = item.Description,
                    dateFound = item.DateFound.ToString("d/M/yyyy"),
                    pictureUrl = !string.IsNullOrWhiteSpace(item.ImageFile)
                        ? $"/uploads/lostitems/{item.ImageFile}"
                        : ""
                }
            });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin,Manager,Supervisor")]
        [Route("Admin/DeleteLostItem")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteLostItem(int id)
        {
            var item = await db.LostItem.FindAsync(id);
            if (item == null)
            {
                return NotFound(new { success = false, message = "Lost item record not found." });
            }

            if (!string.IsNullOrWhiteSpace(item.ImageFile))
            {
                var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "lostitems", item.ImageFile);
                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                }
            }

            db.LostItem.Remove(item);
            await db.SaveChangesAsync();

            return Json(new { success = true });
        }

        [HttpGet]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/GetActivationRequests")]
        public IActionResult GetActivationRequests()
        {
            var requests = AccountController.PendingStaffActivations.Values
                .Where(r => !r.IsCompleted && string.IsNullOrEmpty(r.ActivationCode))
                .OrderBy(r => r.RequestedAt)
                .Select(r => new
                {
                    requestId = r.RequestId,
                    requestType = r.RequestType,
                    name = r.Name,
                    email = r.Email,
                    profession = r.Profession
                })
                .ToList();

            var pendingVerificationEmails = AccountController.PendingStaffProfiles.Values
                .Where(p => !p.IsVerified)
                .Select(p => p.Email.Trim().ToLowerInvariant())
                .ToList();

            var verificationStatuses = AccountController.PendingStaffProfiles.Values
                .Select(p => new
                {
                    name = p.Name,
                    email = p.Email,
                    profession = p.Profession,
                    isVerified = p.IsVerified
                })
                .ToList();

            return Json(new { requests, pendingVerificationEmails, verificationStatuses });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/FinishStaffVerification")]
        public IActionResult FinishStaffVerification([FromBody] FinishStaffVerificationDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Email))
            {
                return BadRequest(new { success = false, message = "Email is required." });
            }

            var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
            AccountController.PendingStaffProfiles.TryRemove(normalizedEmail, out _);

            return Json(new { success = true });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/SendActivationCode")]
        public IActionResult SendActivationCode([FromBody] SendActivationCodeDto dto)
        {
            if (dto == null ||
                string.IsNullOrWhiteSpace(dto.RequestId) ||
                string.IsNullOrWhiteSpace(dto.Code) ||
                dto.Code.Trim().Length != 6 ||
                !dto.Code.Trim().All(char.IsDigit))
            {
                return BadRequest(new { success = false, message = "A valid 6-digit code is required." });
            }

            if (!AccountController.PendingStaffActivations.TryGetValue(dto.RequestId, out var request))
            {
                return NotFound(new { success = false, message = "Activation request not found." });
            }

            request.ActivationCode = dto.Code.Trim();
            return Json(new { success = true });
        }

        [HttpGet]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/CheckActivationCompletion")]
        public IActionResult CheckActivationCompletion(string requestId)
        {
            if (string.IsNullOrWhiteSpace(requestId) ||
                !AccountController.PendingStaffActivations.TryGetValue(requestId, out var request))
            {
                return Json(new { completed = false });
            }

            return Json(new { completed = request.IsCompleted });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/BlacklistAccount")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BlacklistAccount(
            string email,
            string description,
            string period,
            int? month,
            int? day,
            int? year,
            int? hour,
            int? minute,
            string? amPm)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { success = false, message = "Account email is required." });
            }

            var normalizedEmail = email.Trim().ToLower();
            var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (user == null || string.Equals(user.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new { success = false, message = "Account not found." });
            }

            if (string.IsNullOrWhiteSpace(description) || string.IsNullOrWhiteSpace(period))
            {
                return BadRequest(new { success = false, message = "Description and blacklist period are required." });
            }

            string trimmedReason = description.Trim();
            string dateDisplayText;

            if (period.Equals("Forever", StringComparison.OrdinalIgnoreCase))
            {
                user.IsBlacklisted = true;
                user.IsBlacklistedForever = true;
                user.BlacklistedUntil = null;
                user.BlacklistReason = trimmedReason;
                dateDisplayText = "Forever";
            }
            else if (period.Equals("Fixed", StringComparison.OrdinalIgnoreCase))
            {
                if (!month.HasValue || !day.HasValue || !year.HasValue ||
                    !hour.HasValue || !minute.HasValue || string.IsNullOrWhiteSpace(amPm))
                {
                    return BadRequest(new { success = false, message = "Complete date and time are required." });
                }

                if (month.Value < 1 || month.Value > 12 ||
                    day.Value < 1 || day.Value > DateTime.DaysInMonth(year.Value, month.Value))
                {
                    return BadRequest(new { success = false, message = "Invalid calendar date selected." });
                }

                int hour24 = hour.Value % 12;
                if (amPm.Equals("p.m.", StringComparison.OrdinalIgnoreCase))
                {
                    hour24 += 12;
                }

                var untilDateTime = new DateTime(year.Value, month.Value, day.Value, hour24, minute.Value, 0);
                if (untilDateTime <= DateTime.Now)
                {
                    return BadRequest(new { success = false, message = "Blacklist end date and time must be in the future." });
                }

                user.IsBlacklisted = true;
                user.IsBlacklistedForever = false;
                user.BlacklistedUntil = untilDateTime;
                user.BlacklistReason = trimmedReason;

                var formattedPeriod = untilDateTime.Hour >= 12 ? "p.m." : "a.m.";
                dateDisplayText = $"{untilDateTime:d/M/yyyy h:mm} {formattedPeriod}";
            }
            else
            {
                return BadRequest(new { success = false, message = "Invalid blacklist period." });
            }

            await db.SaveChangesAsync();

            return Json(new
            {
                success = true,
                dateText = dateDisplayText,
                reason = trimmedReason
            });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/UnblockAccount")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnblockAccount(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { success = false, message = "Account email is required." });
            }

            var normalizedEmail = email.Trim().ToLower();
            var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (user == null || string.Equals(user.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new { success = false, message = "Account not found." });
            }

            user.IsBlacklisted = false;
            user.IsBlacklistedForever = false;
            user.BlacklistedUntil = null;
            user.BlacklistReason = null;

            await db.SaveChangesAsync();

            return Json(new { success = true });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/DeleteAccount")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAccount(string email, string? displayId = null, string? sectionRole = null)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { success = false, message = "Account email is required." });
            }

            var normalizedEmail = email.Trim().ToLower();
            var user = await db.User.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (user == null || string.Equals(user.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new { success = false, message = "Account not found." });
            }

            bool isCurrentlyBlacklisted = user.IsBlacklisted &&
                (user.IsBlacklistedForever || (user.BlacklistedUntil.HasValue && user.BlacklistedUntil.Value > DateTime.Now));

            bool isRegisteredGuest = IsGuestAccount(user);
            bool isFromGuestSection = string.Equals(sectionRole?.Trim(), "Guest", StringComparison.OrdinalIgnoreCase);
            ArchivedGuestRecord? archivedGuestRecord = null;
            ArchivedStaffRecord? archivedStaffRecord = null;

            if (isRegisteredGuest && isFromGuestSection)
            {
                var trimmedDisplayId = displayId?.Trim();
                string resolvedGuestId;

                if (!string.IsNullOrWhiteSpace(trimmedDisplayId) &&
                    trimmedDisplayId.StartsWith("GST", StringComparison.OrdinalIgnoreCase))
                {
                    resolvedGuestId = trimmedDisplayId;
                }
                else
                {
                    var allGuests = await db.User
                        .AsNoTracking()
                        .Where(u => u.Role == null || u.Role == "" || u.Role == "Guest")
                        .OrderBy(u => u.DateCreated)
                        .ThenBy(u => u.Email)
                        .Select(u => u.Email)
                        .ToListAsync();

                    int index = allGuests.FindIndex(e => e.Equals(user.Email, StringComparison.OrdinalIgnoreCase));
                    resolvedGuestId = $"GST{(index >= 0 ? index + 1 : 1)}";
                }

                archivedGuestRecord = new ArchivedGuestRecord
                {
                    GuestId = resolvedGuestId,
                    Name = user.Name,
                    DateOfBirth = user.DateOfBirth?.ToString("dd/MM/yyyy") ?? "-",
                    Gender = string.IsNullOrWhiteSpace(user.Gender) ? "-" : user.Gender,
                    Country = string.IsNullOrWhiteSpace(user.Country) ? "-" : user.Country,
                    Phone = user.Phone,
                    Email = user.Email,
                    HashedPassword = user.HashedPassword,
                    DateCreated = FormatDateTime12Hour(user.DateCreated),
                    DateArchived = FormatDateTime12Hour(DateTime.Now),
                    IsBlacklisted = isCurrentlyBlacklisted,
                    IsBlacklistedForever = isCurrentlyBlacklisted && user.IsBlacklistedForever,
                    BlacklistedUntil = isCurrentlyBlacklisted ? user.BlacklistedUntil : null,
                    BlacklistReason = isCurrentlyBlacklisted ? user.BlacklistReason : null
                };
            }
            else if (!isRegisteredGuest &&
                     !string.IsNullOrWhiteSpace(user.Role) &&
                     ValidStaffProfessions.Contains(user.Role.Trim()))
            {
                var matchedProfession = ValidStaffProfessions.First(
                    p => p.Equals(user.Role.Trim(), StringComparison.OrdinalIgnoreCase));
                var prefix = GetStaffIdPrefix(matchedProfession);
                var trimmedDisplayId = displayId?.Trim();
                string resolvedStaffId;

                if (!string.IsNullOrWhiteSpace(trimmedDisplayId) &&
                    trimmedDisplayId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    resolvedStaffId = trimmedDisplayId.ToUpperInvariant();
                }
                else
                {
                    var sameRoleEmails = await db.User
                        .AsNoTracking()
                        .Where(u => u.Role != null && u.Role.ToLower() == matchedProfession.ToLower())
                        .OrderBy(u => u.DateCreated)
                        .ThenBy(u => u.Email)
                        .Select(u => u.Email)
                        .ToListAsync();

                    int index = sameRoleEmails.FindIndex(e => e.Equals(user.Email, StringComparison.OrdinalIgnoreCase));
                    resolvedStaffId = $"{prefix}{(index >= 0 ? index + 1 : 1)}";
                }

                archivedStaffRecord = new ArchivedStaffRecord
                {
                    StaffId = resolvedStaffId,
                    Profession = matchedProfession,
                    Name = user.Name,
                    DateOfBirth = user.DateOfBirth?.ToString("dd/MM/yyyy") ?? "-",
                    Gender = string.IsNullOrWhiteSpace(user.Gender) ? "-" : user.Gender,
                    Country = string.IsNullOrWhiteSpace(user.Country) ? "-" : user.Country,
                    Phone = user.Phone,
                    Email = user.Email,
                    HashedPassword = user.HashedPassword,
                    DateCreated = FormatDateTime12Hour(user.DateCreated),
                    DateArchived = FormatDateTime12Hour(DateTime.Now),
                    IsBlacklisted = isCurrentlyBlacklisted,
                    IsBlacklistedForever = isCurrentlyBlacklisted && user.IsBlacklistedForever,
                    BlacklistedUntil = isCurrentlyBlacklisted ? user.BlacklistedUntil : null,
                    BlacklistReason = isCurrentlyBlacklisted ? user.BlacklistReason : null
                };
            }

            try
            {
                db.User.Remove(user);
                await db.SaveChangesAsync();
                AccountController.InvalidatePasswordCache();

                if (archivedGuestRecord != null)
                {
                    SaveArchivedGuest(archivedGuestRecord);
                }

                if (archivedStaffRecord != null)
                {
                    SaveArchivedStaff(archivedStaffRecord);
                }

                AccountController.PendingStaffProfiles.TryRemove(normalizedEmail, out _);
                if (!string.IsNullOrWhiteSpace(AccountController.LatestPendingStaffEmail) &&
                    AccountController.LatestPendingStaffEmail.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase))
                {
                    AccountController.LatestPendingStaffEmail = null;
                }
            }
            catch (DbUpdateException)
            {
                return BadRequest(new { success = false, message = "Cannot delete this account because it is linked to existing hotel records." });
            }

            return Json(new
            {
                success = true,
                archivedGuest = archivedGuestRecord,
                archivedStaff = archivedStaffRecord
            });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/RestoreArchivedGuest")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreArchivedGuest(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { success = false, message = "Account email is required." });
            }

            var normalizedEmail = email.Trim().ToLowerInvariant();
            var existingUser = await db.User
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (existingUser != null)
            {
                return BadRequest(new { success = false, message = "An account with this email already exists in the database." });
            }

            var archivedRecord = RemoveArchivedGuestByEmail(normalizedEmail);
            if (archivedRecord == null)
            {
                return NotFound(new { success = false, message = "Archived guest account not found." });
            }

            if (archivedRecord.IsBlacklisted && archivedRecord.IsBlacklistedForever)
            {
                SaveArchivedGuest(archivedRecord);
                return BadRequest(new { success = false, message = "Permanently blacklisted accounts cannot be restored." });
            }

            DateTime? parsedDob = null;
            if (!string.IsNullOrWhiteSpace(archivedRecord.DateOfBirth) &&
                archivedRecord.DateOfBirth != "-" &&
                DateTime.TryParseExact(
                    archivedRecord.DateOfBirth.Trim(),
                    "dd/MM/yyyy",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var dobValue))
            {
                parsedDob = dobValue;
            }

            var restoredGuest = new Guest
            {
                Email = archivedRecord.Email.Trim(),
                Name = archivedRecord.Name.Trim(),
                DateOfBirth = parsedDob,
                Gender = string.IsNullOrWhiteSpace(archivedRecord.Gender) || archivedRecord.Gender == "-" ? null : archivedRecord.Gender.Trim(),
                Country = string.IsNullOrWhiteSpace(archivedRecord.Country) || archivedRecord.Country == "-" ? null : archivedRecord.Country.Trim(),
                Phone = archivedRecord.Phone.Trim(),
                DateCreated = ParseArchivedDateTime12Hour(archivedRecord.DateCreated)
            };

            if (!string.IsNullOrWhiteSpace(archivedRecord.HashedPassword))
            {
                restoredGuest.HashedPassword = archivedRecord.HashedPassword;
            }
            else
            {
                var hasher = new PasswordHasher<User>();
                restoredGuest.HashedPassword = hasher.HashPassword(restoredGuest, $"{Guid.NewGuid():N}Aa1!");
            }

            if (archivedRecord.IsBlacklisted &&
                (archivedRecord.IsBlacklistedForever ||
                 (archivedRecord.BlacklistedUntil.HasValue && archivedRecord.BlacklistedUntil.Value > DateTime.Now)))
            {
                restoredGuest.IsBlacklisted = true;
                restoredGuest.IsBlacklistedForever = archivedRecord.IsBlacklistedForever;
                restoredGuest.BlacklistedUntil = archivedRecord.BlacklistedUntil;
                restoredGuest.BlacklistReason = archivedRecord.BlacklistReason;
            }

            try
            {
                db.User.Add(restoredGuest);
                await db.SaveChangesAsync();
                AccountController.InvalidatePasswordCache();
            }
            catch
            {
                SaveArchivedGuest(archivedRecord);
                return BadRequest(new { success = false, message = "Unable to restore this account to the database." });
            }

            return Json(new { success = true });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/DeleteArchivedGuest")]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteArchivedGuest(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { success = false, message = "Account email is required." });
            }

            var removed = RemoveArchivedGuestByEmail(email);
            if (removed == null)
            {
                return NotFound(new { success = false, message = "Archived guest account not found." });
            }

            return Json(new { success = true });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/RestoreArchivedStaff")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreArchivedStaff(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { success = false, message = "Account email is required." });
            }

            var normalizedEmail = email.Trim().ToLowerInvariant();
            var existingUser = await db.User
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (existingUser != null)
            {
                return BadRequest(new { success = false, message = "An account with this email already exists in the database." });
            }

            var archivedRecord = RemoveArchivedStaffByEmail(normalizedEmail);
            if (archivedRecord == null)
            {
                return NotFound(new { success = false, message = "Archived staff account not found." });
            }

            if (archivedRecord.IsBlacklisted && archivedRecord.IsBlacklistedForever)
            {
                SaveArchivedStaff(archivedRecord);
                return BadRequest(new { success = false, message = "Permanently blacklisted accounts cannot be restored." });
            }

            var profession = ValidStaffProfessions.FirstOrDefault(
                p => p.Equals(archivedRecord.Profession?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (profession == null && archivedRecord.StaffId.Trim().Length >= 3)
            {
                profession = archivedRecord.StaffId.Trim()[..3].ToUpperInvariant() switch
                {
                    "ADM" => "Admin",
                    "MGR" => "Manager",
                    "SUP" => "Supervisor",
                    "HSK" => "Housekeeper",
                    "TCH" => "Technician",
                    _ => null
                };
            }

            if (profession == null)
            {
                SaveArchivedStaff(archivedRecord);
                return BadRequest(new { success = false, message = "Invalid archived staff profession." });
            }

            DateTime? parsedDob = null;
            if (!string.IsNullOrWhiteSpace(archivedRecord.DateOfBirth) &&
                archivedRecord.DateOfBirth != "-" &&
                DateTime.TryParseExact(
                    archivedRecord.DateOfBirth.Trim(),
                    "dd/MM/yyyy",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var dobValue))
            {
                parsedDob = dobValue;
            }

            User restoredStaff = profession switch
            {
                "Admin" => new Admin(),
                "Manager" => new Manager(),
                "Supervisor" => new Supervisor(),
                "Housekeeper" => new Housekeeper(),
                "Technician" => new Technician(),
                _ => throw new InvalidOperationException("Invalid staff profession.")
            };

            restoredStaff.Email = archivedRecord.Email.Trim();
            restoredStaff.Name = archivedRecord.Name.Trim();
            restoredStaff.DateOfBirth = parsedDob;
            restoredStaff.Gender = string.IsNullOrWhiteSpace(archivedRecord.Gender) || archivedRecord.Gender == "-" ? null : archivedRecord.Gender.Trim();
            restoredStaff.Country = string.IsNullOrWhiteSpace(archivedRecord.Country) || archivedRecord.Country == "-" ? null : archivedRecord.Country.Trim();
            restoredStaff.Phone = archivedRecord.Phone.Trim();
            restoredStaff.DateCreated = ParseArchivedDateTime12Hour(archivedRecord.DateCreated);

            if (!string.IsNullOrWhiteSpace(archivedRecord.HashedPassword))
            {
                restoredStaff.HashedPassword = archivedRecord.HashedPassword;
            }
            else
            {
                var hasher = new PasswordHasher<User>();
                restoredStaff.HashedPassword = hasher.HashPassword(restoredStaff, $"{Guid.NewGuid():N}Aa1!");
            }

            if (archivedRecord.IsBlacklisted &&
                (archivedRecord.IsBlacklistedForever ||
                 (archivedRecord.BlacklistedUntil.HasValue && archivedRecord.BlacklistedUntil.Value > DateTime.Now)))
            {
                restoredStaff.IsBlacklisted = true;
                restoredStaff.IsBlacklistedForever = archivedRecord.IsBlacklistedForever;
                restoredStaff.BlacklistedUntil = archivedRecord.BlacklistedUntil;
                restoredStaff.BlacklistReason = archivedRecord.BlacklistReason;
            }

            try
            {
                db.User.Add(restoredStaff);
                await db.SaveChangesAsync();
                AccountController.InvalidatePasswordCache();
            }
            catch
            {
                SaveArchivedStaff(archivedRecord);
                return BadRequest(new { success = false, message = "Unable to restore this account to the database." });
            }

            return Json(new { success = true });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("Admin/DeleteArchivedStaff")]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteArchivedStaff(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { success = false, message = "Account email is required." });
            }

            var removed = RemoveArchivedStaffByEmail(email);
            if (removed == null)
            {
                return NotFound(new { success = false, message = "Archived staff account not found." });
            }

            return Json(new { success = true });
        }

        [HttpGet]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("AdminLogout")]
        public async Task<IActionResult> AdminLogout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }
    }

    public class ArchivedGuestRecord
    {
        public string GuestId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DateOfBirth { get; set; } = "-";
        public string Gender { get; set; } = "-";
        public string Country { get; set; } = "-";
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string HashedPassword { get; set; } = string.Empty;
        public string DateCreated { get; set; } = string.Empty;
        public string DateArchived { get; set; } = string.Empty;
        public bool IsBlacklisted { get; set; }
        public bool IsBlacklistedForever { get; set; }
        public DateTime? BlacklistedUntil { get; set; }
        public string? BlacklistReason { get; set; }
    }

    public class ArchivedStaffRecord
    {
        public string StaffId { get; set; } = string.Empty;
        public string Profession { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DateOfBirth { get; set; } = "-";
        public string Gender { get; set; } = "-";
        public string Country { get; set; } = "-";
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string HashedPassword { get; set; } = string.Empty;
        public string DateCreated { get; set; } = string.Empty;
        public string DateArchived { get; set; } = string.Empty;
        public bool IsBlacklisted { get; set; }
        public bool IsBlacklistedForever { get; set; }
        public DateTime? BlacklistedUntil { get; set; }
        public string? BlacklistReason { get; set; }
    }

    public class SendActivationCodeDto
    {
        public string RequestId { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }

    public class FinishStaffVerificationDto
    {
        public string Email { get; set; } = string.Empty;
    }
}