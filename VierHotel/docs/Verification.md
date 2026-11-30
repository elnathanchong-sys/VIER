# Verification

## SQL Server LocalDB

The application and test projects target .NET 10 and use the EF Core SQL Server provider **10.0.15**.

On 28 November 2026, VierHotel opened the hotel dashboard in Visual Studio using `(localdb)\MSSQLLocalDB`. A query against the live `VierHotel` database verified all eight table counts.

| LocalDB table | Records |
| --- | ---: |
| Customers | 30 |
| Rooms | 24 |
| Reservations | 32 |
| Invoices | 32 |
| Transactions | 28 |
| InvoiceEvents | 39 |
| Adjustments | 0 |
| Activity | 15 |
| **Total** | **200** |

The Debug and Release solution builds completed with zero warnings and errors. All 29 LocalDB integration tests passed in Visual Studio, including the test that reopens a hotel with saved guest data. The Release publish included the web application and demonstration data. After restarting the application, a direct query counted 200 records in the active database, including 30 customers and 32 reservations.

## C# test coverage

The supplied `tests/VierHotel.Tests` executable covers:

- Booking and invoice creation in one transaction.
- Overlap rejection, half-open stay boundaries, invalid dates and capacity.
- Cleaning, maintenance and check-in restrictions.
- Partial payments, full settlement and room cleaning after check-out.
- Rejection of zero/negative/excess/fractional-cent payments and invalid methods/dates.
- Idempotent payment submissions and rejection of changed request reuse.
- Charges, discounts and nonnegative invoice totals.
- Cancellation history and release of room inventory.
- Refund limits, links to the original payment and rejection of cross-invoice refunds.
- Full refund settlement and discounts that require a refund before check-out.
- Stale edits, saved booking rates and paid customer-reassignment protection.
- Unique guest emails, inactive profiles/rooms and restrictions on occupied inventory.
- Repeatable seed import and preservation of unknown imported payment metadata.
- A hotel started with sample data disabled keeps the saved guest and room count when reopened with sample data enabled.
- CSV quoting and spreadsheet-formula neutralisation.
- Six concurrent overlapping requests producing exactly one committed booking and invoice.

Run these checks with:

```sh
dotnet run --project tests/VierHotel.Tests
```

## Previous-release HTTP checks

All 62 HTTP checks passed in the previous release using a temporary hotel database.

- The dashboard badge displayed the current hotel date at UTC+8.
- The sidebar used current-date mode, and the previously removed labels stayed removed.
- Reservation and payment forms used the same current date as the dashboard.
- Initial sample data included arrivals on the current hotel date.
- A fresh browser opened the dashboard directly without a redirect or account setup.
- Sign-in/sign-out controls were absent, and removed account endpoints returned HTTP 404.
- The new database contained no staff account table.
- A customer POST without an anti-forgery token was rejected with HTTP 400.
- Activity records used the `Front desk (demo)` label.
- Dashboard, activity, guide, reservation list/calendar/forms/details, customers, rooms, billing, search and static assets returned successful responses.
- Invoice and receipt print views rendered successfully.
- Reservation, invoice and transaction CSV exports returned data.
- Real form submissions created a customer, room and reservation.
- A conflicting booking returned a visible validation error.
- A payment generated a receipt; a settled guest checked out and the room moved to Cleaning.
- A separate paid reservation was cancelled; a linked refund generated its own receipt.

HTTP checks verify server rendering and behaviour. They are not a browser screenshot or cross-browser visual test. Windows/macOS execution, public hosting and production load testing were not performed in this environment.
