# Architecture and database design

The application follows the MVC pattern: a controller receives an HTTP request, binds an explicit form model, asks `HotelService` to validate and save an operation, and returns a Razor view or a redirect. Views display data; financial calculations live in `BillingRules`.

## Data relationships

```mermaid
erDiagram
    Customer ||--o{ Reservation : books
    Room ||--o{ Reservation : hosts
    Reservation ||--|| Invoice : generates
    Customer ||--o{ Invoice : receives
    Invoice ||--o{ PaymentEntry : records
    Invoice ||--o{ InvoiceAdjustment : contains
    Invoice ||--o{ InvoiceEvent : logs
    PaymentEntry o|--o{ PaymentEntry : original_payment
```

`ActivityEntry` records a description, actor and UTC timestamp for hotel operations, separately from the invoice ledger. With sign-in removed, new actions use the actor `Front desk (demo)`; there is no staff account entity. Entity definitions and database indexes are in `Models/Entities.cs` and `Data/HotelDbContext.cs`.

| Entity | Important values |
| --- | --- |
| Customer | Unique normalised email, VIP flag, active flag, edit version |
| Room | Unique room number, type, floor, capacity, nightly rate in sen, operational status, active flag |
| Reservation | Guest, room, arrival/departure dates, guest count, saved rate, status, edit version |
| Invoice | One per reservation, room description and pricing snapshot, due date, cancellation flag |
| InvoiceAdjustment | Signed amount: positive charge or negative discount; description and date |
| PaymentEntry | Positive amount, Payment or Refund kind, method, reference, date, request ID and optional original payment |
| InvoiceEvent | Append-only narrative of invoice changes |

Foreign keys use restrictive delete behaviour. The application exposes no hard-delete actions. Database checks reject nonpositive payment amounts, invalid reservation date order and invalid room pricing/capacity.

## Reservation lifecycle

```mermaid
stateDiagram-v2
    [*] --> Confirmed : Save booking and invoice
    Confirmed --> CheckedIn : Arrival date and ready room
    Confirmed --> Cancelled : Full invoice credit
    CheckedIn --> CheckedOut : Settle balance and refunds
    CheckedOut --> [*]
    Cancelled --> [*]
```

Cancellation changes status and credits the bill; it does not erase the reservation. A paid cancellation produces a refund due until staff record a linked refund. Only a confirmed reservation can be edited or cancelled.

Rooms use an independent operational status: Ready, Cleaning or Maintenance. Occupied is derived from a CheckedIn reservation. Check-out marks the room Cleaning. A room cannot enter maintenance while it has confirmed reservations, and occupied rooms cannot have their operational status changed through the interface. An inactive room is excluded from new bookings.

## Availability and concurrency

A booking uses a half-open date range: `[CheckIn, CheckOut)`. Two stays overlap when:

```csharp
existing.CheckIn < requested.CheckOut && existing.CheckOut > requested.CheckIn
```

A guest can therefore arrive on another reservation's departure date. Confirmed and CheckedIn reservations block inventory. Cancelled and CheckedOut records remain in history but no longer block future use. Check-in separately checks that a previous in-house guest has actually checked out, and that housekeeping has prepared the room.

Every service mutation opens a SQL Server serializable transaction and takes an exclusive, transaction-owned application lock before checking availability or balances. Competing front-desk updates recheck committed data after gaining the lock. A concurrency test submits six overlapping bookings and expects one booking and one invoice.

Customer, room, reservation and invoice records have GUID edit versions. Edit forms submit their version; a stale record is rejected rather than silently overwriting a newer edit. Payments also have a unique request ID. Repeating an identical submission returns the existing transaction; reusing that ID with different values is rejected.

## Financial integrity

Amounts use integer sen in storage and decimal input in forms. Floating point is not used for financial totals. All balance/refund totals are derived from invoice snapshots, adjustments and transaction records.

- Room rate changes apply to new bookings. Existing bookings keep their rate when the selected room is unchanged.
- Booking edits update the associated invoice and record the previous room/rate in its history. Changing the guest is blocked once a payment or refund exists.
- Refunds reference an actual PaymentEntry on the same invoice and cannot exceed either the remaining original payment or current invoice credit.
- Payments/refunds are recorded with an explicit method and date. Imported sample paid flags retain unknown metadata rather than inventing it.
- Ledger entries are not edited or deleted. Corrections to charges/discounts are new adjustments; financial refunds are new linked transactions.
- The dashboard's room-revenue chart uses non-cancelled room charges allocated by night. It is **booked revenue**, not cash received. Billing's Net received is a separate metric based on recorded transactions.

## Request security

All hotel routes open directly, with no sign-in, account setup or authentication cookie. This is a local mini-project configuration: anyone able to reach the app can use its functions. Every mutating MVC form still uses an anti-forgery token, and mutation endpoints use POST. These tokens protect form submissions; they do not identify or restrict users.

Views use Razor's normal output encoding for customer text. CSV exports quote fields and neutralise leading spreadsheet formula characters. The database and anti-forgery protection keys are in `App_Data`, outside the `wwwroot` static directory. The supplied local configuration is intended for a demonstration; see the README for hosting considerations.

## Deliberate mini-project boundaries

There is one hotel and no account or staff-permission module; multi-property screens are not included. A booking reserves one room. No external payment processor, online customer booking portal, automatic tax calculation, consumable stock management or email delivery is integrated. Cancellation uses a simple full-credit policy. The project uses `EnsureCreated` for initial database setup, not a migration history.
