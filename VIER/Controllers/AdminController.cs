using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER.Controllers
{
    public class AdminController(DB db) : Controller
    {
        private static readonly HashSet<string> ValidRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            "Guest", "Admin", "Manager", "Supervisor", "Housekeeper", "Technician"
        };

        private static bool IsGuestAccount(User user) =>
            string.Equals(user.Role, "Guest", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(user.Role);

        [HttpGet]
        [Authorize(Roles = "Admin,SuperAdmin")]
        [Route("AccountRepo")]
        public async Task<IActionResult> AccountRepo(string? role = null)
        {
            var selectedRole = !string.IsNullOrWhiteSpace(role)
                ? ValidRoles.FirstOrDefault(r => r.Equals(role, StringComparison.OrdinalIgnoreCase))
                : null;

            if (selectedRole == null)
            {
                ViewBag.SelectedRole = null;
                return View(Enumerable.Empty<User>());
            }

            var allUsers = await db.User
                .AsNoTracking()
                .ToListAsync();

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

            return Json(new { requests });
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

            if (user == null || !IsGuestAccount(user))
            {
                return NotFound(new { success = false, message = "Guest account not found." });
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

            if (user == null || !IsGuestAccount(user))
            {
                return NotFound(new { success = false, message = "Guest account not found." });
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
        public async Task<IActionResult> DeleteAccount(string email)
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

            try
            {
                db.User.Remove(user);
                await db.SaveChangesAsync();
                AccountController.InvalidatePasswordCache();
            }
            catch (DbUpdateException)
            {
                return BadRequest(new { success = false, message = "Cannot delete this account because it is linked to existing hotel records." });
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

    public class SendActivationCodeDto
    {
        public string RequestId { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }
}