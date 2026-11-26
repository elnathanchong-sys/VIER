using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER;

// housekeeping & maintenance rules:
// automatic task assignment with a waiting queue + raising late tasks to High
public static class TaskDispatcher
{
    // ===================== rules =====================

    public static readonly string[] Priorities = ["High", "Normal", "Low"];

    // housekeeping
    public const int MaxRooms = 5;
    public const string ServiceDelivery = "Service Delivery";
    public static readonly string[] CleaningTypes = ["Checkout Clean", "Daily Service", "Deep Clean"];

    // maintenance
    public const int MaxJobs = 2;
    public static readonly string[] MaintenanceCategories = ["Plumbing", "Electrical", "Air-conditioning", "Furniture", "Appliance", "Other"];

    // ReadyBy is set automatically: created time + these minutes (kept short for the demo)
    public static readonly Dictionary<string, int> CleaningWindow = new()
    {
        ["Checkout Clean"] = 60,
        ["Daily Service"] = 120,
        ["Deep Clean"] = 240,
    };

    public static readonly Dictionary<string, int> MaintenanceWindow = new()
    {
        ["High"] = 60,
        ["Normal"] = 180,
        ["Low"] = 720,
    };

    // preparation time: a waiting task is late once less than this is left before ReadyBy
    public static readonly Dictionary<string, int> CleaningPrep = new()
    {
        ["Checkout Clean"] = 30,
        ["Daily Service"] = 30,
        ["Deep Clean"] = 120,
    };

    // a service delivery only needs the housekeeper to get there on time
    // (not the service's standard time: laundry takes 240 min but can be ordered 2 h ahead)
    public const int DeliveryPrep = 30;

    public static readonly Dictionary<string, int> MaintenancePrep = new()
    {
        ["High"] = 30,
        ["Normal"] = 60,
        ["Low"] = 120,
    };

    // tasks are only handed out when they are due within this many hours
    // (so an extra bed ordered for next week does not block a housekeeper today)
    public const int AssignAheadHours = 12;

    // statuses that still need work
    public static bool IsOpen(string status)
    {
        return status == "Queued" || status == "Assigned" || status == "In Progress";
    }

    // not started yet
    public static bool IsWaiting(string status)
    {
        return status == "Queued" || status == "Assigned";
    }

    // ===================== housekeeping =====================

    // true if the room already has a cleaning task that is not finished
    // (service deliveries do not count, a room can get towels while it waits for cleaning)
    public static bool RoomHasOpenTask(DB db, string roomNumber)
    {
        return db.HousekeepingTask.Any(t => t.RoomNumber == roomNumber &&
                                           t.TaskType != ServiceDelivery &&
                                           (t.Status == "Queued" || t.Status == "Assigned" || t.Status == "In Progress"));
    }

    // create a cleaning task and give it out straight away (null = room already has an open cleaning task)
    public static HousekeepingTask? CreateCleaningTask(DB db, string roomNumber, string taskType, string priority, string? notes)
    {
        roomNumber = roomNumber.Trim().ToUpper();

        // one open cleaning task per room
        if (RoomHasOpenTask(db, roomNumber))
        {
            return null;
        }

        DateTime now = DateTime.Now;

        var task = new HousekeepingTask
        {
            RoomNumber = roomNumber,
            TaskType = taskType,
            Priority = priority,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = "Queued",
            ReadyBy = now.AddMinutes(CleaningWindow[taskType]),
            CreatedAt = now
        };

        db.HousekeepingTask.Add(task);
        db.SaveChanges();

        AssignHousekeeping(db);
        return task;
    }

    // FOR JEFFERSON: call this in the check-out action after the guest has checked out
    // e.g. TaskDispatcher.CreateCheckoutClean(db, "305");
    // returns null if the room already has an open cleaning task
    public static HousekeepingTask? CreateCheckoutClean(DB db, string roomNumber)
    {
        return CreateCleaningTask(db, roomNumber, "Checkout Clean", "High", "Guest checked out");
    }

    // a housekeeper delivers a service order (laundry, extra bed...) to the room
    public static HousekeepingTask CreateServiceTask(DB db, ServiceOrder order, Service service)
    {
        string notes = $"{order.OrderNo} · {service.Name} x{order.Quantity}";
        if (!string.IsNullOrWhiteSpace(order.Note))
        {
            notes += " · " + order.Note.Trim();
        }

        var task = new HousekeepingTask
        {
            RoomNumber = order.RoomNumber,
            TaskType = ServiceDelivery,
            Priority = "Normal",
            Notes = notes.Length > 200 ? notes.Substring(0, 200) : notes,
            Status = "Queued",
            ReadyBy = order.ServiceTime,        // must be delivered by the time the guest asked for
            CreatedAt = DateTime.Now,
            ServiceOrderId = order.Id
        };

        db.HousekeepingTask.Add(task);
        db.SaveChanges();

        AssignHousekeeping(db);
        return task;
    }

    // preparation time of one task
    public static int PrepMinutes(HousekeepingTask task)
    {
        if (task.TaskType == ServiceDelivery)
        {
            return DeliveryPrep;
        }

        return CleaningPrep.GetValueOrDefault(task.TaskType, 30);
    }

    // late = still waiting and less than the preparation time is left before ReadyBy
    public static bool IsLate(HousekeepingTask task, DateTime now)
    {
        return IsWaiting(task.Status) && now > task.ReadyBy.AddMinutes(-PrepMinutes(task));
    }

    // when the Cleaning Board opens: raise late tasks to High, then give out the queue
    // returns how many tasks were raised
    public static int EscalateHousekeeping(DB db)
    {
        DateTime now = DateTime.Now;

        // waiting tasks that are not High yet
        var waiting = db.HousekeepingTask
            .Include(t => t.ServiceOrder)
            .ThenInclude(o => o!.Service)
            .Where(t => (t.Status == "Queued" || t.Status == "Assigned") && t.Priority != "High")
            .ToList();

        int raised = 0;
        foreach (var task in waiting)
        {
            if (IsLate(task, now))
            {
                task.Priority = "High";
                task.RaisedAt = DateTime.Now;
                raised++;
            }
        }

        if (raised > 0)
        {
            db.SaveChanges();
        }

        AssignHousekeeping(db);
        return raised;
    }

    // give queued tasks to free housekeepers
    // runs after a task is created, completed or cancelled, and when the board opens
    public static void AssignHousekeeping(DB db)
    {
        while (true)
        {
            DateTime dueBefore = DateTime.Now.AddHours(AssignAheadHours);

            // next task in the queue: High first, then Normal, then Low, oldest first
            // (OrderByDescending on true/false puts the "true" ones first)
            var task = db.HousekeepingTask
                .Where(t => t.Status == "Queued" && t.ReadyBy <= dueBefore)
                .OrderByDescending(t => t.Priority == "High")
                .ThenByDescending(t => t.Priority == "Normal")
                .ThenBy(t => t.CreatedAt)
                .FirstOrDefault();

            if (task == null)
            {
                return; // queue is empty
            }

            // free housekeeper = not working on a room now and under the limit,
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

    // when a Service Delivery task starts or finishes, the guest's order follows it
    // (call before SaveChanges, the order is saved together with the task)
    public static void SyncServiceOrder(DB db, HousekeepingTask task)
    {
        if (task.ServiceOrderId == null)
        {
            return;
        }

        var order = db.ServiceOrder.Find(task.ServiceOrderId);
        if (order == null || order.Status == "Cancelled")
        {
            return;
        }

        if (task.Status == "In Progress" && order.Status == "Confirmed")
        {
            order.Status = "In Progress";
            order.StartedAt = task.StartedAt;
        }
        else if (task.Status == "Completed")
        {
            order.Status = "Completed";
            order.StartedAt ??= task.StartedAt;
            order.CompletedAt = task.CompletedAt;
        }
    }

    // ===================== maintenance =====================

    // true if the room already has an open request of the same category
    public static bool RoomHasOpenRequest(DB db, string roomNumber, string category)
    {
        return db.MaintenanceRequest.Any(r => r.RoomNumber == roomNumber && r.Category == category &&
                                             (r.Status == "Queued" || r.Status == "Assigned" || r.Status == "In Progress"));
    }

    // create a maintenance request and give it out straight away (null = same problem already open)
    // reportedByEmail = the supervisor or the guest, bookingRef only when a guest reports it
    public static MaintenanceRequest? CreateMaintenanceRequest(DB db, string roomNumber, string category, string priority,
                                                               string description, string? reportedByEmail, string? bookingRef)
    {
        roomNumber = roomNumber.Trim().ToUpper();

        // one open request per room + category (stops duplicate reports)
        if (RoomHasOpenRequest(db, roomNumber, category))
        {
            return null;
        }

        DateTime now = DateTime.Now;

        var request = new MaintenanceRequest
        {
            RoomNumber = roomNumber,
            Category = category,
            Priority = priority,
            Description = description.Trim(),
            Status = "Queued",
            ReadyBy = now.AddMinutes(MaintenanceWindow[priority]),
            CreatedAt = now,
            ReportedByEmail = reportedByEmail,
            BookingRef = bookingRef
        };

        db.MaintenanceRequest.Add(request);
        db.SaveChanges();

        AssignMaintenance(db);
        return request;
    }

    // late = still waiting and less than the preparation time is left before ReadyBy
    public static bool IsLate(MaintenanceRequest request, DateTime now)
    {
        int prep = MaintenancePrep.GetValueOrDefault(request.Priority, 60);
        return IsWaiting(request.Status) && now > request.ReadyBy.AddMinutes(-prep);
    }

    // when the Maintenance Board opens: raise late requests to High, then give out the queue
    public static int EscalateMaintenance(DB db)
    {
        DateTime now = DateTime.Now;

        var waiting = db.MaintenanceRequest
            .Where(r => (r.Status == "Queued" || r.Status == "Assigned") && r.Priority != "High")
            .ToList();

        int raised = 0;
        foreach (var request in waiting)
        {
            if (IsLate(request, now))
            {
                request.Priority = "High";
                request.RaisedAt = DateTime.Now;
                raised++;
            }
        }

        if (raised > 0)
        {
            db.SaveChanges();
        }

        AssignMaintenance(db);
        return raised;
    }

    // give queued requests to free technicians
    // runs after a request is created, completed or cancelled, and when the board opens
    public static void AssignMaintenance(DB db)
    {
        while (true)
        {
            DateTime dueBefore = DateTime.Now.AddHours(AssignAheadHours);

            // next request in the queue: High first, then Normal, then Low, oldest first
            var request = db.MaintenanceRequest
                .Where(r => r.Status == "Queued" && r.ReadyBy <= dueBefore)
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
