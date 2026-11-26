#nullable disable

namespace VIER.Models
{
    // manager / admin: Operation Summary pages (read-only, today's numbers)

    // page 1: Overview
    public class OverviewVM
    {
        public int OpenTasks { get; set; }
        public int OpenRequests { get; set; }
        public int LateTasks { get; set; }
        public int LateRequests { get; set; }
        public decimal SalesToday { get; set; }
        public int OrdersToday { get; set; }

        public int StaffBusy { get; set; }
        public int StaffTotal { get; set; }
        public int ServicesDueToday { get; set; }
        public int DoneToday { get; set; }          // tasks + requests finished today

        public List<LateItem> Late { get; set; } = [];
    }

    // one late task or request in the "Needs attention" list
    public class LateItem
    {
        public bool IsCleaning { get; set; }        // false = maintenance
        public string Room { get; set; }
        public string What { get; set; }            // task type or category
        public string Priority { get; set; }
        public string Status { get; set; }
        public DateTime ReadyBy { get; set; }
        public string AssignedTo { get; set; }      // empty = still in the queue
        public DateTime? RaisedAt { get; set; }     // the system raised it to High for running late
        public bool IsLate { get; set; }
    }

    // page 2: Cleaning & Maintenance
    public class OperationsVM
    {
        public Dictionary<string, int> TaskCounts { get; set; } = new();
        public Dictionary<string, int> RequestCounts { get; set; } = new();
        public Dictionary<string, int> OpenByType { get; set; } = new();       // cleaning task types
        public Dictionary<string, int> OpenByCategory { get; set; } = new();   // maintenance categories
        public Dictionary<string, int> OpenByPriority { get; set; } = new();   // tasks + requests
        public int LateTasks { get; set; }
        public int LateRequests { get; set; }

        // every open task and request, High first (read-only list)
        public List<LateItem> OpenWork { get; set; } = [];
    }

    // page 3: Staff workload
    public class StaffVM
    {
        public List<WorkloadRow> Housekeepers { get; set; } = [];
        public List<WorkloadRow> Technicians { get; set; } = [];
    }

    // one staff member in the workload table
    public class WorkloadRow
    {
        public string Name { get; set; }
        public int Open { get; set; }
        public int Max { get; set; }
        public bool Busy { get; set; }
        public string WorkingOn { get; set; }       // room being worked on now (empty = none)
        public int Waiting { get; set; }            // assigned but not started yet
        public string Next { get; set; }            // the next job waiting for them (empty = none)
        public int DoneToday { get; set; }
    }

    // page 4: Service sales
    public class SalesVM
    {
        public int OrdersToday { get; set; }
        public decimal SalesToday { get; set; }
        public decimal RefundsToday { get; set; }
        public int ServicesDueToday { get; set; }

        public List<DayTotal> LastSevenDays { get; set; } = [];
        public List<TopService> TopServices { get; set; } = [];
        public Dictionary<string, decimal> ByCategory { get; set; } = new();  // this month
        public decimal MonthSales { get; set; }
    }

    // one bar of the 7-day chart
    public class DayTotal
    {
        public DateTime Day { get; set; }
        public decimal Sales { get; set; }
        public int Orders { get; set; }
    }

    // one of the top services this month
    public class TopService
    {
        public string Name { get; set; }
        public int Orders { get; set; }
        public decimal Revenue { get; set; }
    }
}
