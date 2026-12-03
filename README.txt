=========================
VIER HOTEL BOOKING SYSTEM
=========================

Version 1.1 · AMCS2194 Mini Project · ASP.NET Core MVC (.NET 10) · Windows / localhost and Microsoft
Azure

VIER is a web application for a fictional luxury hotel in Kota Kinabalu, Sabah. Guests can book
rooms online, add extras (dining, transport, experiences), check in and out online, order services
during their stay and follow them live. All guest pages sit under one row of tabs (My bookings · My
Stay · Order a service · Report a problem · Stay info) that switch without reloading the page. Hotel
staff manage rooms, cleaning, repairs, services and sales from a separate staff area.

This README explains how to install, set up and run the system on another computer, which accounts
to log in with, and how to test each module.

HIGHLIGHTS
----------

- Online booking in 5 steps: dates → rooms → extras → details & payment → confirmation, with a live
  total and room photos.
- Live Service Tracker (unique feature): guests order dining, transport and experiences and watch
  each order move from Confirmed to Completed, updated every 15 seconds.
- Online check-in and check-out: "Your room is ready" notices, room numbers shown only after
  check-in, automatic 11:00 am check-out.
- One guest area with tabs: My bookings · My Stay · Order a service · Report a problem · Stay info,
  switching without reloading the page.
- Smart room handling: rooms under repair or taken out of use move their guests to another free room
  (or a free upgrade) before arrival.
- Hotel notices: when the hotel turns a service or room type off, guests are refunded and told, and
  told again when it is back.
- Staff boards: cleaning, maintenance and service boards with automatic task assignment, late-task
  priority and full history.
- Sales Report: room and service sales, refunds, cancellations and no-shows by day, week or month,
  with Print and CSV.
- English, Bahasa Melayu and 中文, currency display, and a dark mode.

1. PROJECT INFORMATION
----------------------

  Team               Elnathan Chong Jing Cheng [Student ID] · Lee [Full name, Student ID] ·
                     Jefferson Ng Tzi Sheng [Student ID]
  GitHub repository  https://github.com/elnathanchong-sys/VIER
  Live website       https://vier-hotel-agenfjduffcbhbef.japanwest-01.azurewebsites.net
  Version tested     [Date of test] on [Windows 10/11], Visual Studio [version], .NET [version]

Modules in this version
~~~~~~~~~~~~~~~~~~~~~~~

  Module                            Developer                  Main pages
  --------------------------------  -------------------------  ---------------------------------
  Booking & Reservation (guest      Elnathan Chong Jing Cheng  Reserve (5-step booking), My
  side)                                                        bookings (Now / Upcoming / Past /
                                                               Cancelled), booking details,
                                                               online check-in / check-out,
                                                               cancel, invoice, guest tabs,
                                                               hotel notices
  Room & Inventory                  Elnathan Chong Jing Cheng  Admin: Room Types, Rooms (turning
                                                               a room or room type off moves or
                                                               cancels its bookings and tells
                                                               the guests)
  Additional Service Management     Elnathan Chong Jing Cheng  Services, Order a service (5-step
  (unique feature: Live Service                                bar), My Stay tracker (Service
  Tracker)                                                     orders / Problems), Service
                                                               Board, Services (admin), Sales
                                                               Report
  Housekeeping & Maintenance        Elnathan Chong Jing Cheng  Cleaning Board, Maintenance
                                                               Board, My Tasks, Report a
                                                               problem, Cleaning History, Staff
                                                               Workload
  User Management                   Lee                        Register, login and account pages
                                                               (in progress; this version signs
                                                               in through the test login page)
  Booking & Reservation (staff /    Jefferson Ng Tzi Sheng     Built as a separate project, to
  front desk)                                                  be merged; not part of this
                                                               version

2. SYSTEM REQUIREMENTS
----------------------

  Software / component  Requirement
  --------------------  ------------------------------------------------------------------------
  Operating system      Windows 10 or 11 (64-bit)
  Visual Studio         Visual Studio 2026 (Community is free) with the ASP.NET and web
                        development workload
  .NET SDK              .NET 10 SDK (installed with the workload above)
  Database              SQL Server Express LocalDB (installed with the workload above)
  Web browser           Chrome, Edge or Firefox (latest version)
  Git (optional)        Only needed to clone the repository

Internet access is needed the first time you build the project, so Visual Studio can download these
NuGet packages:

- Microsoft.EntityFrameworkCore, .SqlServer, .Design, .Tools (10.0.9)
- SkiaSharp 3.119.1 (resizes uploaded photos)
- X.PagedList 10.5.9
- System.Security.Cryptography.Pkcs 11.0.0

No API keys or other services are needed. Card payments are simulated: no real money is charged and
full card numbers are never saved.

3. FILES INCLUDED
-----------------

    VIER/                          <- repository / submission folder
    |-- VIER.slnx                  Visual Studio solution (open this)
    |-- README.md / README.txt     This guide
    |-- docs/images/               Screenshots shown at the top of README.md
    |-- Database/
    |   `-- vier-test-data.sql     Test and sample data (run after creating the tables)
    `-- VIER/                      The web project
        |-- Program.cs             Start-up settings
        |-- appsettings.json       Settings (demo clock on/off)
        |-- Controllers/           Page logic (one controller per area)
        |-- Models/                Database tables and form models
        |-- Views/                 Pages (.cshtml)
        |-- Migrations/            Creates the database tables
        |-- wwwroot/               CSS, JavaScript, fonts, images and uploaded photos
        |-- Demo/                  TEMPORARY demo clock for the presentation
        |-- BookingRules.cs, BookingLinks.cs, ServiceRules.cs, TaskDispatcher.cs, ...
        `-- VIER.csproj

The database file (VIER_DB.mdf) is not included. You create it in step 4.

4. INSTALLATION AND SETUP
-------------------------

Step 1: Install Visual Studio
~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
1. Download Visual Studio 2026 Community from https://visualstudio.microsoft.com/
2. In the installer, tick the ASP.NET and web development workload and click Install.
3. Restart the computer if asked.

Step 2: Get the project
~~~~~~~~~~~~~~~~~~~~~~~
- Submitted ZIP: extract it to a short path, for example C:\Projects\VIER.
- GitHub: open the repository, click Code → Download ZIP and extract it, or run git clone
  https://github.com/elnathanchong-sys/VIER.git.

Check that this file exists: C:\Projects\VIER\VIER\Program.cs

Step 3: Open and build
~~~~~~~~~~~~~~~~~~~~~~
1. Double-click VIER.slnx to open it in Visual Studio.
2. Click Build → Rebuild Solution. Visual Studio downloads the NuGet packages first.
3. Wait for "Rebuild succeeded" at the bottom of the window.

Step 4: Create the database
~~~~~~~~~~~~~~~~~~~~~~~~~~~
The project uses a LocalDB database file called VIER_DB.mdf inside the project folder. Entity
Framework creates it from the migrations.

1. Click Tools → NuGet Package Manager → Package Manager Console.
2. At the top of the console, check that Default project is VIER.
3. Type the following and press Enter:
   ```
   Update-Database
   ```
4. Wait for "Done." The file VIER\VIER_DB.mdf now exists, with all tables (empty). There are three
   migrations: VIER_DB, AddRoomsAndBookings and AddGuestNotices; Update-Database runs all of them.

Step 5: Load the test data
~~~~~~~~~~~~~~~~~~~~~~~~~~
1. Click View → SQL Server Object Explorer.
2. Expand SQL Server → (localdb)\MSSQLLocalDB → Databases.
3. Right-click VIER_DB (it may show the full file path) and choose New Query…
4. Open Database\vier-test-data.sql. Copy all of it into the query window and click Execute (green ▶
   or Ctrl+Shift+E).
5. The last result row shows how many records were added, for example 60 rooms, about 275
   reservations and about 180 users.

The script is safe to run again. It clears the bookings and work items, then adds fresh ones dated
from today, so the demo always starts "now".

Step 6: Run the website
~~~~~~~~~~~~~~~~~~~~~~~
1. Press F5, or click the green ▶ https button.
2. Your browser opens the home page, for example https://localhost:7038/. The port number may
   differ.
3. If the browser warns about the development certificate, choose Yes to trust it.

5. LOGGING IN
-------------

Open Sign In (top right) or go to /TestLogin/Login. Every test account uses the same password:

  Password: Password123

  Role                       Email                Name          Can do
  -------------------------  -------------------  ------------  --------------------------------
  Admin                      admin@vier.com       Admin         Everything: Room Types, Rooms,
                                                                Services, Homepage Banners,
                                                                Sales Report, all boards
  Manager                    manager@vier.com     Daniel Wong   Overview, Cleaning &
                                                                Maintenance, Staff Workload,
                                                                Sales Report, Cleaning History
                                                                (view only)
  Supervisor                 supervisor@vier.com  Farah Hassan  Cleaning Board, Maintenance
                                                                Board, Service Board
  Housekeeper                hk3@vier.com         Nurul Aina    My Tasks (cleans and deliveries)
  Technician                 tech1@vier.com       Ahmad Faiz    My Jobs (repairs)
  Guest (staying now)        guest@vier.com       Tan Wei Ming  Room 305, service orders, My
                                                                Stay tracker, check-out
  Guest (arrives today)      guest3@vier.com      Hafiz Rahman  Online check-in after 3:00 pm
                                                                when the room is ready
  Guest (booking in 5 days)  guest2@vier.com      Sarah Lee     2-room booking, cancel with full
                                                                refund

More staff accounts: supervisor2@, hk1@ – hk10@, tech1@ – tech3@ (all @vier.com). The database also
holds 29 walk-in guests (demo1@ – demo29@vier.com) and about 130 fictitious sample guests with 3
months of history. All accounts use the same password.

Test cards for the payment pages (any future expiry such as 12/28, any 3-digit CVV):

  Card number          Result
  -------------------  ---------------------------
  4242 4242 4242 4242  Visa, accepted
  5555 5555 5555 4444  MasterCard, accepted
  4242 4242 4242 4241  Refused (wrong check digit)

These are local test accounts only. Do not reuse these passwords on a real website.

6. TESTING THE SYSTEM
---------------------

Guest: book a stay (Booking & Reservation)
~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
1. Click Reserve (top right). Booking needs a guest account, so you are asked to sign in first: use
   guest2@vier.com. Staff accounts are told to use a guest account.
2. Pick a check-in and a check-out date on the calendar (the chosen dates show as e.g. Wed 20 Jan
   2027), then Find rooms.
3. Choose adults and children, then Reserve a room. Use Add another room to book a second one, and
   Edit or Remove rooms. Messages appear above the total bar, so Continue is never covered.
4. Continue to Enhance your stay and add an extra. Each extra starts on its first free time in the
   stay, e.g. Breakfast buffet starts at 7:00 am the morning after a 3:00 pm check-in.
5. Continue and pay with card 4242 4242 4242 4242.
6. The confirmation shows a booking code BK-YYMMDD-###. Click Print invoice.
7. Open My bookings. It opens on Now when you are staying, otherwise on Upcoming. The new booking
   shows the room type only: room numbers are given at check-in.
8. Open the booking and Cancel booking. The refund amount is shown first.

Guest: check in and out
~~~~~~~~~~~~~~~~~~~~~~~
1. Sign in as guest3@vier.com → My bookings → the booking arriving today.
2. Before 3:00 pm, or while the room is being cleaned, the page explains why check-in is not open
   yet.
3. Sign in as hk3@vier.com → My Tasks → press Done on room 107's checkout clean.
4. As guest3, a red number on the My bookings tab and "Your room is ready" appear. Click Check in
   online → confirm. The room number is now shown.
5. Click Check out → confirm. The room turns Cleaning and a new checkout clean appears for the
   housekeepers.

Guest: the guest tabs
~~~~~~~~~~~~~~~~~~~~~
1. Sign in as guest@vier.com and open My bookings. The tabs My bookings · My Stay · Order a service
   · Report a problem · Stay info switch without reloading the page. The address bar changes, so
   Back, Forward and refresh still work. The account menu lists the same pages in the same order.
2. A red number on a tab means something new: on My bookings for rooms (Your room is ready, a
   booking the hotel cancelled, a room type that is back), on My Stay for services and problems. Got
   it hides a notice.

Guest: order a service (Live Service Tracker)
~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
1. As guest@vier.com, open My bookings and click Add services on a booking (or Order a service). The
   order goes to that booking; the dropdown shows Staying now and Upcoming bookings separately.
2. The step bar shows 1 Service · 2 Booking & time · 3 How many · 4 Payment · 5 Confirmation. Choose
   a service. The form opens on the first free time for that booking; choosing another booking jumps
   to that stay's first free time.
3. Use Continue and Back (no reload). Continue checks the boxes of the step first. Click a finished
   step on the bar to go back to it. Pay on step 4.
4. The receipt is step 5. The buttons under it go to My bookings or My Stay.
5. Open My Stay. Choose Service orders or Problems at the top of the tracker. The order moves live
   through Confirmed → Preparing → On the way → Completed (the list refreshes every 15 seconds).
6. Try Change time and Cancel (refund rules depend on the service).
7. Use Report a problem to send a repair request for the room. You are taken to My Stay → Problems
   to follow it.

Staff: housekeeping and maintenance
~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
1. Sign in as supervisor@vier.com. Cleaning Board: assign, re-assign or cancel tasks. Late tasks are
   raised to High priority. After a button press the board stays at the same scroll position (on
   every staff board).
2. Maintenance Board: Log request for a room. The room turns Maintenance, and guests due to arrive
   in it are moved to another free room.
3. Sign in as hk3@vier.com / tech1@vier.com and use Start and Done on your tasks.
4. As manager@vier.com, view the Overview, Cleaning History and Staff Workload.

Admin: rooms, services and sales (Room & Inventory, Additional Services)
~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
1. Sign in as admin@vier.com.
2. Room Types: add or edit a type (price, capacity, photo and 3 feature blocks), or deactivate it.
3. Rooms: add a room or edit its type and notes. You see the status and upcoming bookings per room.
4. Services: add, edit, deactivate a service and change its limits and opening hours.
5. Turning things off and on. Every Deactivate button first asks Are you sure? and says what will
   happen:
   - Service off: orders that have not started are cancelled with a full refund, and each guest gets
     a notice on My Stay. Orders already in progress carry on.
   - Room off: only blocked while a guest is staying in it. Upcoming bookings move to another free
     room of the same type, or a free upgrade. If no room is free, the booking is cancelled with a
     full refund (room and extras) and the guest gets a notice on My bookings.
   - Room type off: bookings that have not checked in are cancelled with a full refund (room and
     extras), and the guests get a notice on My bookings. Guests staying now are not affected.
   - Back on: only the guests it was cancelled for get a green "… is back" notice with an Order it /
     Book a room button. For a service, only guests who still have a stay are told.
   - To test: deactivate Island tour or Family Suite, sign in as the guest who had it, and check the
     notice and the red number on the tab. Then activate it again.
6. Sales Report: choose a period. It shows room and service sales, refunds, breakdowns,
   cancellations and no-shows, with Print and CSV download.

Things to check everywhere
~~~~~~~~~~~~~~~~~~~~~~~~~~
- Form validation: empty fields, wrong dates, too many guests, invalid cards.
- Language menu: English / Bahasa Melayu / 中文. Currency menu. Dark mode (moon icon).
- Staff lists show 10 rows per page.
- Guest pages are blocked for staff and the other way round (Access Denied page).

Demo clock (TEMPORARY, for the presentation)
~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
The clock button in the bottom corner moves the hotel time. Drag the ring, pick a day, or type a
time, then Set time. Use it to show 3:00 pm check-in or the automatic 11:00 am check-out without
waiting. Back to real time resets it. To remove the feature, delete the VIER\Demo folder.

7. COMMON PROBLEMS AND SOLUTIONS
--------------------------------

  Problem                                         Solution
  ----------------------------------------------  ----------------------------------------------
  Build fails with missing packages               Check the internet connection, then Tools →
                                                  NuGet Package Manager → Package Manager
                                                  Settings → Clear All NuGet Cache(s) and
                                                  rebuild.
  Update-Database is not recognised               The Default project in the Package Manager
                                                  Console must be VIER. Rebuild once, then try
                                                  again.
  "Cannot attach the file … VIER_DB.mdf" or       An old database with the same name is
  "Database 'VIER_DB' already exists"             registered in LocalDB. In SQL Server Object
                                                  Explorer, delete the old VIER_DB (tick Close
                                                  existing connections), then run Update-
                                                  Database again.
  "Invalid object name …" when running the SQL    The tables do not exist yet. Run Update-
  script                                          Database (step 4) first, and make sure the
                                                  query window is connected to VIER_DB.
  Login fails                                     Run vier-test-data.sql again and use the
                                                  password Password123.
  Pages show no bookings or orders                Run vier-test-data.sql again. The data is
                                                  dated from the day you run it.
  Room photos missing                             Photos are in VIER\wwwroot\uploads. Re-upload
                                                  them on the admin Room Types / Services pages
                                                  if the folder is empty.
  Browser shows a certificate warning             Trust the ASP.NET Core development certificate
                                                  when Visual Studio asks, or click Advanced →
                                                  Continue.
  Port already in use                             Close other running copies of the project, or
                                                  change the port in
                                                  Properties\launchSettings.json.
  "A view component named 'GuestNotices' could    The VIER\ViewComponents folder is missing.
  not be found"                                   Copy it from the submitted files (it holds
                                                  GuestNoticesViewComponent.cs), then rebuild.
  "Invalid object name 'GuestNotices'"            The newest migration has not been applied. Run
                                                  Update-Database again.
  Code or page changes don't show, but style      Styles load straight away; .cs and .cshtml
  changes do                                      changes need a restart. Press Stop, then Build
                                                  → Rebuild Solution and run again.

8. CLOSING, RESTARTING AND RESETTING
------------------------------------
- Stop: close the browser and press Stop (red square) in Visual Studio.
- Restart: open VIER.slnx and press F5. The automatic jobs (11:00 am check-out, no-shows, room
  moves) run once at start and then every 5 minutes.
- Reset the demo data: run Database\vier-test-data.sql again (step 5). This deletes all bookings,
  orders, cleaning and repair records, then adds fresh ones dated from today.

9. ONLINE VERSION (MICROSOFT AZURE)
-----------------------------------
The live version runs on Azure App Service with an Azure SQL database. The connection string named
DB is set in the Azure portal, never in the code or on GitHub. Uploaded photos are published
together with the code from wwwroot\uploads.

To publish an update: right-click the VIER project → Publish → Publish. Keep "Remove additional
files at destination" unticked so uploaded photos stay on the server.

Database changes are applied separately. Create a SQL script in the Package Manager Console, for
example for the guest notices table:

    Script-Migration -From AddRoomsAndBookings -To AddGuestNotices -Idempotent

Then open the Azure SQL database in the Azure portal → Query editor, sign in, paste the script and
click Run. -Idempotent makes the script safe to run twice. The connection string is never typed into
the code.

10. KNOWN LIMITATIONS
---------------------
- Card payments are simulated. There is no real payment gateway, and only the card type and last 4
  digits are stored.
- No emails or SMS are sent (booking confirmations are shown on screen and on the invoice).
- Login uses the test login page until the User Management module is finished.
- The staff front-desk module (walk-in bookings, check-in at the desk, billing) is developed
  separately and will be merged later.
- The demo clock is for presentations only and must be removed (delete VIER\Demo) before real use.

