using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Testing1.Models;

namespace Testing1.Data
{
    public static class DbSeeder
    {
        public static async Task SeedSuperAdminAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

            if (await db.Users.AnyAsync(u => u.Role == "SuperAdmin"))
            {
                return;
            }

            var name = config["SuperAdminSettings:Name"];
            var email = config["SuperAdminSettings:Email"];
            var securityPass = config["SuperAdminSettings:SecurityPass"];

            if (string.IsNullOrWhiteSpace(name) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(securityPass))
            {
                return;
            }

            var hasher = new PasswordHasher<User>();
            var superAdmin = new User
            {
                Name = name.Trim(),
                Email = email.Trim(),
                DateOfBirth = new DateTime(1990, 1, 30),
                Gender = "Male",
                Country = "Malaysia",
                CountryCode = "+60",
                PhoneNumber = "729403939",
                Role = "SuperAdmin"
            };
            superAdmin.PasswordHash = hasher.HashPassword(superAdmin, securityPass);

            db.Users.Add(superAdmin);
            await db.SaveChangesAsync();
        }
    }
}