# Vier Hotel — C# mini project

An ASP.NET Core MVC hotel administration system with Razor views and a SQL Server Express LocalDB database.

## Quick start

Use Windows with the **.NET 10 SDK** (or a newer SDK with .NET 10 support) and **SQL Server Express LocalDB**. For table browsing inside Visual Studio, install the **SQL Server Data Tools** component. Open a terminal in the folder containing `VierHotel.sln`.

```sh
dotnet restore VierHotel.sln
dotnet build VierHotel.sln -m:1
```

No account setup or sign-in is required.

Start the website:

```sh
dotnet run --project src/VierHotel.Web
```

Open **http://localhost:5080** to go straight to the dashboard. Keep the terminal running; press Ctrl+C to stop the server. You can also open `VierHotel.sln` in an IDE that supports .NET 10, set `VierHotel.Web` as the startup project and select the `VierHotel` launch profile.

## Included modules

| Module | Features |
| --- | --- |
| Dashboard | Occupancy, expected arrivals/departures, booked room revenue chart, room availability and today's guest list |
| Reservations | Create, view, search, edit confirmed bookings, 7-day calendar, availability checking, check-in, check-out, cancellation and CSV export |
| Customers | Create, view and edit profiles; VIP flag; guest notes; reservation history; payment totals; deactivate/reactivate |
| Rooms & inventory | Add and edit rooms; floor/type/capacity/rate; cleaning and maintenance; deactivate/reactivate; current/upcoming stays |
| Payment & billing | Automatic invoices, partial/full payments, charges, discounts, linked refunds, invoice history, printable invoices/receipts and CSV export |
| Workspace | Direct dashboard access, activity history and global search |

“Inventory” means **room inventory** in this project. Stock quantities for towels, toiletries, minibar supplies and suppliers are not included. A VIP flag identifies a guest for special attention; it does not automatically apply a discount.

## A five-minute demonstration

1. Open the dashboard directly. The date badge shows the current hotel date (UTC+8), which also drives arrivals, departures and booking validation. On a fresh database, the sample stays are positioned around the first-run date.
2. Add a customer and optionally mark the profile VIP.
3. Create a reservation. Select dates, click **Check availability**, choose a room and save. The invoice is created in the same transaction.
4. Open the invoice and record a partial payment. The invoice becomes **Partially paid**.
5. Check the guest in when the arrival date matches the hotel date and the room is ready.
6. Record the remaining payment and check out. The room becomes **Cleaning**; open the room and mark it **Ready** after housekeeping.
7. For a separate confirmed booking, record a deposit, cancel the reservation and record the refund. Show that the original booking and payment remain in the history.
8. Use **Print / PDF** on an invoice or receipt. The dedicated print view has a **Print / save PDF** button; choose the browser's PDF destination if needed.

## CRUD and record retention

| Record | Create | Read | Update | Removal behaviour |
| --- | --- | --- | --- | --- |
| Customer | Add profile | List and detail | Edit profile/VIP/notes | Deactivate; reactivate later |
| Room | Add room | List and detail | Edit details/status | Deactivate after reassigning active reservations |
| Reservation | New booking | List/calendar/detail | Edit confirmed booking; check in/out | **Cancel**, with no permanent Delete action |
| Invoice | Automatically with booking | Invoice and history | Append charge/discount or update an eligible booking | Retained; cancelled booking receives a credit |
| Payment/refund | Record transaction | Receipt and history | Existing ledger entries are not overwritten | Retained; refunds are separate linked records |

The interface deliberately uses cancellation and deactivation rather than hard deletion. If your rubric specifically requires a physical SQL `DELETE`, explain this retention design to your lecturer; the project does **not** implement a permanent Delete endpoint.

## Billing behaviour

- Money is stored as integer **sen**; forms accept ringgit with at most two decimal places.
- Invoice total = room nights × saved nightly rate + charges − discounts − cancellation credit.
- Net received = recorded payments − recorded refunds.
- Balance due = max(invoice total − net received, 0).
- Refund due = max(net received − invoice total, 0).
- Payments cannot exceed the outstanding balance. Each refund is limited by both the invoice's credit and the unrefunded amount of its original payment.
- A repeated submission of the same payment form returns the existing transaction; it does not create a second payment.
- Check-out requires both the balance and refund due to be zero.
- The sample cancellation policy credits the **entire invoice** for a cancelled confirmed booking. Money is not refunded automatically: record the actual refund separately.
- Payment methods are Cash, Card, Bank transfer and E-wallet. This is a **recording module**, not a payment gateway. It neither charges cards nor transfers money.
- No tax or service-charge policy is configured. Add an explicit project policy before using it for actual billing.

## Database and sample data

The default database is **VierHotel** on `(localdb)\MSSQLLocalDB`. On first launch the app creates or opens `src/VierHotel.Web/App_Data/VierHotel.mdf`. SQL Server manages its companion transaction log in the same directory. The app uses your Windows account.

To view or edit the actual records, run the **VierHotel** launch profile. In Visual Studio, open **View → SQL Server Object Explorer** and expand **(localdb)\MSSQLLocalDB → Databases → VierHotel → Tables**. Right-click **dbo.Customers** and choose **View Data**. You can open **dbo.Reservations** or **dbo.Invoices** the same way. If the instance is missing, choose **Add SQL Server** and enter `(localdb)\MSSQLLocalDB` using Windows Authentication.

The app loads optional demonstration data when it first sets up an empty LocalDB database. Later launches reopen the same hotel records. If two project copies use different MDF files on the same instance, set a distinct `Database` name in the second copy's connection string.

The seed contains **28 customers, 24 rooms and 31 reservations** from the original demonstration. Every reservation receives an invoice. Original sample records marked Paid become imported payments; their date and method remain **Not recorded**, because those values were not present in the source data. Browser-only changes in a previous hosted demo are not automatically migrated.

Configuration is in `src/VierHotel.Web/appsettings.json`:

```json
"Hotel": {
  "Name": "Vier",
  "DemoDate": null,
  "UtcOffsetHours": 8,
  "SeedSampleData": true
}
```

- `DemoDate` defaults to `null`, so the dashboard and all booking/payment rules use the current date at the configured UTC offset (UTC+8 by default). Refresh an open page after midnight to see the new date.
- For an optional fixed-date presentation, set `DemoDate` to an ISO date such as `"2026-11-12"`. The interface and validation will use that same date.
- For a new installation with no previous database, set `SeedSampleData` to `false` before the first run to start with an empty hotel. Add customers and rooms before booking.
- On first import, sample reservation dates are shifted to the current hotel date. Existing database records keep their original dates; switching to current-date mode or restarting does not move past bookings or reload sample data.
- This mini project uses EF Core `EnsureCreated`. It does not include schema migrations. When changing entity/schema definitions, add proper EF migrations for data you need to retain, or recreate only a disposable demo database.
- Use a SQL Server database backup for the active LocalDB database. Keep the anti-forgery protection keys in `App_Data/keys` with your private backups. The project excludes `App_Data` from publishing.

## Project structure

| Path | Purpose |
| --- | --- |
| `src/VierHotel.Web/Program.cs` | Startup, database and request pipeline |
| `src/VierHotel.Web/Models/Entities.cs` | Database entities and enums |
| `src/VierHotel.Web/Data/` | EF Core context and original seed importer |
| `src/VierHotel.Web/Services/HotelService.cs` | Booking, guest, room and financial operations |
| `src/VierHotel.Web/Services/BillingRules.cs` | Amount validation and invoice calculations |
| `src/VierHotel.Web/Controllers/` | HTTP actions and form handling |
| `src/VierHotel.Web/ViewModels/` | Form validation and view data |
| `src/VierHotel.Web/Views/` | Razor `.cshtml` interface screens |
| `src/VierHotel.Web/wwwroot/` | CSS, local fonts, icon and presentation-only JavaScript |
| `tests/VierHotel.Tests/` | Executable C# integration tests against SQL Server LocalDB |
| `docs/Architecture.md` | Data relationships, state transitions and design explanation |
| `docs/Verification.md` | Validation performed on this package |

C# handles business rules, validation, database access, reporting and rendered views. HTML/CSS remain necessary to display a web interface. The small JavaScript file only controls the mobile navigation, confirmation dialogs and printing; no booking or financial calculations run in JavaScript.

## Run the tests

```sh
dotnet run --project tests/VierHotel.Tests
```

The console test runner reports PASS/FAIL and returns a nonzero exit code for a failure. It creates and removes its own uniquely named LocalDB test databases. Run it under a Windows account that can start `(localdb)\MSSQLLocalDB`.

Coverage includes overlapping and concurrent bookings, date boundaries, capacity, room readiness, rate snapshots, cancellation history, partial settlement, invalid amounts, payment idempotency, refunds, checkout, profile status and sample import.

## Hosting and project scope

This package is a **separate C# implementation**. It does not replace a previously hosted static demonstration. It needs an ASP.NET Core-capable host to run online. A static hosting service cannot execute the C# backend.

For a university demonstration, run it locally using the supplied development profile. This version has **no sign-in or account module**: anyone who can reach the running app can use its functions. Activity is labelled `Front desk (demo)` rather than attributed to an individual user. Keep it local for demonstrations; add access control before exposing it to other users. LocalDB uses a transaction-scoped application lock to serialize front-desk updates.

Publish the web application with:

```sh
dotnet publish src/VierHotel.Web -c Release -o publish
```

Keep the data directory outside public static files and preserve it between deployments. `AllowedHosts` defaults to `localhost;127.0.0.1`. The production pipeline expects HTTPS. The development profile uses local HTTP for straightforward setup.

## Official reference material

- [.NET SDK downloads](https://dotnet.microsoft.com/download/dotnet/10.0)
- [ASP.NET Core MVC overview](https://learn.microsoft.com/aspnet/core/mvc/overview?view=aspnetcore-10.0)
- [SQL Server Express LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb)
- [EF Core SQL Server provider](https://learn.microsoft.com/ef/core/providers/sql-server/)
- [Anti-forgery protection](https://learn.microsoft.com/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0)

Use the README, source comments and tests to understand the implementation and explain your design choices in your presentation.
