using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER;

// makes the codes shown to guests and staff: PREFIX-YYMMDD-###
//   BK-251202-001  booking (all rooms of one online booking)
//   SO-251202-014  service order
//   MR-251202-003  maintenance ticket
// YYMMDD = the day it was made, ### = number of the day (starts at 001 every day, max 999)
public static class CodeMaker
{
    public const int MaxPerDay = 999;

    // the next free code for today, e.g. Next(db, "SO") -> "SO-251202-015"
    // (two people saving at the same moment can get the same code: the unique index stops the second one,
    //  so callers save inside TrySave below)
    public static string Next(DB db, string prefix)
    {
        string start = $"{prefix}-{DateTime.Now:yyMMdd}-";

        // highest code made today (the ### part is always 3 digits, so text order = number order)
        string? last = prefix switch
        {
            "BK" => db.Reservations.Where(r => r.BookingRef != null && r.BookingRef.StartsWith(start)).Max(r => r.BookingRef),
            "SO" => db.ServiceOrder.Where(o => o.OrderNo.StartsWith(start)).Max(o => o.OrderNo),
            "MR" => db.MaintenanceRequest.Where(m => m.TicketNo.StartsWith(start)).Max(m => m.TicketNo),
            _ => throw new ArgumentException("Unknown code prefix " + prefix)
        };

        int number = last == null ? 1 : int.Parse(last.Substring(start.Length)) + 1;
        if (number > MaxPerDay)
        {
            throw new InvalidOperationException("Too many for today, please try again tomorrow.");
        }

        return start + number.ToString("D3");
    }

    // the code n numbers after this one, e.g. Add("SO-251202-014", 2) -> "SO-251202-016"
    // (used when several orders are saved together)
    public static string Add(string code, int n)
    {
        int number = int.Parse(code.Substring(code.Length - 3)) + n;
        if (number > MaxPerDay)
        {
            throw new InvalidOperationException("Too many for today, please try again tomorrow.");
        }

        return code.Substring(0, code.Length - 3) + number.ToString("D3");
    }

    // runs "give a code + save" again (up to 3 times) when another save took the same code just now
    public static void TrySave(DB db, Action giveCode)
    {
        for (int attempt = 1; ; attempt++)
        {
            giveCode();
            try
            {
                db.SaveChanges();
                return;
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // the code was taken by someone else: try the next number
            }
        }
    }
}
