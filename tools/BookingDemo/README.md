# Manage Booking demo for a second PC

Use this optional tool on a Windows development PC where VIER already works with SQL Server LocalDB. It runs separately from the website. It does not create a database, apply migrations, start background jobs or send payments.

## Load the sample once

1. Use the VIER checkout containing this folder. If you received a ZIP, extract it beside `VIER.slnx` so the project is at `tools/BookingDemo/BookingDemo.csproj`.
2. Stop the website. Open PowerShell in the folder containing `VIER.slnx`. Use the same Windows account as Visual Studio, with a .NET SDK that supports .NET 10.
3. Preview the target and counts.

   ```powershell
   dotnet run --project .\tools\BookingDemo -- --preview
   ```

4. Check the displayed database matches the local development database you use for VIER. If it does, run the import.

   ```powershell
   dotnet run --project .\tools\BookingDemo -- --apply
   ```

5. Start VIER and sign in with your existing admin account. Open **Support → Manage Booking → Customers**. Search for **Nadia Lim**, then check **Reservations**, **Payment & billing**, **Rooms & inventory**, and **Activity**.

## What the demo adds

- 13 fictional guest profiles with randomly generated, hashed passwords. Use your existing admin login. These profiles are not test credentials.
- 3 room types and 18 rooms across three floors.
- 19 reservations and matching invoices, 17 simulated payment or refund entries, discounts, charges and activity history.

The dates are relative to the first import on this PC. Repeating the command leaves the original dates and any edits intact. Existing customers count toward the total displayed by VIER, so two unrelated guests plus the demo will give you 15 profiles. The previous standalone Nadia Lim sample can be reused if unchanged and without reservations.

## Update phone numbers on an earlier import

New profiles include international sample numbers. Treat them as display data only. They may correspond to real subscribers. Do not call or text them.

If the demo was already imported or you reused the original Nadia Lim profile, stop VIER and preview the matching placeholders in PowerShell.

```powershell
dotnet run --project .\tools\BookingDemo -- --preview-phones
```

Check the local database and the count, then run the following command to replace the old numbers.

```powershell
dotnet run --project .\tools\BookingDemo -- --update-phones
```

This separate command changes only the phone and concurrency version of each matching demo guest. It requires the original email, name, country, notes and exact numbered placeholder. It skips edited numbers and adds no records. Run the preview again to confirm zero remaining matches.

## What stays unchanged

The import only adds data and runs as one transaction. It recognizes the original full demo by its activity records. A conflicting guest address stops the import. Existing rooms, room types and room numbers used in service or task records are preserved by assigning different names or numbers to new samples when needed.

Rooms, availability and guest records are shared by other modules using the same local database. VIER's normal background jobs can process demo stays when you start the site. No data is copied to GitHub, Azure or another PC automatically.

## Connection checks

The tool reads the project's development settings, user secrets and environment variables. It accepts only Windows authentication with `(localdb)\MSSQLLocalDB` and `VIER_DB` or `VIER_DB_Local`. If there is no configured connection, it checks for the project's existing `VIER_DB.mdf`. A remote server or missing database is a reason to stop and check the local setup. Keep connection strings and database files out of Git.

Running without arguments also previews the import. If you see “already present”, no further import is needed. If the app still looks empty, compare the preview's database with the one used by your running development profile, check your admin role, and clear any filters.
