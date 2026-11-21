using VIER.Models;

namespace VIER;

// automatic task assignment with a waiting queue
public static class TaskDispatcher
{
    // housekeeping rules
    public const int MaxRooms = 5;
    public static readonly string[] CleaningTypes = ["Checkout Clean", "Daily Service", "Deep Clean"];
    public static readonly string[] Priorities = ["High", "Normal", "Low"];

    // maintenance rules
    public const int MaxJobs = 2;
    public static readonly string[] MaintenanceCategories = ["Plumbing", "Electrical", "Air-conditioning", "Furniture", "Appliance", "Other"];

    // statuses that still need work
    public static bool IsOpen(string status)
    {
        return status == "Queued" || status == "Assigned" || status == "In Progress";
    }

    // true if the room already has a cleaning task that is not finished
    public static bool RoomHasOpenTask(DB db, string roomNumber)
    {
        return db.HousekeepingTask.Any(t => t.RoomNumber == roomNumber &&
                                           (t.Status == "Queued" || t.Status == "Assigned" || t.Status == "In Progress"));
    }

    // create a cleaning task and give it out straight away
    // (also for Jefferson's check-out: TaskDispatcher.CreateCleaningTask(db, "305", "Checkout Clean", "High", null);)
    public static HousekeepingTask? CreateCleaningTask(DB db, string roomNumber, string taskType, string priority, string? notes)
    {
        roomNumber = roomNumber.Trim().ToUpper();

        // one open cleaning task per room
        if (RoomHasOpenTask(db, roomNumber))
        {
            return null;
        }

        var task = new HousekeepingTask
        {
            RoomNumber = roomNumber,
            TaskType = taskType,
            Priority = priority,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = "Queued",
            CreatedAt = DateTime.Now
        };

        db.HousekeepingTask.Add(task);
        db.SaveChanges();

        AssignHousekeeping(db);
        return task;
    }

    // give queued tasks to free housekeepers
    // runs after a task is created, completed or cancelled
    public static void AssignHousekeeping(DB db)
    {
        while (true)
        {
            // next task in the queue: High first, then Normal, then Low, oldest first
            // (OrderByDescending on true/false puts the "true" ones first)
            var task = db.HousekeepingTask
                .Where(t => t.Status == "Queued")
                .OrderByDescending(t => t.Priority == "High")
                .ThenByDescending(t => t.Priority == "Normal")
                .ThenBy(t => t.CreatedAt)
                .FirstOrDefault();

            if (task == null)
            {
                return; // queue is empty
            }

            // free housekeeper = not cleaning a room now and under the limit,
            // the one with the fewest open tasks gets it
            var staff = db.Housekeeper
                .Select(h => new
                {
                    h.Email,
                    h.Name,
                    Open = h.Tasks.Count(t => t.Status == "Assigned" || t.Status == "In Progress"),
                    Busy = h.Tasks.Any(t => t.Status == "In Progress")
                })
                .Where(h => !h.Busy && h.Open < MaxRooms)
                .OrderBy(h => h.Open)
                .ThenBy(h => h.Name)
                .FirstOrDefault();

            if (staff == null)
            {
                return; // nobody is free, task stays Queued
            }

            task.Status = "Assigned";
            task.AssignedToEmail = staff.Email;
            task.AssignedAt = DateTime.Now;
            db.SaveChanges();
        }
    }

    // ===================== maintenance =====================

    // true if the room already has an open request of the same category
    public static bool RoomHasOpenRequest(DB db, string roomNumber, string category)
    {
        return db.MaintenanceRequest.Any(r => r.RoomNumber == roomNumber && r.Category == category &&
                                             (r.Status == "Queued" || r.Status == "Assigned" || r.Status == "In Progress"));
    }

    // create a maintenance request and give it out straight away
    public static MaintenanceRequest? CreateMaintenanceRequest(DB db, string roomNumber, string category, string priority, string description, string? reportedByEmail)
    {
        roomNumber = roomNumber.Trim().ToUpper();

        // one open request per room + category (stops duplicate reports)
        if (RoomHasOpenRequest(db, roomNumber, category))
        {
            return null;
        }

        var request = new MaintenanceRequest
        {
            RoomNumber = roomNumber,
            Category = category,
            Priority = priority,
            Description = description.Trim(),
            Status = "Queued",
            CreatedAt = DateTime.Now,
            ReportedByEmail = reportedByEmail
        };

        db.MaintenanceRequest.Add(request);
        db.SaveChanges();

        AssignMaintenance(db);
        return request;
    }

    // give queued requests to free technicians
    // runs after a request is created, completed or cancelled
    public static void AssignMaintenance(DB db)
    {
        while (true)
        {
            // next request in the queue: High first, then Normal, then Low, oldest first
            var request = db.MaintenanceRequest
                .Where(r => r.Status == "Queued")
                .OrderByDescending(r => r.Priority == "High")
                .ThenByDescending(r => r.Priority == "Normal")
                .ThenBy(r => r.CreatedAt)
                .FirstOrDefault();

            if (request == null)
            {
                return; // queue is empty
            }

            // free technician = not fixing something now and under the limit,
            // the one with the fewest open jobs gets it
            var staff = db.Technician
                .Select(t => new
                {
                    t.Email,
                    t.Name,
                    Open = t.Jobs.Count(r => r.Status == "Assigned" || r.Status == "In Progress"),
                    Busy = t.Jobs.Any(r => r.Status == "In Progress")
                })
                .Where(t => !t.Busy && t.Open < MaxJobs)
                .OrderBy(t => t.Open)
                .ThenBy(t => t.Name)
                .FirstOrDefault();

            if (staff == null)
            {
                return; // nobody is free, request stays Queued
            }

            request.Status = "Assigned";
            request.AssignedToEmail = staff.Email;
            request.AssignedAt = DateTime.Now;
            db.SaveChanges();
        }
    }
}
