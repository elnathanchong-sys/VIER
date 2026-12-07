using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
    {
        public DbSet<User> Users { get; set; }

        // Set to true to temporarily stop recording data; set to false to resume
        private static bool PauseDatabaseWrites = true;

        public override int SaveChanges()
        {
            if (PauseDatabaseWrites)
            {
                return 0;
            }

            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (PauseDatabaseWrites)
            {
                return Task.FromResult(0);
            }

            return base.SaveChangesAsync(cancellationToken);
        }
    }
}