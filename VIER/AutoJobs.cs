using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER;

// ===================== Booking & Reservation: automatic jobs =====================
// runs in the background while the website is on: once at start, then every 5 minutes
// - 11:00 am check-out of guests still checked in on their departure day
// - no-show for bookings never checked in
// - guests arriving today in a room under repair are moved to another room
public class AutoJobs(IServiceScopeFactory scopes, ILogger<AutoJobs> log) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                // a new DB for every run (the DB is "scoped", it can't live as long as this job)
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<DB>();
                BookingLinks.RunAuto(db, DateTime.Now);
            }
            catch (DbUpdateConcurrencyException)
            {
                // a guest or staff member changed the same booking at the same moment: try again next time
            }
            catch (Exception error)
            {
                // never stop the website because of this job, just write it in the log
                log.LogError(error, "Automatic booking jobs failed");
            }

            try
            {
                await Task.Delay(Every, stop);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }
}
