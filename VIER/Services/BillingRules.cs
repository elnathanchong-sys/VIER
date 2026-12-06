using System.Globalization;
using VIER.Models;

namespace VIER.Services;

public sealed record InvoiceTotals(long RoomCents, long AdjustmentCents, long SubtotalCents, long CreditCents,
    long TotalCents, long PaidCents, long RefundedCents, long NetPaidCents, long BalanceCents, long RefundDueCents, string Status);

public static class BillingRules
{
    // Guest cancellations are already settled by BookingLinks.Cancel. Only a front-desk
    // credit leaves payments to be refunded manually. Keep this event on the invoice.
    internal const string FrontDeskCredit = "Cancelled at the front desk. Full bill credited. Record any outstanding refunds separately.";

    public static long ToCents(decimal amount)
    {
        if (amount <= 0 || amount > 9_999_999.99m || decimal.Round(amount, 2) != amount)
            throw new BusinessRuleException("Enter an amount greater than zero, with no more than two decimal places.");
        return checked((long)(amount * 100m));
    }

    public static InvoiceTotals Calculate(Invoice invoice)
    {
        long room = checked(invoice.Nights * invoice.NightlyRateCents);
        long adjustments = invoice.Adjustments.Sum(x => x.AmountCents);
        long subtotal = checked(room + adjustments);
        long paid = invoice.Transactions.Where(x => x.Kind == TransactionKind.Payment).Sum(x => x.AmountCents);
        long refunded = invoice.Transactions.Where(x => x.Kind == TransactionKind.Refund).Sum(x => x.AmountCents);
        long net = paid - refunded;
        bool settledOnline = invoice.IsCancelled && invoice.Reservation?.BookingRef != null &&
                             !invoice.History.Any(e => e.Description == FrontDeskCredit);
        long total = !invoice.IsCancelled ? subtotal : settledOnline ? net : 0;
        long credit = subtotal - total, balance = Math.Max(0, total - net), refundDue = Math.Max(0, net - total);
        string status = refundDue > 0 ? "Refund due" : invoice.IsCancelled ? "Cancelled" : balance == 0 ? "Paid" : net > 0 ? "Partially paid" : "Unpaid";
        return new(room, adjustments, subtotal, credit, total, paid, refunded, net, balance, refundDue, status);
    }

    public static long Unrefunded(Invoice invoice, int paymentId)
    {
        var payment = invoice.Transactions.SingleOrDefault(x => x.Id == paymentId && x.Kind == TransactionKind.Payment);
        return payment is null ? 0 : payment.AmountCents - invoice.Transactions.Where(x => x.Kind == TransactionKind.Refund && x.OriginalPaymentId == paymentId).Sum(x => x.AmountCents);
    }
    public static string Money(long cents) => "RM " + (cents / 100m).ToString("N2", CultureInfo.GetCultureInfo("en-MY"));
    public static string Date(DateOnly? date) => date?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? "Not recorded";
    public static string StatusLabel(ReservationStatus value) => value switch { ReservationStatus.CheckedIn => "Checked in", ReservationStatus.CheckedOut => "Checked out", ReservationStatus.NoShow => "No-show", _ => value.ToString() };
    public static string MethodLabel(PaymentMethod value) => value switch { PaymentMethod.BankTransfer => "Bank transfer", PaymentMethod.EWallet => "E-wallet", PaymentMethod.NotRecorded => "Not recorded", _ => value.ToString() };
    public static string BadgeClass(string status) => status switch { "Paid" or "Checked in" or "Occupied" => "green", "Partially paid" or "Cleaning" => "amber", "Refund due" => "red", "Confirmed" or "Available" or "Unpaid" => "blue", _ => "gray" };
    public static string Initials(string name) => string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(x => char.ToUpperInvariant(x[0])));
}
