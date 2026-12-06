using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VIER.Models;
using VIER.Services;

namespace VIER.Controllers;

public sealed class BillingController(HotelService hotel, HotelClock clock) : HotelController
{
    private static bool Matches(Invoice i, string search) => string.IsNullOrWhiteSpace(search) || new[] { i.Code, i.Reservation.Code, i.Customer.Name, i.Customer.Email }.Any(x => x.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));
    private static List<Invoice> FilterInvoices(List<Invoice> all, string search, string status) => all.Where(i => Matches(i, search) && (status == "all" || BillingRules.Calculate(i).Status == status)).ToList();
    private static List<PaymentEntry> FilterTransactions(List<Invoice> all, string search, string kind) => all.SelectMany(i => i.Transactions).Where(t => (kind == "all" || t.Kind.ToString() == kind) && (Matches(t.Invoice, search) || t.Code.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) || t.Reference.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))).OrderByDescending(t => t.Id).ToList();
    public async Task<IActionResult> Index(string tab = "invoices", string search = "", string status = "all", string kind = "all", int page = 1)
    {
        var all = await hotel.Invoices();
        // Populate inverse navigation for display/export even on no-tracking reads.
        foreach (var i in all) foreach (var t in i.Transactions) t.Invoice = i;
        var invoices = FilterInvoices(all, search, status); var transactions = FilterTransactions(all, search, kind);
        tab = tab == "transactions" ? tab : "invoices";
        int total = tab == "invoices" ? invoices.Count : transactions.Count;
        page = Math.Clamp(page, 1, Math.Max(1, (total + 7) / 8));
        return View("~/Views/Billings/Index.cshtml", new BillingPage(invoices.Skip((page-1)*8).Take(8).ToList(), transactions.Skip((page-1)*8).Take(8).ToList(), all.Select(BillingRules.Calculate).ToList(), total, page, tab, search, status, kind));
    }
    public async Task<IActionResult> Invoice(int id, bool print = false)
    {
        var invoice = await hotel.Invoice(id); if (invoice is null) return NotFound(); ViewData["Print"] = print; return View("~/Views/Billings/Invoice.cshtml", invoice);
    }
    public async Task<IActionResult> Receipt(int id, bool print = false)
    {
        var all = await hotel.Invoices(); var invoice = all.SingleOrDefault(i => i.Transactions.Any(t => t.Id == id)); if (invoice is null) return NotFound();
        var entry = invoice.Transactions.Single(t => t.Id == id); entry.Invoice = invoice; ViewData["Print"] = print; return View("~/Views/Billings/Receipt.cshtml", entry);
    }
    private async Task FillPayment(PaymentForm form, bool defaults)
    {
        var all = await hotel.Invoices();
        form.EligibleInvoices = all.Where(i => form.IsRefund ? BillingRules.Calculate(i).RefundDueCents > 0 : !i.IsCancelled && BillingRules.Calculate(i).BalanceCents > 0).ToList();
        if (form.InvoiceId == 0 && form.EligibleInvoices.Count > 0) form.InvoiceId = form.EligibleInvoices[0].Id;
        form.Invoice = all.SingleOrDefault(i => i.Id == form.InvoiceId);
        if (defaults && form.Invoice is { } invoice)
        {
            var totals = BillingRules.Calculate(invoice);
            if (form.IsRefund)
            {
                if (!invoice.Transactions.Any(t => t.Id == form.OriginalPaymentId && t.Kind == TransactionKind.Payment))
                    form.OriginalPaymentId = invoice.Transactions.FirstOrDefault(t => t.Kind == TransactionKind.Payment && BillingRules.Unrefunded(invoice, t.Id) > 0)?.Id;
                form.Amount = Math.Min(totals.RefundDueCents, BillingRules.Unrefunded(invoice, form.OriginalPaymentId ?? 0)) / 100m;
            }
            else form.Amount = totals.BalanceCents / 100m;
        }
    }
    [HttpGet] public async Task<IActionResult> Payment(int invoiceId = 0, bool refund = false, string? returnTo = null)
    {
        var form = new PaymentForm { InvoiceId = invoiceId, IsRefund = refund, RecordedOn = clock.Today, ReturnTo = returnTo }; await FillPayment(form, true); return View("~/Views/Billings/Payment.cshtml", form);
    }
    [HttpPost] public async Task<IActionResult> Payment(PaymentForm form, string command = "save")
    {
        if (command == "review") { ModelState.Clear(); await FillPayment(form, true); return View("~/Views/Billings/Payment.cshtml", form); }
        if (ModelState.IsValid)
        {
            try
            {
                var entry = await hotel.RecordPayment(form, Actor);
                TempData["Info"] = form.IsRefund ? "Refund recorded. The original payment remains in the history." : "Payment recorded. Invoice balance updated.";
                if (form.ReturnTo == "checkout") { var invoice = await hotel.Invoice(entry.InvoiceId); return RedirectToAction("Details", "Reservations", new { id = invoice!.ReservationId }); }
                return RedirectToAction(nameof(Receipt), new { id = entry.Id });
            }
            catch (Exception error) when (error is BusinessRuleException or DbUpdateConcurrencyException) { AddError(error); }
        }
        await FillPayment(form, false); return View("~/Views/Billings/Payment.cshtml", form);
    }
    [HttpGet] public async Task<IActionResult> Adjustment(int invoiceId)
    {
        var invoice = await hotel.Invoice(invoiceId); return invoice is null ? NotFound() : View("~/Views/Billings/Adjustment.cshtml", new AdjustmentForm { InvoiceId = invoice.Id, Invoice = invoice });
    }
    [HttpPost] public async Task<IActionResult> Adjustment(AdjustmentForm form)
    {
        if (ModelState.IsValid)
        {
            try { await hotel.AddAdjustment(form, Actor); TempData["Info"] = "Invoice adjustment recorded."; return RedirectToAction(nameof(Invoice), new { id = form.InvoiceId }); }
            catch (Exception error) when (error is BusinessRuleException or DbUpdateConcurrencyException) { AddError(error); }
        }
        form.Invoice = await hotel.Invoice(form.InvoiceId); return form.Invoice is null ? NotFound() : View("~/Views/Billings/Adjustment.cshtml", form);
    }
    public async Task<IActionResult> Export(string tab = "invoices", string search = "", string status = "all", string kind = "all")
    {
        var all = await hotel.Invoices(); foreach (var i in all) foreach (var t in i.Transactions) t.Invoice = i;
        string Amount(long cents) => (cents / 100m).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        var rows = new List<string[]>();
        if (tab == "transactions")
        {
            rows.Add(["Transaction", "Invoice", "Customer", "Kind", "Amount MYR", "Method", "Date", "Reference", "Original payment"]);
            rows.AddRange(FilterTransactions(all, search, kind).Select(t => new[] { t.Code, t.Invoice.Code, t.Invoice.Customer.Name, t.Kind.ToString(), Amount(t.AmountCents), BillingRules.MethodLabel(t.Method), t.RecordedOn?.ToString("yyyy-MM-dd") ?? "Not recorded", t.Reference, t.OriginalPaymentId?.ToString() ?? "" }));
        }
        else
        {
            rows.Add(["Invoice", "Reservation", "Customer", "Total MYR", "Net received MYR", "Balance MYR", "Refund due MYR", "Status"]);
            rows.AddRange(FilterInvoices(all, search, status).Select(i => { var t = BillingRules.Calculate(i); return new[] { i.Code, i.Reservation.Code, i.Customer.Name, Amount(t.TotalCents), Amount(t.NetPaidCents), Amount(t.BalanceCents), Amount(t.RefundDueCents), t.Status }; }));
        }
        return File(Csv.Write(rows), "text/csv; charset=utf-8", $"vier-{(tab == "transactions" ? "transactions" : "invoices")}-{clock.Today:yyyy-MM-dd}.csv");
    }
}
