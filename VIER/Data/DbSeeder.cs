using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER.Data
{
    public static class DbSeeder
    {
        public static async Task SeedSuperAdminAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DB>();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

            if (await db.Admin.AnyAsync())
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
            var superAdmin = new Admin
            {
                Name = name.Trim(),
                Email = email.Trim(),
                DateOfBirth = new DateTime(1990, 1, 30),
                Gender = "Male",
                Country = "Malaysia",
                Phone = "+60 729403939"
            };
            superAdmin.HashedPassword = hasher.HashPassword(superAdmin, securityPass);

            db.Admin.Add(superAdmin);
            await db.SaveChangesAsync();
        }
    }
}