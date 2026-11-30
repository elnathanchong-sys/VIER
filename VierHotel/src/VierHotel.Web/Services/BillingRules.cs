using System.Globalization;
using VierHotel.Web.Models;

namespace VierHotel.Web.Services;

public sealed record InvoiceTotals(long RoomCents, long AdjustmentCents, long SubtotalCents, long CreditCents,
    long TotalCents, long PaidCents, long RefundedCents, long NetPaidCents, long BalanceCents, long RefundDueCents, string Status);

public static class BillingRules
{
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
        long subtotal = checked(room + adjustments), credit = invoice.IsCancelled ? subtotal : 0, total = subtotal - credit;
        long paid = invoice.Transactions.Where(x => x.Kind == TransactionKind.Payment).Sum(x => x.AmountCents);
        long refunded = invoice.Transactions.Where(x => x.Kind == TransactionKind.Refund).Sum(x => x.AmountCents);
        long net = paid - refunded, balance = Math.Max(0, total - net), refundDue = Math.Max(0, net - total);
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
    public static string StatusLabel(ReservationStatus value) => value switch { ReservationStatus.CheckedIn => "Checked in", ReservationStatus.CheckedOut => "Checked out", _ => value.ToString() };
    public static string MethodLabel(PaymentMethod value) => value switch { PaymentMethod.BankTransfer => "Bank transfer", PaymentMethod.EWallet => "E-wallet", PaymentMethod.NotRecorded => "Not recorded", _ => value.ToString() };
    public static string BadgeClass(string status) => status switch { "Paid" or "Checked in" or "Occupied" => "green", "Partially paid" or "Cleaning" => "amber", "Refund due" => "red", "Confirmed" or "Available" or "Unpaid" => "blue", _ => "gray" };
    public static string Initials(string name) => string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(x => char.ToUpperInvariant(x[0])));
}
