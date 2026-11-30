using VierHotel.Web.Models;
using VierHotel.Web.Services;

namespace VierHotel.Web.ViewModels;

public sealed record DashboardPage(DateOnly Today, List<Reservation> Reservations, List<Room> Rooms, List<ActivityEntry> Activity, string Period, string Tab);
public sealed record ReservationListPage(List<Reservation> Items, int Total, int Page, string Search, string Status, string Type, string View, DateOnly CalendarStart);
public sealed record CustomerListPage(List<Customer> Items, List<Invoice> Invoices, int Total, int Page, string Search, string Category, int VipCount, int ReturningCount);
public sealed record CustomerDetailPage(Customer Customer, List<Reservation> Reservations, List<Invoice> Invoices);
public sealed record RoomsPage(List<Room> Rooms, List<Reservation> Reservations, string Floor, string Type, string Status);
public sealed record RoomDetailPage(Room Room, List<Reservation> Reservations);
public sealed record BillingPage(List<Invoice> Invoices, List<PaymentEntry> Transactions, List<InvoiceTotals> AllTotals, int Total, int Page, string Tab, string Search, string Status, string Kind);
public sealed record SearchPage(string Query, List<Customer> Customers, List<Reservation> Reservations, List<Invoice> Invoices);
