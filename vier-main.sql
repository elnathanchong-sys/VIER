-- =====================================================================
-- VIER: EVERYTHING IN ONE FILE (new database + tables + test data + photos)
-- For a fresh clone on your own PC (LocalDB). Do NOT run this on Azure.
--
-- 1) Change @folder below to the project folder (the one with Program.cs and VIER.csproj).
-- 2) Visual Studio -> View -> SQL Server Object Explorer -> (localdb)\MSSQLLocalDB
--    -> right-click "Databases" -> New Query... (it opens on "master").
-- 3) Paste this whole file and Execute (Ctrl+Shift+E). Takes a few seconds.
-- 4) Press F5. No Update-Database needed.
-- Running it again deletes the local VIER_DB and builds it fresh.
-- If it says the file already exists: close Visual Studio's app (Stop), delete VIER_DB.mdf and
-- VIER_DB_log.ldf from the project folder, and run it again.
-- =====================================================================
USE master;
GO

DECLARE @folder NVARCHAR(400) = N'C:\Users\elnat\source\repos\VIER\VIER';   -- <== CHANGE ME if needed

-- remove an old VIER_DB (also the "Cannot attach the file" leftover)
IF DB_ID(N'VIER_DB') IS NOT NULL
BEGIN
    BEGIN TRY
        ALTER DATABASE [VIER_DB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    END TRY
    BEGIN CATCH
    END CATCH
    DROP DATABASE [VIER_DB];
END

DECLARE @sql NVARCHAR(MAX) = N'CREATE DATABASE [VIER_DB] ON PRIMARY (NAME = N''VIER_DB'', FILENAME = N''' + @folder + N'\VIER_DB.mdf'') '
                           + N'LOG ON (NAME = N''VIER_DB_log'', FILENAME = N''' + @folder + N'\VIER_DB_log.ldf'');';
EXEC (@sql);
GO

USE [VIER_DB];
GO

-- ---------------------------------------------------------------
-- TABLES (same as the 3 migrations VIER_DB, AddRoomsAndBookings, AddGuestNotices)
-- ---------------------------------------------------------------
CREATE TABLE [Activity] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [Actor] nvarchar(120) NOT NULL,
    [Detail] nvarchar(500) NOT NULL,
    [RecordedAtUtc] datetime2 NOT NULL,
    [Title] nvarchar(80) NOT NULL,
    CONSTRAINT [PK_Activity] PRIMARY KEY ([Id])
);

CREATE TABLE [Banner] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [ImageFile] nvarchar(100) NOT NULL,
    [IsShown] bit NOT NULL,
    [SortOrder] int NOT NULL,
    [Subtitle] nvarchar(120) NULL,
    [Title] nvarchar(60) NOT NULL,
    [UploadedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Banner] PRIMARY KEY ([Id])
);

CREATE TABLE [GuestNotices] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [About] nvarchar(20) NOT NULL,
    [AboutId] int NOT NULL,
    [Codes] nvarchar(200) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [Dates] nvarchar(60) NULL,
    [GuestEmail] nvarchar(100) NOT NULL,
    [Kind] nvarchar(20) NOT NULL,
    [Link] nvarchar(200) NULL,
    [Name] nvarchar(100) NOT NULL,
    [Refund] decimal(10,2) NOT NULL,
    [Seen] bit NOT NULL,
    CONSTRAINT [PK_GuestNotices] PRIMARY KEY ([Id])
);

CREATE TABLE [HousekeepingTask] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [AssignedAt] datetime2 NULL,
    [AssignedToEmail] nvarchar(100) NULL,
    [CancelReason] nvarchar(200) NULL,
    [CancelledAt] datetime2 NULL,
    [CompletedAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    [Notes] nvarchar(200) NULL,
    [Priority] nvarchar(10) NOT NULL,
    [RaisedAt] datetime2 NULL,
    [ReadyBy] datetime2 NOT NULL,
    [RoomNumber] nvarchar(6) NOT NULL,
    [RowVersion] rowversion NOT NULL,
    [ServiceOrderId] int NULL,
    [StartedAt] datetime2 NULL,
    [Status] nvarchar(15) NOT NULL,
    [TaskType] nvarchar(20) NOT NULL,
    CONSTRAINT [PK_HousekeepingTask] PRIMARY KEY ([Id])
);

CREATE TABLE [Invoices] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [CheckIn] date NOT NULL,
    [CheckOut] date NOT NULL,
    [CustomerEmail] nvarchar(100) NOT NULL,
    [DueOn] date NOT NULL,
    [IsCancelled] bit NOT NULL,
    [IssuedOn] date NOT NULL,
    [NightlyRateCents] bigint NOT NULL,
    [Nights] int NOT NULL,
    [ReservationId] int NOT NULL,
    [RoomDescription] nvarchar(120) NOT NULL,
    [Version] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_Invoices] PRIMARY KEY ([Id])
);

CREATE TABLE [Adjustments] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [AmountCents] bigint NOT NULL,
    [Description] nvarchar(120) NOT NULL,
    [InvoiceId] int NOT NULL,
    [RecordedOn] date NOT NULL,
    CONSTRAINT [PK_Adjustments] PRIMARY KEY ([Id])
);

CREATE TABLE [InvoiceEvents] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [Description] nvarchar(1500) NOT NULL,
    [InvoiceId] int NOT NULL,
    [RecordedOn] date NOT NULL,
    CONSTRAINT [PK_InvoiceEvents] PRIMARY KEY ([Id])
);

CREATE TABLE [MaintenanceRequest] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [AssignedAt] datetime2 NULL,
    [AssignedToEmail] nvarchar(100) NULL,
    [BookingRef] nvarchar(20) NULL,
    [CancelReason] nvarchar(200) NULL,
    [CancelSeen] bit NOT NULL,
    [CancelledAt] datetime2 NULL,
    [Category] nvarchar(20) NOT NULL,
    [CompletedAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    [Description] nvarchar(500) NOT NULL,
    [FixNote] nvarchar(500) NULL,
    [Priority] nvarchar(10) NOT NULL,
    [RaisedAt] datetime2 NULL,
    [ReadyBy] datetime2 NOT NULL,
    [ReportedByEmail] nvarchar(100) NULL,
    [RoomNumber] nvarchar(6) NOT NULL,
    [RowVersion] rowversion NOT NULL,
    [StartedAt] datetime2 NULL,
    [Status] nvarchar(15) NOT NULL,
    [TicketNo] nvarchar(13) NOT NULL,
    CONSTRAINT [PK_MaintenanceRequest] PRIMARY KEY ([Id])
);

CREATE TABLE [Transactions] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [AmountCents] bigint NOT NULL,
    [InvoiceId] int NOT NULL,
    [IsImported] bit NOT NULL,
    [Kind] int NOT NULL,
    [Method] int NOT NULL,
    [Notes] nvarchar(500) NOT NULL,
    [OriginalPaymentId] int NULL,
    [RecordedOn] date NULL,
    [Reference] nvarchar(80) NOT NULL,
    [RequestId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_Transactions] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Payment_Amount] CHECK (AmountCents > 0)
);

CREATE TABLE [Reservations] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [ActualCheckOut] date NULL,
    [BookingRef] nvarchar(13) NULL,
    [Channel] nvarchar(40) NOT NULL,
    [CheckIn] date NOT NULL,
    [CheckOut] date NOT NULL,
    [CheckedInAt] datetime2 NULL,
    [Children] int NOT NULL,
    [CreatedOn] date NOT NULL,
    [CustomerEmail] nvarchar(100) NOT NULL,
    [Guests] int NOT NULL,
    [NightlyRateCents] bigint NOT NULL,
    [Notes] nvarchar(1000) NOT NULL,
    [ReadySeen] bit NOT NULL,
    [RoomId] int NOT NULL,
    [Status] int NOT NULL,
    [Version] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_Reservations] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Reservation_Dates] CHECK (CheckOut > CheckIn AND Guests > 0 AND Children >= 0 AND Children < Guests)
);

CREATE TABLE [Rooms] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [Floor] int NOT NULL,
    [IsActive] bit NOT NULL,
    [Notes] nvarchar(200) NULL,
    [Number] nvarchar(12) NOT NULL,
    [OperationalStatus] int NOT NULL,
    [RoomTypeId] int NOT NULL,
    [Version] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_Rooms] PRIMARY KEY ([Id])
);

CREATE TABLE [RoomTypes] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [Amenities] nvarchar(300) NULL,
    [Capacity] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [Description] nvarchar(500) NOT NULL,
    [ImagePath] nvarchar(200) NULL,
    [IsActive] bit NOT NULL,
    [Name] nvarchar(40) NOT NULL,
    [NightlyRateCents] bigint NOT NULL,
    [Version] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_RoomTypes] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_RoomType_Rate] CHECK (NightlyRateCents > 0 AND Capacity > 0)
);

CREATE TABLE [RoomTypeFeatures] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [ImagePath] nvarchar(200) NULL,
    [RoomTypeId] int NOT NULL,
    [SortOrder] int NOT NULL,
    [Text] nvarchar(300) NOT NULL,
    [Title] nvarchar(60) NOT NULL,
    CONSTRAINT [PK_RoomTypeFeatures] PRIMARY KEY ([Id])
);

CREATE TABLE [Service] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [Category] nvarchar(20) NOT NULL,
    [ChargeUnit] nvarchar(25) NOT NULL,
    [ClosesAt] time NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CutOffHours] int NOT NULL,
    [Description] nvarchar(300) NULL,
    [HandledBy] nvarchar(15) NOT NULL,
    [ImagePath] nvarchar(200) NULL,
    [IsActive] bit NOT NULL,
    [IsRefundable] bit NOT NULL,
    [IsTracked] bit NOT NULL,
    [LimitType] nvarchar(10) NOT NULL,
    [LimitValue] int NULL,
    [MaxPerOrder] int NOT NULL,
    [Name] nvarchar(60) NOT NULL,
    [OpensAt] time NULL,
    [Price] decimal(8,2) NOT NULL,
    [StandardMinutes] int NOT NULL,
    CONSTRAINT [PK_Service] PRIMARY KEY ([Id])
);

CREATE TABLE [ServiceOrder] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [BookingRef] nvarchar(20) NOT NULL,
    [CancelReason] nvarchar(200) NULL,
    [CancelSeen] bit NOT NULL,
    [CancelledAt] datetime2 NULL,
    [CancelledByEmail] nvarchar(100) NULL,
    [CardLast4] char(4) NOT NULL,
    [CardType] nvarchar(10) NOT NULL,
    [CompletedAt] datetime2 NULL,
    [Days] int NOT NULL,
    [GuestEmail] nvarchar(100) NOT NULL,
    [Note] nvarchar(200) NULL,
    [OnTheWayAt] datetime2 NULL,
    [OrderNo] nvarchar(13) NOT NULL,
    [PaidAt] datetime2 NOT NULL,
    [Quantity] int NOT NULL,
    [RefundAmount] decimal(10,2) NULL,
    [RefundedAt] datetime2 NULL,
    [ReservationId] int NULL,
    [RoomNumber] nvarchar(6) NOT NULL,
    [RowVersion] rowversion NOT NULL,
    [ServiceId] int NOT NULL,
    [ServiceTime] datetime2 NOT NULL,
    [StartedAt] datetime2 NULL,
    [Status] nvarchar(15) NOT NULL,
    [TotalPaid] decimal(10,2) NOT NULL,
    [UnitPrice] decimal(8,2) NOT NULL,
    CONSTRAINT [PK_ServiceOrder] PRIMARY KEY ([Id])
);

CREATE TABLE [User] (
    [Email] nvarchar(100) NOT NULL,
    [Discriminator] nvarchar(13) NOT NULL,
    [HashedPassword] nvarchar(100) NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Phone] nvarchar(20) NOT NULL,
    [Country] nvarchar(60) NULL,
    [IsActive] bit NULL,
    [IsVip] bit NULL,
    [Notes] nvarchar(1000) NULL,
    [Version] uniqueidentifier NULL,
    CONSTRAINT [PK_User] PRIMARY KEY ([Email])
);

ALTER TABLE [GuestNotices] ADD CONSTRAINT [FK_GuestNotices_User_GuestEmail] FOREIGN KEY ([GuestEmail]) REFERENCES [User] ([Email]) ON DELETE CASCADE;

ALTER TABLE [HousekeepingTask] ADD CONSTRAINT [FK_HousekeepingTask_User_AssignedToEmail] FOREIGN KEY ([AssignedToEmail]) REFERENCES [User] ([Email]) ON DELETE NO ACTION;

ALTER TABLE [HousekeepingTask] ADD CONSTRAINT [FK_HousekeepingTask_ServiceOrder_ServiceOrderId] FOREIGN KEY ([ServiceOrderId]) REFERENCES [ServiceOrder] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [Invoices] ADD CONSTRAINT [FK_Invoices_User_CustomerEmail] FOREIGN KEY ([CustomerEmail]) REFERENCES [User] ([Email]) ON DELETE NO ACTION;

ALTER TABLE [Invoices] ADD CONSTRAINT [FK_Invoices_Reservations_ReservationId] FOREIGN KEY ([ReservationId]) REFERENCES [Reservations] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [Adjustments] ADD CONSTRAINT [FK_Adjustments_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [InvoiceEvents] ADD CONSTRAINT [FK_InvoiceEvents_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [MaintenanceRequest] ADD CONSTRAINT [FK_MaintenanceRequest_User_AssignedToEmail] FOREIGN KEY ([AssignedToEmail]) REFERENCES [User] ([Email]) ON DELETE NO ACTION;

ALTER TABLE [MaintenanceRequest] ADD CONSTRAINT [FK_MaintenanceRequest_User_ReportedByEmail] FOREIGN KEY ([ReportedByEmail]) REFERENCES [User] ([Email]) ON DELETE NO ACTION;

ALTER TABLE [Transactions] ADD CONSTRAINT [FK_Transactions_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [Transactions] ADD CONSTRAINT [FK_Transactions_Transactions_OriginalPaymentId] FOREIGN KEY ([OriginalPaymentId]) REFERENCES [Transactions] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [Reservations] ADD CONSTRAINT [FK_Reservations_User_CustomerEmail] FOREIGN KEY ([CustomerEmail]) REFERENCES [User] ([Email]) ON DELETE NO ACTION;

ALTER TABLE [Reservations] ADD CONSTRAINT [FK_Reservations_Rooms_RoomId] FOREIGN KEY ([RoomId]) REFERENCES [Rooms] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [Rooms] ADD CONSTRAINT [FK_Rooms_RoomTypes_RoomTypeId] FOREIGN KEY ([RoomTypeId]) REFERENCES [RoomTypes] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [RoomTypeFeatures] ADD CONSTRAINT [FK_RoomTypeFeatures_RoomTypes_RoomTypeId] FOREIGN KEY ([RoomTypeId]) REFERENCES [RoomTypes] ([Id]) ON DELETE CASCADE;

ALTER TABLE [ServiceOrder] ADD CONSTRAINT [FK_ServiceOrder_User_CancelledByEmail] FOREIGN KEY ([CancelledByEmail]) REFERENCES [User] ([Email]) ON DELETE NO ACTION;

ALTER TABLE [ServiceOrder] ADD CONSTRAINT [FK_ServiceOrder_User_GuestEmail] FOREIGN KEY ([GuestEmail]) REFERENCES [User] ([Email]) ON DELETE CASCADE;

ALTER TABLE [ServiceOrder] ADD CONSTRAINT [FK_ServiceOrder_Reservations_ReservationId] FOREIGN KEY ([ReservationId]) REFERENCES [Reservations] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [ServiceOrder] ADD CONSTRAINT [FK_ServiceOrder_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Service] ([Id]) ON DELETE CASCADE;

CREATE INDEX [IX_GuestNotices_GuestEmail_Seen] ON [GuestNotices] ([GuestEmail], [Seen]);

CREATE INDEX [IX_HousekeepingTask_AssignedToEmail] ON [HousekeepingTask] ([AssignedToEmail]);

CREATE UNIQUE INDEX [IX_HousekeepingTask_ServiceOrderId] ON [HousekeepingTask] ([ServiceOrderId]) WHERE [ServiceOrderId] IS NOT NULL;

CREATE INDEX [IX_Invoices_CustomerEmail] ON [Invoices] ([CustomerEmail]);

CREATE UNIQUE INDEX [IX_Invoices_ReservationId] ON [Invoices] ([ReservationId]);

CREATE INDEX [IX_Adjustments_InvoiceId] ON [Adjustments] ([InvoiceId]);

CREATE INDEX [IX_InvoiceEvents_InvoiceId] ON [InvoiceEvents] ([InvoiceId]);

CREATE INDEX [IX_MaintenanceRequest_AssignedToEmail] ON [MaintenanceRequest] ([AssignedToEmail]);

CREATE INDEX [IX_MaintenanceRequest_ReportedByEmail] ON [MaintenanceRequest] ([ReportedByEmail]);

CREATE UNIQUE INDEX [IX_MaintenanceRequest_TicketNo] ON [MaintenanceRequest] ([TicketNo]);

CREATE INDEX [IX_Transactions_InvoiceId] ON [Transactions] ([InvoiceId]);

CREATE INDEX [IX_Transactions_OriginalPaymentId] ON [Transactions] ([OriginalPaymentId]);

CREATE UNIQUE INDEX [IX_Transactions_RequestId] ON [Transactions] ([RequestId]);

CREATE INDEX [IX_Reservations_BookingRef] ON [Reservations] ([BookingRef]);

CREATE INDEX [IX_Reservations_CustomerEmail] ON [Reservations] ([CustomerEmail]);

CREATE INDEX [IX_Reservations_RoomId_CheckIn_CheckOut] ON [Reservations] ([RoomId], [CheckIn], [CheckOut]);

CREATE UNIQUE INDEX [IX_Rooms_Number] ON [Rooms] ([Number]);

CREATE INDEX [IX_Rooms_RoomTypeId] ON [Rooms] ([RoomTypeId]);

CREATE UNIQUE INDEX [IX_RoomTypes_Name] ON [RoomTypes] ([Name]);

CREATE INDEX [IX_RoomTypeFeatures_RoomTypeId] ON [RoomTypeFeatures] ([RoomTypeId]);

CREATE UNIQUE INDEX [IX_Service_Name] ON [Service] ([Name]);

CREATE INDEX [IX_ServiceOrder_CancelledByEmail] ON [ServiceOrder] ([CancelledByEmail]);

CREATE INDEX [IX_ServiceOrder_GuestEmail] ON [ServiceOrder] ([GuestEmail]);

CREATE UNIQUE INDEX [IX_ServiceOrder_OrderNo] ON [ServiceOrder] ([OrderNo]);

CREATE INDEX [IX_ServiceOrder_ReservationId] ON [ServiceOrder] ([ReservationId]);

CREATE INDEX [IX_ServiceOrder_ServiceId] ON [ServiceOrder] ([ServiceId]);


-- EF migrations already applied (so Update-Database has nothing to do)
CREATE TABLE [__EFMigrationsHistory] (
    [MigrationId] nvarchar(150) NOT NULL,
    [ProductVersion] nvarchar(32) NOT NULL,
    CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
);
INSERT INTO [__EFMigrationsHistory] (MigrationId, ProductVersion) VALUES
    (N'20261126142908_VIER_DB', N'10.0.9'),
    (N'20261201161954_AddRoomsAndBookings', N'10.0.9'),
    (N'20261203132913_AddGuestNotices', N'10.0.9');
GO

SET XACT_ABORT ON;

DECLARE @hash NVARCHAR(100) = 'AQAAAAIAAYagAAAAENatEQBYvWsiHjZzJf9FM+Y5NzQ276iJT4RuqzmU1FmTwdXXTsWle6L2TFoINch0qQ==';
DECLARE @tz INT = 8;   -- Malaysia time (Azure SQL runs on UTC)
DECLARE @now DATETIME2 = DATEADD(HOUR, @tz, GETUTCDATE());
DECLARE @today DATE = CAST(@now AS DATE);
DECLARE @todayDt DATETIME2 = CAST(@today AS DATETIME2);
-- "now" rounded down to the half hour (service times are on :00 or :30)
DECLARE @slot DATETIME2 = DATEADD(MINUTE, (DATEDIFF(MINUTE, @todayDt, @now) / 30) * 30, @todayDt);
DECLARE @ymd NVARCHAR(6) = FORMAT(@now, 'yyMMdd');

BEGIN TRANSACTION;

-- ---------------------------------------------------------------
-- 1) clear old work and bookings (children first)
-- ---------------------------------------------------------------
DELETE FROM HousekeepingTask;
DELETE FROM MaintenanceRequest;
DELETE FROM ServiceOrder;
DELETE FROM InvoiceEvents;
DELETE FROM Transactions;
DELETE FROM Adjustments;
DELETE FROM Invoices;
DELETE FROM Reservations;
DELETE FROM Activity;
-- hotel notices to guests (the table exists after the AddGuestNotices migration)
IF OBJECT_ID('GuestNotices') IS NOT NULL DELETE FROM GuestNotices;

-- ---------------------------------------------------------------
-- 2) accounts (only added when missing)
-- ---------------------------------------------------------------
INSERT INTO [User] (Email, Name, HashedPassword, Phone, Discriminator)
SELECT v.Email, v.Name, @hash, v.Phone, v.Role
FROM (VALUES
    ('admin@vier.com',       'Admin',           '012-1000001', 'Admin'),
    ('manager@vier.com',     'Daniel Wong',     '012-1000002', 'Manager'),
    ('supervisor@vier.com',  'Farah Hassan',    '012-1000003', 'Supervisor'),
    ('supervisor2@vier.com', 'Catherine Chin',  '016-2290011', 'Supervisor'),
    ('hk1@vier.com',         'Mei Ling Tan',    '013-1100001', 'Housekeeper'),
    ('hk2@vier.com',         'Ravi Kumar',      '013-1100002', 'Housekeeper'),
    ('hk3@vier.com',         'Nurul Aina',      '013-1100003', 'Housekeeper'),
    ('hk4@vier.com',         'Siti Rahmah',     '013-4412233', 'Housekeeper'),
    ('hk5@vier.com',         'Kumar Raj',       '012-5523344', 'Housekeeper'),
    ('hk6@vier.com',         'Grace Lo',        '016-6634455', 'Housekeeper'),
    ('hk7@vier.com',         'Azlan Hamid',     '019-7745566', 'Housekeeper'),
    ('hk8@vier.com',         'Wong Mei Yee',    '017-8856677', 'Housekeeper'),
    ('hk9@vier.com',         'Rosnah Ali',      '011-9967788', 'Housekeeper'),
    ('hk10@vier.com',        'Jason Gimbang',   '013-1078899', 'Housekeeper'),
    ('tech1@vier.com',       'Ahmad Faiz',      '012-2200001', 'Technician'),
    ('tech2@vier.com',       'Lim Chee Keong',  '012-2200002', 'Technician'),
    ('tech3@vier.com',       'Farid Osman',     '012-3389900', 'Technician'),
    ('guest@vier.com',       'Tan Wei Ming',    '012-3456789', 'Guest'),
    ('guest2@vier.com',      'Sarah Lee',       '016-7654321', 'Guest'),
    ('guest3@vier.com',      'Hafiz Rahman',    '019-2233445', 'Guest')
) v (Email, Name, Phone, Role)
WHERE NOT EXISTS (SELECT 1 FROM [User] u WHERE u.Email = v.Email);

-- demo guests staying in the hotel (accounts are needed for the bookings)
INSERT INTO [User] (Email, Name, HashedPassword, Phone, Discriminator)
SELECT v.Email, v.Name, @hash, v.Phone, 'Guest'
FROM (VALUES
    ('demo1@vier.com', N'Aisyah Ismail', '011-5500000'),
    ('demo2@vier.com', N'Brandon Ong', '012-5501037'),
    ('demo3@vier.com', N'Chloe Tan', '013-5502074'),
    ('demo4@vier.com', N'Darren Lee', '014-5503111'),
    ('demo5@vier.com', N'Elaine Wong', '015-5504148'),
    ('demo6@vier.com', N'Faisal Kassim', '016-5505185'),
    ('demo7@vier.com', N'Gwen Lim', '017-5506222'),
    ('demo8@vier.com', N'Haris Yusof', '018-5507259'),
    ('demo9@vier.com', N'Irene Chong', '019-5508296'),
    ('demo10@vier.com', N'Jacky Ng', '011-5509333'),
    ('demo11@vier.com', N'Kavitha Nair', '012-5510370'),
    ('demo12@vier.com', N'Lucas Teo', '013-5511407'),
    ('demo13@vier.com', N'Mira Abdullah', '014-5512444'),
    ('demo14@vier.com', N'Nathan Goh', '015-5513481'),
    ('demo15@vier.com', N'Olivia Chan', '016-5514518'),
    ('demo16@vier.com', N'Pravin Raj', '017-5515555'),
    ('demo17@vier.com', N'Qistina Hamzah', '018-5516592'),
    ('demo18@vier.com', N'Ryan Lau', '019-5517629'),
    ('demo19@vier.com', N'Shu Fen Koh', '011-5518666'),
    ('demo20@vier.com', N'Terrence Yap', '012-5519703'),
    ('demo21@vier.com', N'Umairah Razak', '013-5520740'),
    ('demo22@vier.com', N'Vincent Low', '014-5521777'),
    ('demo23@vier.com', N'Wani Ahmad', '015-5522814'),
    ('demo24@vier.com', N'Xavier Liew', '016-5523851'),
    ('demo25@vier.com', N'Yasmin Aziz', '017-5524888'),
    ('demo26@vier.com', N'Zul Mohd', '018-5525925'),
    ('demo27@vier.com', N'Amelia Ho', '019-5526962'),
    ('demo28@vier.com', N'Benjamin Sim', '011-5527999'),
    ('demo29@vier.com', N'Cindy Foo', '012-5528036')
) v (Email, Name, Phone)
WHERE NOT EXISTS (SELECT 1 FROM [User] u WHERE u.Email = v.Email);

-- new guest fields (Booking & Reservation) for accounts made before
UPDATE [User] SET IsActive = 1, IsVip = 0, Version = NEWID() WHERE Discriminator = 'Guest' AND IsActive IS NULL;

-- ---------------------------------------------------------------
-- 3) services (only added if a service with that name doesn't exist yet)
-- ---------------------------------------------------------------
INSERT INTO Service (Name, Description, Category, Price, ChargeUnit, LimitType, LimitValue, MaxPerOrder,
                     CutOffHours, StandardMinutes, HandledBy, IsRefundable, IsTracked, IsActive, OpensAt, ClosesAt, ImagePath, CreatedAt)
SELECT v.Name, v.Descr, v.Category, v.Price, v.Unit, v.LimitType, v.LimitValue, v.MaxPer,
       v.CutOff, v.Minutes, v.HandledBy, v.Refund, v.Tracked, 1, v.OpensAt, v.ClosesAt, NULL, DATEADD(DAY, -30, @now)
FROM (VALUES
    ('Breakfast buffet',  'Full buffet at Kopi Gaya, local and western dishes.',             'Dining',      45.00, 'Per person per day', 'Per day',  80,   10, 12,  60, 'Supervisor',  1, 0, CAST('07:00' AS TIME), CAST('10:00' AS TIME)),
    ('Room-service meal', 'A hot meal from our kitchen, delivered to your room.',            'Dining',      38.00, 'Per order',          'Per hour', 6,    3,  1,  45, 'Supervisor',  1, 1, CAST('11:00' AS TIME), CAST('22:00' AS TIME)),
    ('Laundry',           'Wash, dry and fold, one bag per order.',                           'In-room',     30.00, 'Per order',          'Per hour', 4,    3,  2, 240, 'Housekeeper', 1, 1, NULL, NULL),
    ('Extra bed',         'A folding bed with fresh sheets, set up in your room.',            'In-room',     60.00, 'Per item per night', 'Stock',    5,    1,  6,  30, 'Housekeeper', 1, 1, NULL, NULL),
    ('Baby cot',          'A baby cot with a clean mattress and sheets.',                     'In-room',     15.00, 'Per item per night', 'Stock',    3,    1,  6,  30, 'Housekeeper', 1, 1, NULL, NULL),
    ('Room decoration',   'Flowers, balloons and a cake for birthdays or anniversaries.',     'In-room',    150.00, 'Per order',          'Per day',  3,    1, 24,  60, 'Housekeeper', 0, 1, NULL, NULL),
    ('Airport transfer',  'Private car between Kota Kinabalu International Airport and the hotel.', 'Transport', 80.00, 'Per trip', 'Per hour', 2,    2, 12,  40, 'Supervisor',  1, 1, NULL, NULL),
    ('Island tour',       'Half-day boat trip to Manukan and Sapi islands.',                  'Experiences',120.00, 'Per person',         'Per day',  20,   6, 24, 240, 'Supervisor',  0, 0, CAST('08:00' AS TIME), CAST('10:00' AS TIME))
) v (Name, Descr, Category, Price, Unit, LimitType, LimitValue, MaxPer, CutOff, Minutes, HandledBy, Refund, Tracked, OpensAt, ClosesAt)
WHERE NOT EXISTS (SELECT 1 FROM Service s WHERE s.Name = v.Name);

-- ---------------------------------------------------------------
-- 4) room types + their 3 feature blocks (only added when missing; photos are uploaded by the admin)
-- ---------------------------------------------------------------
INSERT INTO RoomTypes (Name, Description, Amenities, Capacity, NightlyRateCents, ImagePath, IsActive, CreatedAt, Version)
SELECT v.Name, v.Descr, v.Amen, v.Cap, v.Rate, NULL, 1, DATEADD(DAY, -60, @now), NEWID()
FROM (VALUES
    ('Standard Room',      'A calm city-view room with everything you need after a day exploring Kota Kinabalu.',                     'Queen bed, City view, Rain shower, Free Wi-Fi, Smart TV',                 2, 28000),
    ('Deluxe Sea View',    'Wake up to the South China Sea from your private balcony, with sunsets over the islands every evening.', 'King bed, Sea view, Balcony, Rain shower, Free Wi-Fi, Minibar',          3, 38000),
    ('Premier Seaside',    'A larger corner room with a daybed by the window and a deep bathtub facing the sea.',                    'King bed, Daybed, Sea view, Bathtub, Free Wi-Fi, Nespresso machine',     3, 52000),
    ('Family Suite',       'Two bedrooms and a living area, so the whole family can stay together and still have space.',            '2 bedrooms, Living area, Sea view, Bathtub, Free Wi-Fi, Smart TV',       4, 68000),
    ('Presidential Suite', 'Our top-floor suite with a private lounge, butler service and a panoramic view of the bay and islands.',  'King bed, Private lounge, Butler service, Panoramic sea view, Bathtub',  4, 180000)
) v (Name, Descr, Amen, Cap, Rate)
WHERE NOT EXISTS (SELECT 1 FROM RoomTypes t WHERE t.Name = v.Name);

INSERT INTO RoomTypeFeatures (RoomTypeId, SortOrder, Title, Text, ImagePath)
SELECT t.Id, v.SortOrder, v.Title, v.Txt, NULL
FROM (VALUES
    ('Standard Room', 1, 'Rest Well',        'A queen bed with soft cotton sheets and blackout curtains for a deep sleep.'),
    ('Standard Room', 2, 'City Views',       'Look out over the lights of Kota Kinabalu from your window.'),
    ('Standard Room', 3, 'Simple Comfort',   'A rain shower, fast Wi-Fi and a smart TV for easy evenings in.'),
    ('Deluxe Sea View', 1, 'Your Own Balcony', 'Step outside to the sea breeze and watch the boats go by.'),
    ('Deluxe Sea View', 2, 'Island Sunsets',   'Every evening the sun sets right in front of your room.'),
    ('Deluxe Sea View', 3, 'Space for Three',  'A king bed and room for an extra guest or a baby cot.'),
    ('Premier Seaside', 1, 'Corner Views',     'Windows on two sides give you the sea and the islands at once.'),
    ('Premier Seaside', 2, 'Deep Bathtub',     'Soak in the bathtub while looking out at the water.'),
    ('Premier Seaside', 3, 'Daybed by the Sea','A daybed by the window, perfect for reading or a nap.'),
    ('Family Suite', 1, 'Two Bedrooms',        'Parents and children each get their own room and privacy.'),
    ('Family Suite', 2, 'Living Area',         'A sofa, dining table and TV so everyone can relax together.'),
    ('Family Suite', 3, 'Made for Families',   'Space for up to four guests, with extra beds and cots on request.'),
    ('Presidential Suite', 1, 'Private Lounge',  'A lounge and dining room for meetings, dinners or quiet nights.'),
    ('Presidential Suite', 2, 'Butler Service',  'Your own butler takes care of bookings, unpacking and anything you need.'),
    ('Presidential Suite', 3, 'Panoramic Views', 'Floor-to-ceiling windows look over the whole bay and the islands.')
) v (TypeName, SortOrder, Title, Txt)
JOIN RoomTypes t ON t.Name = v.TypeName
WHERE NOT EXISTS (SELECT 1 FROM RoomTypeFeatures f WHERE f.RoomTypeId = t.Id AND f.SortOrder = v.SortOrder);

-- ---------------------------------------------------------------
-- 5) 60 rooms on floors 1-6 (only added when missing)
--    floors 1-5: x01-x05 Standard, x06-x07 Deluxe Sea View, x08 + x10 Premier Seaside, x09 Family Suite
--    floor 6:    601-606 Deluxe Sea View, 607-608 Premier Seaside, 609 Family Suite, 610 Presidential Suite
-- ---------------------------------------------------------------
;WITH nums AS (
    SELECT f.Floor, n.N
    FROM (VALUES (1),(2),(3),(4),(5),(6)) f (Floor)
    CROSS JOIN (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10)) n (N)
)
INSERT INTO Rooms (Number, Floor, RoomTypeId, OperationalStatus, Notes, IsActive, Version)
SELECT CAST(nums.Floor * 100 + nums.N AS NVARCHAR(12)), nums.Floor, t.Id, 0,
       CASE WHEN nums.N IN (1, 2) THEN N'Near the lift' END, 1, NEWID()
FROM nums
JOIN RoomTypes t ON t.Name =
    CASE
        WHEN nums.Floor < 6 AND nums.N <= 5 THEN 'Standard Room'
        WHEN nums.Floor < 6 AND nums.N IN (6, 7) THEN 'Deluxe Sea View'
        WHEN nums.Floor < 6 AND nums.N IN (8, 10) THEN 'Premier Seaside'
        WHEN nums.Floor < 6 AND nums.N = 9 THEN 'Family Suite'
        WHEN nums.N <= 6 THEN 'Deluxe Sea View'
        WHEN nums.N IN (7, 8) THEN 'Premier Seaside'
        WHEN nums.N = 9 THEN 'Family Suite'
        ELSE 'Presidential Suite'
    END
WHERE NOT EXISTS (SELECT 1 FROM Rooms r WHERE r.Number = CAST(nums.Floor * 100 + nums.N AS NVARCHAR(12)));

UPDATE Rooms SET OperationalStatus = 0, Version = NEWID();   -- all Ready, the work below changes some

-- ---------------------------------------------------------------
-- 6) reservations (one per room), invoices and payments
--    guest@vier.com   : room 305 staying now (BK ...-001) + room 402 in 12 days (BK ...-002)
--    guest2@vier.com  : 2 rooms (206 Deluxe + 204 Standard) in 5 days, one booking (BK ...-003)
--    guest3@vier.com  : arrives TODAY in room 107, which is still being cleaned (check-in demo)
--    demo1-29         : walk-in guests staying now; some arrive today, some leave today
-- ---------------------------------------------------------------
DECLARE @res TABLE (Email NVARCHAR(100), Room NVARCHAR(12), InDay INT, OutDay INT, Status INT, Guests INT, Children INT, Bk INT NULL, Channel NVARCHAR(40), Notes NVARCHAR(1000));
INSERT INTO @res VALUES
    (N'guest@vier.com', N'305', -1, 3, 1, 2, 0, 1, N'Online', N'Late arrival, quiet room please.'),
    (N'guest@vier.com', N'402', 12, 15, 0, 2, 0, 2, N'Online', N''),
    (N'guest2@vier.com', N'206', 5, 8, 0, 3, 1, 3, N'Online', N'Celebrating a birthday.'),
    (N'guest2@vier.com', N'204', 5, 8, 0, 2, 0, 3, N'Online', N''),
    (N'guest3@vier.com', N'107', 0, 2, 0, 2, 0, 4, N'Online', N''),
    (N'demo1@vier.com', N'101', 0, 1, 0, 1, 0, NULL, N'Phone', N''),
    (N'demo2@vier.com', N'102', -2, 0, 1, 2, 0, NULL, N'Direct', N''),
    (N'demo3@vier.com', N'104', -3, 3, 1, 1, 0, NULL, N'Direct', N''),
    (N'demo4@vier.com', N'106', -1, 4, 1, 2, 0, NULL, N'Phone', N''),
    (N'demo5@vier.com', N'108', -2, 1, 1, 1, 0, NULL, N'Direct', N''),
    (N'demo6@vier.com', N'109', -3, 2, 1, 2, 0, NULL, N'Direct', N''),
    (N'demo7@vier.com', N'201', -1, 3, 1, 1, 0, NULL, N'Phone', N''),
    (N'demo8@vier.com', N'203', 0, 4, 0, 2, 0, NULL, N'Direct', N''),
    (N'demo9@vier.com', N'205', -3, 0, 1, 1, 0, NULL, N'Direct', N''),
    (N'demo10@vier.com', N'207', -1, 2, 1, 2, 0, NULL, N'Phone', N''),
    (N'demo11@vier.com', N'209', -2, 3, 1, 1, 0, NULL, N'Direct', N''),
    (N'demo12@vier.com', N'301', -3, 4, 1, 2, 0, NULL, N'Direct', N''),
    (N'demo13@vier.com', N'302', -1, 1, 1, 1, 0, NULL, N'Phone', N''),
    (N'demo14@vier.com', N'303', -2, 2, 1, 2, 0, NULL, N'Direct', N''),
    (N'demo15@vier.com', N'306', 0, 3, 0, 1, 0, NULL, N'Direct', N''),
    (N'demo16@vier.com', N'308', -1, 0, 1, 2, 0, NULL, N'Phone', N''),
    (N'demo17@vier.com', N'310', -2, 1, 1, 1, 0, NULL, N'Direct', N''),
    (N'demo18@vier.com', N'401', -3, 2, 1, 2, 0, NULL, N'Direct', N''),
    (N'demo19@vier.com', N'404', -1, 3, 1, 1, 0, NULL, N'Phone', N''),
    (N'demo20@vier.com', N'406', -2, 4, 1, 2, 0, NULL, N'Direct', N''),
    (N'demo21@vier.com', N'407', -3, 1, 1, 1, 0, NULL, N'Direct', N''),
    (N'demo22@vier.com', N'409', 0, 2, 0, 2, 0, NULL, N'Phone', N''),
    (N'demo23@vier.com', N'501', -2, 0, 1, 1, 0, NULL, N'Direct', N''),
    (N'demo24@vier.com', N'503', -3, 4, 1, 2, 0, NULL, N'Direct', N''),
    (N'demo25@vier.com', N'505', -1, 1, 1, 1, 0, NULL, N'Phone', N''),
    (N'demo26@vier.com', N'507', -2, 2, 1, 2, 0, NULL, N'Direct', N''),
    (N'demo27@vier.com', N'510', -3, 3, 1, 1, 0, NULL, N'Direct', N''),
    (N'demo28@vier.com', N'601', -1, 4, 1, 2, 0, NULL, N'Phone', N''),
    (N'demo29@vier.com', N'605', 0, 1, 0, 1, 0, NULL, N'Direct', N'');

INSERT INTO Reservations (CustomerEmail, RoomId, CheckIn, CheckOut, ActualCheckOut, Guests, Children, NightlyRateCents, Status,
                          Channel, Notes, CreatedOn, BookingRef, CheckedInAt, ReadySeen, Version)
SELECT x.Email, r.Id, DATEADD(DAY, x.InDay, @today), DATEADD(DAY, x.OutDay, @today), NULL, x.Guests, x.Children, t.NightlyRateCents, x.Status,
       x.Channel, x.Notes, DATEADD(DAY, -10, @today),
       CASE WHEN x.Bk IS NULL THEN NULL ELSE 'BK-' + FORMAT(DATEADD(DAY, -10, @now), 'yyMMdd') + '-' + RIGHT('00' + CAST(x.Bk AS NVARCHAR(3)), 3) END,
       CASE WHEN x.Status = 1 THEN DATEADD(HOUR, 15, CAST(DATEADD(DAY, x.InDay, @today) AS DATETIME2)) END,
       CASE WHEN x.Channel = 'Online' AND x.Status = 0 THEN 0 ELSE 1 END,   -- online guests not checked in yet get "Your room is ready"
       NEWID()
FROM @res x
JOIN Rooms r ON r.Number = x.Room
JOIN RoomTypes t ON t.Id = r.RoomTypeId;

INSERT INTO Invoices (ReservationId, CustomerEmail, IssuedOn, DueOn, RoomDescription, Nights, NightlyRateCents, CheckIn, CheckOut, IsCancelled, Version)
SELECT v.Id, v.CustomerEmail, v.CreatedOn, v.CheckOut, t.Name + ' ' + r.Number, DATEDIFF(DAY, v.CheckIn, v.CheckOut), v.NightlyRateCents, v.CheckIn, v.CheckOut, 0, NEWID()
FROM Reservations v
JOIN Rooms r ON r.Id = v.RoomId
JOIN RoomTypes t ON t.Id = r.RoomTypeId;

-- every room is paid in full: online bookings by card, walk-ins at the desk
INSERT INTO Transactions (InvoiceId, Kind, AmountCents, Method, RecordedOn, Reference, Notes, OriginalPaymentId, RequestId, IsImported)
SELECT i.Id, 0, i.Nights * i.NightlyRateCents,
       CASE WHEN v.Channel = 'Online' THEN 1 ELSE 0 END,
       v.CreatedOn,
       CASE WHEN v.Channel = 'Online' THEN N'Visa •••• 4242' ELSE N'' END,
       CASE WHEN v.Channel = 'Online' THEN N'Paid online when booking.' ELSE N'Paid at the front desk.' END,
       NULL, NEWID(), 0
FROM Invoices i
JOIN Reservations v ON v.Id = i.ReservationId;

INSERT INTO InvoiceEvents (InvoiceId, RecordedOn, Description)
SELECT i.Id, i.IssuedOn, N'Invoice created and paid.' FROM Invoices i;

-- a minibar charge the front desk added for room 104 (demo3@vier.com): the booking page shows the balance (the front desk collects it)
INSERT INTO Adjustments (InvoiceId, Description, AmountCents, RecordedOn)
SELECT i.Id, N'Minibar', 4500, @today
FROM Invoices i
JOIN Reservations v ON v.Id = i.ReservationId
JOIN Rooms r ON r.Id = v.RoomId
WHERE r.Number = N'104';

INSERT INTO Activity (RecordedAtUtc, Title, Detail, Actor)
VALUES (GETUTCDATE(), N'Test data loaded', N'Rooms, bookings, services, cleaning and maintenance test data.', N'System');

-- ---------------------------------------------------------------
-- 7) service orders (guest@vier.com, room 305; guest2 for room 206)
-- ---------------------------------------------------------------
DECLARE @r305 INT = (SELECT v.Id FROM Reservations v JOIN Rooms r ON r.Id = v.RoomId WHERE r.Number = '305' AND v.Status = 1);
DECLARE @bk305 NVARCHAR(13) = (SELECT BookingRef FROM Reservations WHERE Id = @r305);
DECLARE @r206 INT = (SELECT v.Id FROM Reservations v JOIN Rooms r ON r.Id = v.RoomId WHERE r.Number = '206');
DECLARE @bk206 NVARCHAR(13) = (SELECT BookingRef FROM Reservations WHERE Id = @r206);

INSERT INTO ServiceOrder (OrderNo, ServiceId, GuestEmail, ReservationId, BookingRef, RoomNumber, Quantity, Days, ServiceTime, UnitPrice, TotalPaid,
                          Note, CardType, CardLast4, PaidAt, Status, StartedAt, OnTheWayAt, CompletedAt,
                          CancelledAt, CancelledByEmail, CancelReason, RefundAmount, RefundedAt, CancelSeen)
SELECT 'SO-' + @ymd + '-' + RIGHT('00' + CAST(v.Seq AS NVARCHAR(3)), 3),
       s.Id, v.Email, v.Res, v.Bk, v.Room, v.Qty, v.Days,
       DATEADD(MINUTE, v.TimeMin, @slot),
       s.Price, s.Price * v.Qty * v.Days,
       v.Note, 'Visa', '4242', DATEADD(HOUR, -26, @now), v.Status,
       CASE WHEN v.StartMin IS NULL THEN NULL ELSE DATEADD(MINUTE, v.StartMin, @now) END,
       NULL,
       CASE WHEN v.Status = 'Completed' THEN DATEADD(MINUTE, v.TimeMin + s.StandardMinutes, @slot) END,
       CASE WHEN v.Status = 'Cancelled' THEN DATEADD(HOUR, -2, @now) END,
       CASE WHEN v.Status = 'Cancelled' THEN 'supervisor@vier.com' END,
       CASE WHEN v.Status = 'Cancelled' THEN 'The boat is under repair, sorry for the trouble.' END,
       CASE WHEN v.Status = 'Cancelled' THEN s.Price * v.Qty * v.Days END,
       CASE WHEN v.Status = 'Cancelled' THEN DATEADD(HOUR, -2, @now) END,
       0
FROM (VALUES
    (1, 'Breakfast buffet',  'guest@vier.com',  @r305, @bk305, '305', 2, 1, -1440, 'Completed',   NULL, NULL),
    (2, 'Baby cot',          'guest@vier.com',  @r305, @bk305, '305', 1, 1, -1380, 'Completed',   NULL, NULL),
    (3, 'Laundry',           'guest@vier.com',  @r305, @bk305, '305', 1, 1,   -30, 'In Progress',  -20, 'Please fold the shirts.'),
    (4, 'Room-service meal', 'guest@vier.com',  @r305, @bk305, '305', 1, 1,     0, 'In Progress',  -10, 'No chilli please.'),
    (5, 'Extra bed',         'guest@vier.com',  @r305, @bk305, '305', 1, 2,   120, 'Confirmed',   NULL, NULL),
    (6, 'Airport transfer',  'guest@vier.com',  @r305, @bk305, '305', 1, 1,  2880, 'Confirmed',   NULL, 'Flight MH2615.'),
    (7, 'Island tour',       'guest@vier.com',  @r305, @bk305, '305', 2, 1,  1440, 'Cancelled',   NULL, NULL),
    (8, 'Airport transfer',  'guest2@vier.com', @r206, @bk206, '206', 1, 1,  7200, 'Confirmed',   NULL, 'Arriving with our son.')
) v (Seq, Service, Email, Res, Bk, Room, Qty, Days, TimeMin, Status, StartMin, Note)
JOIN Service s ON s.Name = v.Service;

-- the laundry (being delivered) and the extra bed (waiting) are delivered by housekeepers
INSERT INTO HousekeepingTask (RoomNumber, TaskType, Priority, Status, Notes, ReadyBy, CreatedAt, AssignedAt, StartedAt, AssignedToEmail, ServiceOrderId)
SELECT o.RoomNumber, 'Service Delivery', 'Normal',
       CASE WHEN o.Status = 'Confirmed' THEN 'Assigned' ELSE o.Status END,
       o.OrderNo + N' · ' + s.Name + N' x' + CAST(o.Quantity AS NVARCHAR(5)),
       o.ServiceTime, o.PaidAt, DATEADD(MINUTE, 1, o.PaidAt), o.StartedAt,
       CASE WHEN s.Name = 'Laundry' THEN 'hk1@vier.com' ELSE 'hk2@vier.com' END,
       o.Id
FROM ServiceOrder o
JOIN Service s ON s.Id = o.ServiceId
WHERE s.HandledBy = 'Housekeeper' AND o.Status IN ('Confirmed', 'In Progress');

-- ---------------------------------------------------------------
-- 8) cleaning tasks today (daily cleans are made by the system between 7 am and 3 pm)
--    ReadyMin / StartMin / DoneMin = minutes from now
-- ---------------------------------------------------------------
INSERT INTO HousekeepingTask (RoomNumber, TaskType, Priority, Status, Notes, ReadyBy, CreatedAt, AssignedAt, StartedAt, CompletedAt, RaisedAt, AssignedToEmail)
SELECT v.Room, v.TaskType, v.Priority, v.Status, v.Notes,
       DATEADD(MINUTE, v.ReadyMin, @now),
       DATEADD(MINUTE, -90, @now),
       CASE WHEN v.Email IS NULL THEN NULL ELSE DATEADD(MINUTE, -85, @now) END,
       CASE WHEN v.StartMin IS NULL THEN NULL ELSE DATEADD(MINUTE, v.StartMin, @now) END,
       CASE WHEN v.DoneMin IS NULL THEN NULL ELSE DATEADD(MINUTE, v.DoneMin, @now) END,
       CASE WHEN v.Raised = 1 THEN DATEADD(MINUTE, -50, @now) END,
       v.Email
FROM (VALUES
    ('107', 'Checkout Clean', 'High',   'In Progress',   'Guest checked out',      30,  -15, NULL, 0, 'hk3@vier.com'),
    ('103', 'Checkout Clean', 'High',   'Assigned',      'Guest checked out',      60, NULL, NULL, 0, 'hk4@vier.com'),
    ('202', 'Checkout Clean', 'High',   'In Progress',   'Guest checked out',      40,  -20, NULL, 0, 'hk5@vier.com'),
    ('403', 'Checkout Clean', 'High',   'Assigned',      'Guest checked out',     -40, NULL, NULL, 1, 'hk6@vier.com'),
    ('309', 'Deep Clean',     'Low',    'Queued',        'Carpet shampoo',        240, NULL, NULL, 0, NULL),
    ('105', 'Checkout Clean', 'High',   'Completed',     'Guest checked out',     -30,  -75,  -40, 0, 'hk7@vier.com'),
    ('106', 'Daily Service',  'Normal', 'Completed',     'Daily clean',           120,  -60,  -25, 0, 'hk8@vier.com'),
    ('109', 'Daily Service',  'Normal', 'Skipped (DND)', 'Daily clean',           120, NULL,  -15, 0, 'hk9@vier.com')
) v (Room, TaskType, Priority, Status, Notes, ReadyMin, StartMin, DoneMin, Raised, Email);

-- rooms with an open checkout clean are being cleaned
UPDATE Rooms SET OperationalStatus = 1 WHERE Number IN ('107', '103', '202', '403');

-- cleaning history for the last 2 days (Cleaning History page)
INSERT INTO HousekeepingTask (RoomNumber, TaskType, Priority, Status, Notes, ReadyBy, CreatedAt, AssignedAt, StartedAt, CompletedAt, AssignedToEmail)
SELECT v.Room, v.TaskType,
       CASE WHEN v.TaskType = 'Checkout Clean' THEN 'High' ELSE 'Normal' END,
       v.Status,
       CASE WHEN v.TaskType = 'Checkout Clean' THEN 'Guest checked out' ELSE 'Daily clean' END,
       DATEADD(HOUR, 15, DATEADD(DAY, v.DayOff, @todayDt)),
       DATEADD(MINUTE, 420, DATEADD(DAY, v.DayOff, @todayDt)),
       DATEADD(MINUTE, 425, DATEADD(DAY, v.DayOff, @todayDt)),
       CASE WHEN v.Status = 'Completed' THEN DATEADD(MINUTE, v.StartMin, DATEADD(DAY, v.DayOff, @todayDt)) END,
       DATEADD(MINUTE, v.EndMin, DATEADD(DAY, v.DayOff, @todayDt)),
       v.Email
FROM (VALUES
    (-1, '101', 'Daily Service',  'Completed',     'hk1@vier.com',  540, 568),
    (-1, '102', 'Daily Service',  'Completed',     'hk2@vier.com',  545, 580),
    (-1, '104', 'Daily Service',  'Skipped (DND)', 'hk3@vier.com',    0, 552),
    (-1, '106', 'Daily Service',  'Completed',     'hk4@vier.com',  555, 590),
    (-1, '201', 'Daily Service',  'Completed',     'hk5@vier.com',  560, 586),
    (-1, '203', 'Checkout Clean', 'Completed',     'hk6@vier.com',  735, 790),
    (-1, '207', 'Daily Service',  'Completed',     'hk7@vier.com',  600, 632),
    (-1, '301', 'Daily Service',  'Completed',     'hk8@vier.com',  610, 641),
    (-1, '302', 'Daily Service',  'Skipped (DND)', 'hk9@vier.com',    0, 615),
    (-1, '303', 'Daily Service',  'Completed',     'hk10@vier.com', 620, 655),
    (-1, '401', 'Checkout Clean', 'Completed',     'hk1@vier.com',  740, 798),
    (-1, '305', 'Daily Service',  'Completed',     'hk2@vier.com',  660, 689),
    (-1, '501', 'Daily Service',  'Completed',     'hk4@vier.com',  680, 707),
    (-1, '503', 'Daily Service',  'Completed',     'hk5@vier.com',  700, 733),
    (-2, '101', 'Daily Service',  'Completed',     'hk3@vier.com',  545, 575),
    (-2, '108', 'Daily Service',  'Completed',     'hk6@vier.com',  550, 583),
    (-2, '205', 'Daily Service',  'Completed',     'hk7@vier.com',  565, 597),
    (-2, '207', 'Checkout Clean', 'Completed',     'hk8@vier.com',  730, 781),
    (-2, '306', 'Daily Service',  'Skipped (DND)', 'hk9@vier.com',    0, 600),
    (-2, '308', 'Daily Service',  'Completed',     'hk10@vier.com', 610, 646),
    (-2, '404', 'Daily Service',  'Completed',     'hk1@vier.com',  620, 650),
    (-2, '505', 'Daily Service',  'Completed',     'hk2@vier.com',  640, 671)
) v (DayOff, Room, TaskType, Status, Email, StartMin, EndMin);

-- ---------------------------------------------------------------
-- 9) maintenance requests (one is a guest report from room 305)
-- ---------------------------------------------------------------
INSERT INTO MaintenanceRequest (TicketNo, RoomNumber, Category, Priority, Description, Status, ReadyBy, CreatedAt, AssignedAt, StartedAt, CompletedAt,
                                RaisedAt, FixNote, CancelledAt, CancelReason, CancelSeen, AssignedToEmail, ReportedByEmail, BookingRef)
SELECT 'MR-' + @ymd + '-' + RIGHT('00' + CAST(v.Seq AS NVARCHAR(3)), 3),
       v.Room, v.Category, v.Priority, v.Descr, v.Status,
       DATEADD(MINUTE, v.ReadyMin, @now),
       DATEADD(MINUTE, -120, @now),
       CASE WHEN v.Email IS NULL THEN NULL ELSE DATEADD(MINUTE, -115, @now) END,
       CASE WHEN v.Status IN ('In Progress', 'Completed') THEN DATEADD(MINUTE, -60, @now) END,
       CASE WHEN v.Status = 'Completed' THEN DATEADD(MINUTE, -20, @now) END,
       CASE WHEN v.Raised = 1 THEN DATEADD(MINUTE, -40, @now) END,
       v.FixNote,
       CASE WHEN v.Status = 'Cancelled' THEN DATEADD(MINUTE, -30, @now) END,
       CASE WHEN v.Status = 'Cancelled' THEN 'Guest fixed it by resetting the safe.' END,
       CASE WHEN v.Status = 'Cancelled' THEN 1 ELSE 0 END,
       v.Email, v.Reporter, v.Booking
FROM (VALUES
    (1, '305', 'Plumbing',         'Normal', 'The bathroom sink drains very slowly.',     'Assigned',     120, 0, 'tech1@vier.com', NULL, 'guest@vier.com',      @bk305),
    (2, '509', 'Electrical',       'High',   'Bedside lamps and the TV have no power.',   'In Progress',   30, 0, 'tech2@vier.com', NULL, 'supervisor@vier.com', NULL),
    (3, '410', 'Furniture',        'High',   'Wardrobe door came off its hinge.',         'Assigned',      90, 0, 'tech3@vier.com', NULL, 'supervisor@vier.com', NULL),
    (4, '604', 'Air-conditioning', 'Normal', 'Air-con is blowing warm air.',              'Queued',       180, 0, NULL,             NULL, 'supervisor@vier.com', NULL),
    (5, '207', 'Appliance',        'Low',    'Kettle switches off after a few seconds.',  'Completed',    300, 0, 'tech1@vier.com', 'Replaced the kettle with a new one.', 'supervisor@vier.com', NULL),
    (6, '301', 'Other',            'Low',    'In-room safe will not open.',               'Cancelled',    600, 0, NULL,             NULL, 'supervisor@vier.com', NULL)
) v (Seq, Room, Category, Priority, Descr, Status, ReadyMin, Raised, Email, FixNote, Reporter, Booking);

-- rooms with an open repair are in Maintenance
UPDATE Rooms SET OperationalStatus = 2
WHERE Number IN (SELECT RoomNumber FROM MaintenanceRequest WHERE Status IN ('Queued', 'Assigned', 'In Progress'));


-- ---------------------------------------------------------------
-- 10) SAMPLE HISTORY (so every table has 100+ realistic records for the presentation)
--     ~130 fictitious sample guests, ~3 months of past stays, payments, refunds, no-shows,
--     service orders, cleaning and repairs, plus upcoming bookings from day +6.
--     It does not touch the test accounts or the demo stories above.
-- ---------------------------------------------------------------
INSERT INTO [User] (Email, Name, HashedPassword, Phone, Discriminator, Country, Notes, IsVip, IsActive, Version)
SELECT v.Email, v.Name, @hash, v.Phone, 'Guest', v.Country, NULL, v.Vip, 1, NEWID()
FROM (VALUES
    (N'siti.ibrahim@gmail.com', N'Siti Aminah binti Ibrahim', N'016-9980439', N'Malaysia', 0),
    (N'zulkifli.hamzah71@icloud.com', N'Zulkifli bin Hamzah', N'015-8571412', N'Malaysia', 0),
    (N'sofea.zainal1@gmail.com', N'Sofea binti Zainal', N'016-5700173', N'Malaysia', 0),
    (N'haziq.rahman96@outlook.com', N'Haziq bin Rahman', N'015-2096375', N'Malaysia', 0),
    (N'hidayah.yusof49@hotmail.com', N'Hidayah binti Yusof', N'014-9795678', N'Malaysia', 0),
    (N'aiman.ibrahim87@yahoo.com', N'Aiman bin Ibrahim', N'012-6676234', N'Malaysia', 0),
    (N'nadia.kamarudin4@gmail.com', N'Nadia binti Kamarudin', N'017-6843778', N'Malaysia', 0),
    (N'imran.rahman88@icloud.com', N'Imran bin Rahman', N'015-9473987', N'Malaysia', 0),
    (N'amira.zainal89@hotmail.com', N'Amira binti Zainal', N'019-9270865', N'Malaysia', 0),
    (N'imran.aziz4@gmail.com', N'Imran bin Aziz', N'015-6302931', N'Malaysia', 0),
    (N'atiqah.ismail@outlook.com', N'Atiqah binti Ismail', N'017-6389058', N'Malaysia', 0),
    (N'azman.abdullah16@outlook.com', N'Azman bin Abdullah', N'015-9418097', N'Malaysia', 0),
    (N'syazwani.kamarudin52@gmail.com', N'Syazwani binti Kamarudin', N'016-4105594', N'Malaysia', 0),
    (N'rizal.hamzah95@gmail.com', N'Rizal bin Hamzah', N'017-6017244', N'Malaysia', 0),
    (N'nabila.ismail90@icloud.com', N'Nabila binti Ismail', N'012-3256980', N'Malaysia', 0),
    (N'azman.ibrahim92@hotmail.com', N'Azman bin Ibrahim', N'013-4181965', N'Malaysia', 0),
    (N'syazwani.zainal91@gmail.com', N'Syazwani binti Zainal', N'015-6679484', N'Malaysia', 0),
    (N'firdaus.rahman92@yahoo.com', N'Firdaus bin Rahman', N'015-7782545', N'Malaysia', 0),
    (N'farah.othman9@gmail.com', N'Farah binti Othman', N'019-8106691', N'Malaysia', 0),
    (N'syafiq.rahman@yahoo.com', N'Syafiq bin Rahman', N'013-8270914', N'Malaysia', 0),
    (N'siti.ismail11@icloud.com', N'Siti Aminah binti Ismail', N'015-6870761', N'Malaysia', 0),
    (N'muhammad.aziz35@icloud.com', N'Muhammad Hafiz bin Aziz', N'012-8307016', N'Malaysia', 0),
    (N'farah.ismail88@outlook.com', N'Farah binti Ismail', N'014-7574912', N'Malaysia', 0),
    (N'amirul.hamzah17@outlook.com', N'Amirul bin Hamzah', N'013-5967673', N'Malaysia', 0),
    (N'siti.othman18@gmail.com', N'Siti Aminah binti Othman', N'017-3343196', N'Malaysia', 0),
    (N'imran.zainal95@gmail.com', N'Imran bin Zainal', N'013-6362335', N'Malaysia', 0),
    (N'hidayah.jaafar45@gmail.com', N'Hidayah binti Jaafar', N'012-2430967', N'Malaysia', 0),
    (N'ahmad.ismail80@yahoo.com', N'Ahmad bin Ismail', N'016-5993182', N'Malaysia', 0),
    (N'siti.salleh@hotmail.com', N'Siti Aminah binti Salleh', N'015-6795081', N'Malaysia', 0),
    (N'imran.aziz30@outlook.com', N'Imran bin Aziz', N'014-5848838', N'Malaysia', 1),
    (N'hui.tan@outlook.com', N'Hui Min Tan', N'013-7429362', N'Malaysia', 0),
    (N'kah.tan@yahoo.com', N'Kah Hoe Tan', N'015-9282110', N'Malaysia', 0),
    (N'wen.tan28@gmail.com', N'Wen Xuan Tan', N'013-7416124', N'Malaysia', 0),
    (N'kah.wong83@icloud.com', N'Kah Hoe Wong', N'015-4288470', N'Malaysia', 1),
    (N'xin.wong78@icloud.com', N'Xin Yi Wong', N'014-3465447', N'Malaysia', 0),
    (N'xin.ong86@gmail.com', N'Xin Yi Ong', N'013-4732918', N'Malaysia', 0),
    (N'pei.chin@gmail.com', N'Pei Shan Chin', N'014-8846382', N'Malaysia', 0),
    (N'wen.ong70@gmail.com', N'Wen Xuan Ong', N'017-4771949', N'Malaysia', 0),
    (N'chee.lau88@icloud.com', N'Chee Wai Lau', N'013-4950287', N'Malaysia', 0),
    (N'mei.goh97@outlook.com', N'Mei Ling Goh', N'017-4352771', N'Malaysia', 0),
    (N'xin.goh@icloud.com', N'Xin Yi Goh', N'014-7622945', N'Malaysia', 0),
    (N'hui.wong71@outlook.com', N'Hui Min Wong', N'012-7742398', N'Malaysia', 0),
    (N'li.yap36@icloud.com', N'Li Ting Yap', N'012-6249892', N'Malaysia', 1),
    (N'wen.chong@yahoo.com', N'Wen Xuan Chong', N'013-4188238', N'Malaysia', 0),
    (N'wen.chin@gmail.com', N'Wen Xuan Chin', N'014-5477315', N'Malaysia', 1),
    (N'mei.lim88@icloud.com', N'Mei Ling Lim', N'017-6707504', N'Malaysia', 0),
    (N'li.yap71@hotmail.com', N'Li Ting Yap', N'017-7160208', N'Malaysia', 0),
    (N'zhi.chan73@icloud.com', N'Zhi Hao Chan', N'017-9368580', N'Malaysia', 0),
    (N'wen.ng@outlook.com', N'Wen Xuan Ng', N'015-4448478', N'Malaysia', 0),
    (N'wen.tan38@icloud.com', N'Wen Xuan Tan', N'014-7832604', N'Malaysia', 0),
    (N'mei.ng@hotmail.com', N'Mei Ling Ng', N'019-5495000', N'Malaysia', 0),
    (N'kok.teo21@gmail.com', N'Kok Leong Teo', N'012-8053875', N'Malaysia', 0),
    (N'jia.teo90@gmail.com', N'Jia Hui Teo', N'014-7007601', N'Malaysia', 0),
    (N'jia.chong82@outlook.com', N'Jia Hui Chong', N'015-5222113', N'Malaysia', 0),
    (N'jia.wong92@outlook.com', N'Jia Hui Wong', N'016-2238380', N'Malaysia', 0),
    (N'wen.ng@gmail.com', N'Wen Xuan Ng', N'019-3238857', N'Malaysia', 0),
    (N'hui.ng@icloud.com', N'Hui Min Ng', N'014-3163142', N'Malaysia', 0),
    (N'wei.yap86@outlook.com', N'Wei Jie Yap', N'019-8910403', N'Malaysia', 0),
    (N'yong.chong2@gmail.com', N'Yong Sheng Chong', N'012-7518594', N'Malaysia', 0),
    (N'kok.yap74@outlook.com', N'Kok Leong Yap', N'016-9231878', N'Malaysia', 0),
    (N'siew.lee@gmail.com', N'Siew Lan Lee', N'016-8954594', N'Malaysia', 0),
    (N'li.ong87@gmail.com', N'Li Ting Ong', N'016-8806831', N'Malaysia', 0),
    (N'naveen.krishnan98@icloud.com', N'Naveen Krishnan', N'013-6067272', N'Malaysia', 0),
    (N'vikram.krishnan@gmail.com', N'Vikram Krishnan', N'019-2314625', N'Malaysia', 0),
    (N'anitha.nair@hotmail.com', N'Anitha Nair', N'013-7995481', N'Malaysia', 0),
    (N'anitha.selvam71@hotmail.com', N'Anitha Selvam', N'014-6803563', N'Malaysia', 0),
    (N'vikram.rajendran19@yahoo.com', N'Vikram Rajendran', N'016-2880145', N'Malaysia', 0),
    (N'arjun.nair@gmail.com', N'Arjun Nair', N'012-8185172', N'Malaysia', 0),
    (N'arjun.gopal@outlook.com', N'Arjun Gopal', N'014-4996606', N'Malaysia', 0),
    (N'shalini.raman99@gmail.com', N'Shalini Raman', N'015-4983476', N'Malaysia', 0),
    (N'ravi.rajendran@gmail.com', N'Ravi Rajendran', N'014-6522268', N'Malaysia', 0),
    (N'anitha.kumar72@gmail.com', N'Anitha Kumar', N'019-5142015', N'Malaysia', 0),
    (N'shalini.selvam73@gmail.com', N'Shalini Selvam', N'013-3061364', N'Malaysia', 0),
    (N'anitha.subramaniam39@gmail.com', N'Anitha Subramaniam', N'015-4202606', N'Malaysia', 0),
    (N'lakshmi.subramaniam46@icloud.com', N'Lakshmi Subramaniam', N'016-6353237', N'Malaysia', 0),
    (N'shalini.muthu94@icloud.com', N'Shalini Muthu', N'012-2579106', N'Malaysia', 0),
    (N'jenny.lajim86@gmail.com', N'Jenny Lajim', N'014-5628883', N'Malaysia', 0),
    (N'angeline.kitingan@icloud.com', N'Angeline Kitingan', N'014-3482629', N'Malaysia', 0),
    (N'florence.sigoh95@gmail.com', N'Florence Sigoh', N'015-8976144', N'Malaysia', 0),
    (N'juliana.lajim80@gmail.com', N'Juliana Lajim', N'015-4245034', N'Malaysia', 0),
    (N'angeline.gontuk@gmail.com', N'Angeline Gontuk', N'013-6572772', N'Malaysia', 0),
    (N'benedict.majimbun59@yahoo.com', N'Benedict Majimbun', N'014-4461799', N'Malaysia', 0),
    (N'benedict.sigoh13@icloud.com', N'Benedict Sigoh', N'017-5436478', N'Malaysia', 0),
    (N'benedict.moguring81@gmail.com', N'Benedict Moguring', N'013-5560430', N'Malaysia', 0),
    (N'mojinun.gimbang@gmail.com', N'Mojinun Gimbang', N'014-6688572', N'Malaysia', 0),
    (N'juliana.kitingan95@gmail.com', N'Juliana Kitingan', N'019-8528025', N'Malaysia', 1),
    (N'jenny.majimbun@icloud.com', N'Jenny Majimbun', N'017-9146190', N'Malaysia', 0),
    (N'angeline.moguring@hotmail.com', N'Angeline Moguring', N'014-7224640', N'Malaysia', 0),
    (N'benedict.gimbang80@gmail.com', N'Benedict Gimbang', N'012-3307171', N'Malaysia', 0),
    (N'mojinun.gontuk92@outlook.com', N'Mojinun Gontuk', N'012-6761588', N'Malaysia', 0),
    (N'minjun.kim@gmail.com', N'Min-jun Kim', N'+82 10-5097-1601', N'South Korea', 0),
    (N'jiwoo.park96@gmail.com', N'Ji-woo Park', N'+82 10-6999-5159', N'South Korea', 0),
    (N'seoyeon.lee28@gmail.com', N'Seo-yeon Lee', N'+82 10-9393-7552', N'South Korea', 0),
    (N'haruto.sato91@yahoo.com', N'Haruto Sato', N'+81 90-2057-9338', N'Japan', 0),
    (N'yui.tanaka89@gmail.com', N'Yui Tanaka', N'+81 80-9349-9559', N'Japan', 0),
    (N'wei.zhang@icloud.com', N'Wei Zhang', N'+86 138-6899-3968', N'China', 0),
    (N'fang.liu50@gmail.com', N'Fang Liu', N'+86 139-9650-9528', N'China', 0),
    (N'hao.chen@yahoo.com', N'Hao Chen', N'+86 137-4519-1473', N'China', 0),
    (N'olivia.brown@icloud.com', N'Olivia Brown', N'+61 480675927', N'Australia', 0),
    (N'jack.wilson72@icloud.com', N'Jack Wilson', N'+61 475576576', N'Australia', 0),
    (N'emily.clarke51@hotmail.com', N'Emily Clarke', N'+44 758821127', N'United Kingdom', 0),
    (N'thomas.evans78@outlook.com', N'Thomas Evans', N'+44 735374331', N'United Kingdom', 0),
    (N'sophie.muller85@gmail.com', N'Sophie Müller', N'+49 1529324407', N'Germany', 0),
    (N'lukas.schmidt@gmail.com', N'Lukas Schmidt', N'+49 1714633714', N'Germany', 0),
    (N'daniel.tan@yahoo.com', N'Daniel Tan', N'+65 982520415', N'Singapore', 0),
    (N'rachel.koh24@gmail.com', N'Rachel Koh', N'+65 817199812', N'Singapore', 0),
    (N'putri.wulandari@hotmail.com', N'Putri Wulandari', N'+62 812-9023-9946', N'Indonesia', 0),
    (N'budi.santoso88@yahoo.com', N'Budi Santoso', N'+62 813-9892-2507', N'Indonesia', 0),
    (N'maria.santos@yahoo.com', N'Maria Santos', N'+63 917-6316-3386', N'Philippines', 1),
    (N'ethan.miller91@icloud.com', N'Ethan Miller', N'+1 415-2550-6783', N'United States', 0),
    (N'yui.tanaka@icloud.com', N'Yui Tanaka', N'+81 80-6386-1460', N'Japan', 0),
    (N'haruto.sato@gmail.com', N'Haruto Sato', N'+81 90-7927-8096', N'Japan', 0),
    (N'minjun.kim21@icloud.com', N'Min-jun Kim', N'+82 10-9102-4485', N'South Korea', 0),
    (N'olivia.brown47@gmail.com', N'Olivia Brown', N'+61 466797925', N'Australia', 0),
    (N'lukas.schmidt57@hotmail.com', N'Lukas Schmidt', N'+49 1794469432', N'Germany', 0),
    (N'budi.santoso@gmail.com', N'Budi Santoso', N'+62 813-4457-4202', N'Indonesia', 0),
    (N'seoyeon.lee27@yahoo.com', N'Seo-yeon Lee', N'+82 10-3589-2886', N'South Korea', 0),
    (N'putri.wulandari19@outlook.com', N'Putri Wulandari', N'+62 812-8010-1499', N'Indonesia', 0),
    (N'thomas.evans93@gmail.com', N'Thomas Evans', N'+44 748536141', N'United Kingdom', 0),
    (N'sophie.muller98@yahoo.com', N'Sophie Müller', N'+49 1571767547', N'Germany', 0),
    (N'maria.santos87@yahoo.com', N'Maria Santos', N'+63 917-2760-3359', N'Philippines', 0),
    (N'hao.chen33@gmail.com', N'Hao Chen', N'+86 137-1790-6345', N'China', 0),
    (N'wei.zhang68@gmail.com', N'Wei Zhang', N'+86 138-6667-9947', N'China', 0),
    (N'rachel.koh11@gmail.com', N'Rachel Koh', N'+65 849830184', N'Singapore', 1),
    (N'fang.liu83@yahoo.com', N'Fang Liu', N'+86 139-8412-2782', N'China', 0),
    (N'emily.clarke70@gmail.com', N'Emily Clarke', N'+44 782582637', N'United Kingdom', 1),
    (N'jack.wilson22@icloud.com', N'Jack Wilson', N'+61 462591575', N'Australia', 0),
    (N'jiwoo.park78@gmail.com', N'Ji-woo Park', N'+82 10-1756-2165', N'South Korea', 0),
    (N'ethan.miller@gmail.com', N'Ethan Miller', N'+1 415-6487-3510', N'United States', 0),
    (N'daniel.tan92@gmail.com', N'Daniel Tan', N'+65 972903586', N'Singapore', 0)
) v (Email, Name, Phone, Country, Vip)
WHERE NOT EXISTS (SELECT 1 FROM [User] u WHERE u.Email = v.Email);

DECLARE @hist TABLE (Email NVARCHAR(100), Room NVARCHAR(12), InDay INT, OutDay INT, Status INT, Guests INT, Children INT,
                     Channel NVARCHAR(40), CreatedDay INT, Bk INT NULL, Method INT, Ref NVARCHAR(100), Refund BIT,
                     CancelDay INT NULL, CheckInMin INT NULL, Notes NVARCHAR(1000));
INSERT INTO @hist VALUES
    (N'budi.santoso88@yahoo.com', N'408', -92, -89, 2, 2, 0, N'Online', -97, 101, 1, N'Visa •••• 4242', 0, NULL, 1294, N''),
    (N'pei.chin@gmail.com', N'105', -91, -90, 2, 2, 0, N'Phone', -94, NULL, 1, N'MasterCard •••• 5100 (terminal)', 0, NULL, 917, N''),
    (N'haruto.sato@gmail.com', N'202', -91, -87, 2, 2, 0, N'Direct', -94, NULL, 3, N'Touch ''n Go eWallet', 0, NULL, 956, N''),
    (N'li.yap71@hotmail.com', N'503', -91, -86, 2, 1, 0, N'Direct', -91, NULL, 1, N'MasterCard •••• 5100 (terminal)', 0, NULL, 1079, N'Late arrival around 10 pm.'),
    (N'aiman.ibrahim87@yahoo.com', N'509', -91, -88, 2, 2, 0, N'Online', -100, 101, 1, N'Visa •••• 4242', 0, NULL, 1166, N''),
    (N'rachel.koh24@gmail.com', N'607', -91, -87, 2, 1, 0, N'Online', -100, 102, 1, N'MasterCard •••• 7722', 0, NULL, 1054, N''),
    (N'angeline.gontuk@gmail.com', N'107', -90, -88, 2, 3, 0, N'Direct', -92, NULL, 3, N'Touch ''n Go eWallet', 0, NULL, 952, N'Early check-in if possible.'),
    (N'wen.tan38@icloud.com', N'304', -90, -89, 2, 2, 1, N'Online', -100, 103, 1, N'MasterCard •••• 7722', 0, NULL, 1309, N'Early check-in if possible.'),
    (N'jenny.lajim86@gmail.com', N'606', -90, -88, 2, 1, 0, N'Direct', -92, NULL, 1, N'MasterCard •••• 7722 (terminal)', 0, NULL, 932, N'Celebrating an anniversary.'),
    (N'angeline.kitingan@icloud.com', N'205', -89, -87, 3, 1, 0, N'Online', -100, 104, 1, N'MasterCard •••• 5100', 1, -94, NULL, N''),
    (N'jia.wong92@outlook.com', N'307', -89, -88, 2, 2, 0, N'Online', -100, 105, 1, N'Visa •••• 1881', 0, NULL, 901, N''),
    (N'kok.yap74@outlook.com', N'510', -88, -85, 2, 2, 0, N'Online', -93, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1196, N'Need a cot for our baby.'),
    (N'sofea.zainal1@gmail.com', N'604', -88, -85, 2, 1, 0, N'Direct', -89, NULL, 0, N'', 0, NULL, 1248, N''),
    (N'li.ong87@gmail.com', N'104', -87, -86, 2, 2, 1, N'Online', -99, 101, 1, N'Visa •••• 4242', 0, NULL, 1155, N''),
    (N'imran.aziz4@gmail.com', N'206', -87, -82, 2, 1, 0, N'Direct', -87, NULL, 1, N'MasterCard •••• 4410 (terminal)', 0, NULL, 950, N''),
    (N'xin.goh@icloud.com', N'209', -87, -83, 2, 2, 0, N'Online', -92, 101, 1, N'Visa •••• 1881', 0, NULL, 967, N'High floor please.'),
    (N'xin.wong78@icloud.com', N'210', -87, -84, 2, 3, 0, N'Direct', -89, NULL, 0, N'', 0, NULL, 972, N'Early check-in if possible.'),
    (N'minjun.kim21@icloud.com', N'302', -87, -84, 2, 1, 0, N'Direct', -87, NULL, 0, N'', 0, NULL, 1230, N''),
    (N'siti.othman18@gmail.com', N'306', -87, -84, 2, 3, 1, N'Online', -100, 106, 1, N'MasterCard •••• 5100', 0, NULL, 1223, N''),
    (N'wei.yap86@outlook.com', N'603', -87, -83, 2, 2, 0, N'Online', -100, 107, 1, N'Visa •••• 1881', 0, NULL, 990, N'High floor please.'),
    (N'jack.wilson72@icloud.com', N'202', -86, -84, 2, 2, 0, N'Direct', -88, NULL, 1, N'Visa •••• 9034 (terminal)', 0, NULL, 1149, N'Early check-in if possible.'),
    (N'yui.tanaka@icloud.com', N'207', -86, -82, 2, 1, 0, N'Direct', -88, NULL, 2, N'DuitNow transfer', 0, NULL, 956, N''),
    (N'haziq.rahman96@outlook.com', N'305', -86, -84, 2, 2, 0, N'Online', -92, 102, 1, N'MasterCard •••• 5100', 0, NULL, 1319, N'Need a cot for our baby.'),
    (N'haruto.sato91@yahoo.com', N'404', -86, -84, 3, 2, 0, N'Online', -100, 108, 1, N'Visa •••• 1881', 1, -92, NULL, N''),
    (N'angeline.kitingan@icloud.com', N'608', -86, -85, 2, 2, 0, N'Phone', -87, NULL, 3, N'Touch ''n Go eWallet', 0, NULL, 1128, N'Late arrival around 10 pm.'),
    (N'florence.sigoh95@gmail.com', N'208', -85, -84, 2, 2, 0, N'Online', -100, 109, 1, N'MasterCard •••• 4410', 0, NULL, 908, N'Late arrival around 10 pm.'),
    (N'ravi.rajendran@gmail.com', N'208', -83, -78, 2, 2, 0, N'Online', -95, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1258, N''),
    (N'siti.ismail11@icloud.com', N'304', -83, -82, 3, 2, 0, N'Online', -100, 110, 1, N'Visa •••• 1881', 1, -98, NULL, N'Celebrating an anniversary.'),
    (N'ahmad.ismail80@yahoo.com', N'305', -83, -81, 2, 2, 0, N'Phone', -86, NULL, 3, N'Touch ''n Go eWallet', 0, NULL, 1021, N'Honeymoon trip.'),
    (N'olivia.brown47@gmail.com', N'209', -82, -80, 2, 2, 0, N'Direct', -84, NULL, 1, N'MasterCard •••• 7722 (terminal)', 0, NULL, 1072, N'Need a cot for our baby.'),
    (N'shalini.muthu94@icloud.com', N'407', -82, -79, 2, 3, 1, N'Online', -97, 102, 1, N'Visa •••• 9034', 0, NULL, 1288, N''),
    (N'hui.ng@icloud.com', N'304', -81, -78, 2, 2, 0, N'Online', -100, 111, 1, N'MasterCard •••• 5100', 0, NULL, 1262, N''),
    (N'minjun.kim@gmail.com', N'503', -81, -76, 2, 1, 0, N'Online', -84, 101, 1, N'Visa •••• 9034', 0, NULL, 1224, N'Honeymoon trip.'),
    (N'seoyeon.lee27@yahoo.com', N'509', -81, -79, 2, 3, 0, N'Online', -94, 101, 1, N'Visa •••• 3021', 0, NULL, 1059, N'Celebrating an anniversary.'),
    (N'hao.chen@yahoo.com', N'206', -80, -76, 2, 2, 0, N'Online', -98, 101, 1, N'MasterCard •••• 7722', 0, NULL, 1278, N''),
    (N'hidayah.jaafar45@gmail.com', N'307', -80, -79, 2, 2, 0, N'Online', -92, 103, 1, N'MasterCard •••• 5100', 0, NULL, 1100, N''),
    (N'olivia.brown@icloud.com', N'607', -80, -76, 2, 2, 0, N'Phone', -82, NULL, 0, N'', 0, NULL, 981, N''),
    (N'mojinun.gontuk92@outlook.com', N'310', -79, -77, 2, 2, 0, N'Online', -100, 112, 1, N'MasterCard •••• 4410', 0, NULL, 1247, N''),
    (N'kah.wong83@icloud.com', N'406', -79, -77, 2, 2, 0, N'Online', -100, 113, 1, N'Visa •••• 4242', 0, NULL, 1034, N''),
    (N'emily.clarke51@hotmail.com', N'507', -79, -76, 2, 1, 0, N'Online', -89, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1072, N''),
    (N'hidayah.yusof49@hotmail.com', N'401', -78, -75, 2, 1, 0, N'Phone', -80, NULL, 0, N'', 0, NULL, 1162, N'Early check-in if possible.'),
    (N'emily.clarke70@gmail.com', N'601', -78, -77, 2, 3, 1, N'Online', -99, 102, 1, N'Visa •••• 4242', 0, NULL, 926, N'Early check-in if possible.'),
    (N'imran.rahman88@icloud.com', N'602', -78, -76, 2, 1, 0, N'Online', -80, 101, 1, N'Visa •••• 3021', 0, NULL, 1148, N'Late arrival around 10 pm.'),
    (N'wei.zhang68@gmail.com', N'201', -77, -73, 4, 2, 1, N'Direct', -78, NULL, 1, N'Visa •••• 4242 (terminal)', 0, NULL, NULL, N''),
    (N'shalini.selvam73@gmail.com', N'506', -77, -75, 2, 2, 0, N'Online', -100, 114, 1, N'MasterCard •••• 4410', 0, NULL, 1298, N'Early check-in if possible.'),
    (N'mojinun.gimbang@gmail.com', N'502', -76, -73, 2, 2, 0, N'Direct', -79, NULL, 1, N'Visa •••• 3021 (terminal)', 0, NULL, 977, N''),
    (N'vikram.krishnan@gmail.com', N'103', -75, -73, 2, 2, 0, N'Online', -94, 102, 1, N'MasterCard •••• 4410', 0, NULL, 1287, N'Celebrating an anniversary.'),
    (N'jenny.lajim86@gmail.com', N'305', -75, -74, 2, 2, 1, N'Online', -80, 102, 1, N'MasterCard •••• 4410', 0, NULL, 993, N'Late arrival around 10 pm.'),
    (N'putri.wulandari@hotmail.com', N'408', -75, -74, 2, 2, 0, N'Online', -86, 101, 1, N'Visa •••• 9034', 0, NULL, 1061, N''),
    (N'shalini.raman99@gmail.com', N'605', -75, -73, 2, 2, 1, N'Direct', -77, NULL, 0, N'', 0, NULL, 1179, N'Honeymoon trip.'),
    (N'amirul.hamzah17@outlook.com', N'308', -74, -71, 2, 2, 0, N'Online', -93, 102, 1, N'Visa •••• 4242', 0, NULL, 1117, N'High floor please.'),
    (N'azman.ibrahim92@hotmail.com', N'501', -74, -73, 2, 1, 0, N'Online', -87, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1161, N'Late arrival around 10 pm.'),
    (N'nadia.kamarudin4@gmail.com', N'102', -72, -68, 2, 1, 0, N'Online', -91, 101, 1, N'Visa •••• 1881', 0, NULL, 915, N'Honeymoon trip.'),
    (N'wen.ong70@gmail.com', N'104', -72, -68, 2, 1, 0, N'Direct', -72, NULL, 0, N'', 0, NULL, 1067, N''),
    (N'vikram.rajendran19@yahoo.com', N'110', -72, -67, 2, 2, 0, N'Direct', -72, NULL, 0, N'', 0, NULL, 979, N'Early check-in if possible.'),
    (N'shalini.muthu94@icloud.com', N'406', -71, -68, 2, 3, 0, N'Online', -78, 101, 1, N'Visa •••• 4242', 0, NULL, 905, N'Celebrating an anniversary.'),
    (N'putri.wulandari19@outlook.com', N'407', -71, -66, 2, 1, 0, N'Online', -97, 103, 1, N'MasterCard •••• 5100', 0, NULL, 1242, N'Celebrating an anniversary.'),
    (N'zhi.chan73@icloud.com', N'408', -71, -70, 2, 2, 0, N'Online', -75, 101, 1, N'Visa •••• 3021', 0, NULL, 1038, N'Honeymoon trip.'),
    (N'yong.chong2@gmail.com', N'109', -70, -69, 2, 3, 0, N'Online', -75, 102, 1, N'MasterCard •••• 5100', 0, NULL, 1084, N''),
    (N'fang.liu83@yahoo.com', N'204', -70, -69, 2, 2, 1, N'Direct', -70, NULL, 0, N'', 0, NULL, 1221, N''),
    (N'benedict.majimbun59@yahoo.com', N'402', -70, -67, 2, 1, 0, N'Online', -96, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1063, N'High floor please.'),
    (N'xin.wong78@icloud.com', N'405', -70, -68, 2, 1, 0, N'Online', -81, 101, 1, N'Visa •••• 4242', 0, NULL, 1038, N'Honeymoon trip.'),
    (N'zhi.chan73@icloud.com', N'410', -70, -67, 3, 3, 0, N'Online', -92, 104, 1, N'MasterCard •••• 5100', 1, -88, NULL, N''),
    (N'mei.goh97@outlook.com', N'503', -70, -67, 2, 2, 0, N'Phone', -73, NULL, 1, N'Visa •••• 9034 (terminal)', 0, NULL, 1248, N'Early check-in if possible.'),
    (N'ethan.miller@gmail.com', N'401', -69, -64, 3, 2, 0, N'Direct', -71, NULL, 1, N'Visa •••• 9034 (terminal)', 0, -70, NULL, N'Honeymoon trip.'),
    (N'chee.lau88@icloud.com', N'301', -68, -66, 2, 2, 0, N'Phone', -68, NULL, 2, N'DuitNow transfer', 0, NULL, 1091, N'Early check-in if possible.'),
    (N'seoyeon.lee28@gmail.com', N'307', -66, -64, 2, 3, 2, N'Online', -76, 101, 1, N'MasterCard •••• 7722', 0, NULL, 943, N'Early check-in if possible.'),
    (N'angeline.gontuk@gmail.com', N'110', -65, -60, 2, 3, 1, N'Online', -90, 101, 1, N'Visa •••• 3021', 0, NULL, 1066, N'Early check-in if possible.'),
    (N'daniel.tan@yahoo.com', N'204', -65, -62, 2, 2, 0, N'Direct', -67, NULL, 2, N'DuitNow transfer', 0, NULL, 1255, N'Honeymoon trip.'),
    (N'hui.tan@outlook.com', N'404', -65, -60, 2, 2, 0, N'Online', -82, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1167, N''),
    (N'wen.tan28@gmail.com', N'502', -65, -63, 2, 2, 0, N'Online', -83, 101, 1, N'Visa •••• 1881', 0, NULL, 1181, N''),
    (N'daniel.tan92@gmail.com', N'301', -64, -62, 2, 2, 0, N'Direct', -65, NULL, 1, N'MasterCard •••• 7722 (terminal)', 0, NULL, 1097, N''),
    (N'atiqah.ismail@outlook.com', N'102', -63, -59, 2, 1, 0, N'Online', -90, 102, 1, N'MasterCard •••• 7722', 0, NULL, 1110, N''),
    (N'mei.lim88@icloud.com', N'303', -63, -59, 2, 2, 1, N'Direct', -65, NULL, 0, N'', 0, NULL, 1314, N'Celebrating an anniversary.'),
    (N'lakshmi.subramaniam46@icloud.com', N'506', -63, -58, 2, 3, 0, N'Direct', -63, NULL, 0, N'', 0, NULL, 1216, N'Celebrating an anniversary.'),
    (N'maria.santos@yahoo.com', N'507', -62, -59, 2, 1, 0, N'Online', -71, 101, 1, N'MasterCard •••• 4410', 0, NULL, 988, N'Need a cot for our baby.'),
    (N'yui.tanaka89@gmail.com', N'605', -62, -61, 2, 3, 0, N'Direct', -63, NULL, 3, N'Touch ''n Go eWallet', 0, NULL, 1237, N''),
    (N'jia.chong82@outlook.com', N'208', -61, -58, 2, 3, 0, N'Phone', -64, NULL, 1, N'Visa •••• 3021 (terminal)', 0, NULL, 1140, N''),
    (N'juliana.kitingan95@gmail.com', N'603', -61, -57, 2, 3, 1, N'Online', -64, 101, 1, N'MasterCard •••• 4410', 0, NULL, 1061, N'Late arrival around 10 pm.'),
    (N'thomas.evans78@outlook.com', N'608', -61, -58, 2, 3, 0, N'Online', -65, 101, 1, N'MasterCard •••• 7722', 0, NULL, 1254, N'Late arrival around 10 pm.'),
    (N'haruto.sato91@yahoo.com', N'109', -60, -56, 2, 3, 1, N'Direct', -61, NULL, 0, N'', 0, NULL, 936, N'Need a cot for our baby.'),
    (N'siti.ibrahim@gmail.com', N'209', -60, -58, 2, 4, 1, N'Direct', -63, NULL, 3, N'Touch ''n Go eWallet', 0, NULL, 1148, N''),
    (N'firdaus.rahman92@yahoo.com', N'501', -60, -57, 2, 2, 0, N'Online', -79, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1202, N'Celebrating an anniversary.'),
    (N'nabila.ismail90@icloud.com', N'609', -60, -56, 2, 3, 0, N'Online', -68, 101, 1, N'Visa •••• 1881', 0, NULL, 1010, N''),
    (N'ravi.rajendran@gmail.com', N'101', -59, -56, 3, 2, 0, N'Online', -70, 101, 1, N'MasterCard •••• 5100', 1, -67, NULL, N'Early check-in if possible.'),
    (N'vikram.krishnan@gmail.com', N'201', -59, -57, 2, 2, 0, N'Online', -74, 101, 1, N'Visa •••• 1881', 0, NULL, 936, N''),
    (N'seoyeon.lee27@yahoo.com', N'602', -59, -57, 2, 2, 0, N'Online', -74, 102, 1, N'Visa •••• 4242', 0, NULL, 947, N''),
    (N'hui.wong71@outlook.com', N'503', -58, -53, 2, 2, 0, N'Online', -68, 102, 1, N'MasterCard •••• 5100', 0, NULL, 952, N''),
    (N'angeline.moguring@hotmail.com', N'504', -58, -55, 2, 1, 0, N'Phone', -61, NULL, 0, N'', 0, NULL, 1015, N'Honeymoon trip.'),
    (N'syafiq.rahman@yahoo.com', N'508', -58, -56, 2, 3, 0, N'Online', -68, 103, 1, N'MasterCard •••• 4410', 0, NULL, 1074, N'Late arrival around 10 pm.'),
    (N'benedict.gimbang80@gmail.com', N'305', -57, -55, 2, 2, 0, N'Online', -59, 101, 1, N'Visa •••• 4242', 0, NULL, 1232, N''),
    (N'daniel.tan@yahoo.com', N'309', -57, -56, 2, 4, 2, N'Direct', -59, NULL, 2, N'DuitNow transfer', 0, NULL, 1061, N'High floor please.'),
    (N'naveen.krishnan98@icloud.com', N'404', -57, -55, 2, 2, 0, N'Online', -68, 104, 1, N'Visa •••• 1881', 0, NULL, 948, N''),
    (N'siti.othman18@gmail.com', N'508', -55, -52, 2, 2, 0, N'Online', -60, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1008, N''),
    (N'shalini.selvam73@gmail.com', N'610', -55, -52, 2, 4, 2, N'Phone', -57, NULL, 0, N'', 0, NULL, 1260, N'Celebrating an anniversary.'),
    (N'li.ong87@gmail.com', N'104', -54, -50, 2, 1, 0, N'Direct', -55, NULL, 1, N'MasterCard •••• 5100 (terminal)', 0, NULL, 1305, N'Celebrating an anniversary.'),
    (N'ethan.miller91@icloud.com', N'209', -54, -53, 2, 4, 3, N'Online', -60, 102, 1, N'MasterCard •••• 4410', 0, NULL, 1158, N'High floor please.'),
    (N'mei.lim88@icloud.com', N'502', -54, -52, 3, 1, 0, N'Direct', -55, NULL, 0, N'', 0, -55, NULL, N''),
    (N'firdaus.rahman92@yahoo.com', N'105', -53, -49, 2, 2, 0, N'Direct', -53, NULL, 0, N'', 0, NULL, 1039, N'Need a cot for our baby.'),
    (N'wen.chin@gmail.com', N'208', -52, -50, 2, 3, 0, N'Direct', -54, NULL, 0, N'', 0, NULL, 1220, N''),
    (N'sofea.zainal1@gmail.com', N'509', -52, -49, 4, 1, 0, N'Direct', -54, NULL, 0, N'', 0, NULL, NULL, N'High floor please.'),
    (N'olivia.brown@icloud.com', N'602', -52, -49, 2, 2, 0, N'Online', -54, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1227, N''),
    (N'kok.yap74@outlook.com', N'304', -51, -49, 2, 2, 0, N'Online', -54, 102, 1, N'MasterCard •••• 7722', 0, NULL, 1190, N'Honeymoon trip.'),
    (N'olivia.brown47@gmail.com', N'403', -51, -50, 3, 1, 0, N'Phone', -53, NULL, 2, N'DuitNow transfer', 1, -53, NULL, N'Honeymoon trip.'),
    (N'benedict.moguring81@gmail.com', N'107', -50, -46, 2, 2, 0, N'Online', -56, 101, 1, N'Visa •••• 4242', 0, NULL, 1261, N'Need a cot for our baby.'),
    (N'benedict.sigoh13@icloud.com', N'302', -50, -47, 4, 2, 1, N'Online', -76, 102, 1, N'Visa •••• 3021', 0, NULL, NULL, N'Late arrival around 10 pm.'),
    (N'xin.ong86@gmail.com', N'303', -49, -46, 2, 1, 0, N'Online', -76, 103, 1, N'Visa •••• 9034', 0, NULL, 1291, N'Honeymoon trip.'),
    (N'kok.teo21@gmail.com', N'409', -49, -46, 2, 1, 0, N'Online', -57, 101, 1, N'Visa •••• 4242', 0, NULL, 1033, N'Late arrival around 10 pm.'),
    (N'arjun.nair@gmail.com', N'410', -49, -44, 2, 2, 0, N'Online', -74, 103, 1, N'MasterCard •••• 7722', 0, NULL, 1245, N'Need a cot for our baby.'),
    (N'fang.liu50@gmail.com', N'607', -49, -45, 2, 1, 0, N'Online', -65, 102, 1, N'Visa •••• 1881', 0, NULL, 905, N'Celebrating an anniversary.'),
    (N'anitha.nair@hotmail.com', N'204', -48, -44, 2, 2, 0, N'Online', -56, 102, 1, N'Visa •••• 9034', 0, NULL, 1161, N'High floor please.'),
    (N'imran.zainal95@gmail.com', N'401', -48, -46, 2, 2, 0, N'Online', -60, 103, 1, N'Visa •••• 1881', 0, NULL, 1148, N''),
    (N'hao.chen33@gmail.com', N'501', -48, -46, 2, 1, 0, N'Online', -62, 101, 1, N'Visa •••• 4242', 0, NULL, 948, N''),
    (N'budi.santoso@gmail.com', N'202', -47, -46, 2, 1, 0, N'Online', -53, 101, 1, N'Visa •••• 1881', 0, NULL, 1227, N'Late arrival around 10 pm.'),
    (N'hui.tan@outlook.com', N'301', -47, -44, 2, 1, 0, N'Direct', -50, NULL, 1, N'Visa •••• 3021 (terminal)', 0, NULL, 1229, N''),
    (N'haziq.rahman96@outlook.com', N'609', -47, -46, 2, 2, 0, N'Direct', -50, NULL, 1, N'MasterCard •••• 4410 (terminal)', 0, NULL, 1177, N''),
    (N'jiwoo.park78@gmail.com', N'610', -47, -42, 4, 2, 0, N'Online', -72, 101, 1, N'MasterCard •••• 5100', 0, NULL, NULL, N''),
    (N'juliana.lajim80@gmail.com', N'302', -45, -43, 2, 2, 0, N'Online', -68, 105, 1, N'MasterCard •••• 7722', 0, NULL, 1034, N''),
    (N'jenny.majimbun@icloud.com', N'303', -45, -44, 2, 2, 0, N'Phone', -47, NULL, 0, N'', 0, NULL, 1042, N'Need a cot for our baby.'),
    (N'hui.ng@icloud.com', N'307', -45, -42, 2, 2, 0, N'Online', -61, 101, 1, N'Visa •••• 1881', 0, NULL, 1042, N'High floor please.'),
    (N'wen.ong70@gmail.com', N'602', -45, -43, 2, 2, 1, N'Online', -65, 103, 1, N'MasterCard •••• 5100', 0, NULL, 1293, N''),
    (N'wen.ng@outlook.com', N'205', -44, -41, 2, 2, 0, N'Direct', -45, NULL, 0, N'', 0, NULL, 1030, N'High floor please.'),
    (N'wen.tan38@icloud.com', N'407', -43, -41, 2, 3, 1, N'Phone', -45, NULL, 0, N'', 0, NULL, 926, N'High floor please.'),
    (N'xin.goh@icloud.com', N'609', -42, -40, 2, 2, 0, N'Direct', -45, NULL, 2, N'DuitNow transfer', 0, NULL, 1232, N''),
    (N'siew.lee@gmail.com', N'206', -41, -38, 2, 3, 1, N'Online', -63, 101, 1, N'Visa •••• 3021', 0, NULL, 987, N'Need a cot for our baby.'),
    (N'hidayah.yusof49@hotmail.com', N'606', -41, -36, 2, 2, 0, N'Online', -65, 104, 1, N'Visa •••• 3021', 0, NULL, 1290, N''),
    (N'kah.tan@yahoo.com', N'105', -40, -37, 2, 2, 0, N'Direct', -43, NULL, 0, N'', 0, NULL, 1300, N''),
    (N'farah.ismail88@outlook.com', N'207', -40, -35, 2, 2, 0, N'Phone', -41, NULL, 0, N'', 0, NULL, 1052, N''),
    (N'thomas.evans93@gmail.com', N'305', -40, -35, 2, 2, 0, N'Online', -47, 101, 1, N'Visa •••• 9034', 0, NULL, 1060, N'High floor please.'),
    (N'emily.clarke51@hotmail.com', N'603', -40, -38, 2, 2, 0, N'Online', -69, 101, 1, N'Visa •••• 9034', 0, NULL, 1153, N'High floor please.'),
    (N'yong.chong2@gmail.com', N'110', -39, -37, 2, 3, 1, N'Online', -42, 101, 1, N'Visa •••• 1881', 0, NULL, 1293, N'Early check-in if possible.'),
    (N'minjun.kim@gmail.com', N'310', -39, -37, 4, 2, 0, N'Phone', -41, NULL, 1, N'MasterCard •••• 7722 (terminal)', 0, NULL, NULL, N''),
    (N'azman.ibrahim92@hotmail.com', N'403', -39, -36, 2, 2, 0, N'Online', -66, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1247, N'Celebrating an anniversary.'),
    (N'jack.wilson22@icloud.com', N'108', -38, -37, 2, 3, 1, N'Direct', -40, NULL, 0, N'', 0, NULL, 1158, N''),
    (N'siew.lee@gmail.com', N'209', -38, -34, 4, 2, 0, N'Online', -47, 102, 1, N'Visa •••• 9034', 0, NULL, NULL, N'High floor please.'),
    (N'atiqah.ismail@outlook.com', N'307', -38, -36, 2, 2, 0, N'Phone', -40, NULL, 0, N'', 0, NULL, 1286, N'Celebrating an anniversary.'),
    (N'yui.tanaka89@gmail.com', N'205', -37, -33, 2, 1, 0, N'Direct', -37, NULL, 2, N'DuitNow transfer', 0, NULL, 1103, N''),
    (N'farah.othman9@gmail.com', N'108', -36, -35, 2, 3, 1, N'Phone', -37, NULL, 3, N'Touch ''n Go eWallet', 0, NULL, 974, N'Late arrival around 10 pm.'),
    (N'vikram.rajendran19@yahoo.com', N'608', -35, -33, 2, 2, 0, N'Online', -44, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1077, N'Late arrival around 10 pm.'),
    (N'maria.santos87@yahoo.com', N'202', -34, -31, 3, 2, 0, N'Direct', -35, NULL, 3, N'Touch ''n Go eWallet', 0, -35, NULL, N''),
    (N'azman.abdullah16@outlook.com', N'602', -34, -31, 2, 2, 0, N'Online', -40, 101, 1, N'Visa •••• 4242', 0, NULL, 969, N'Early check-in if possible.'),
    (N'anitha.subramaniam39@gmail.com', N'304', -33, -31, 2, 1, 0, N'Direct', -34, NULL, 0, N'', 0, NULL, 1064, N''),
    (N'yui.tanaka@icloud.com', N'105', -32, -27, 2, 1, 0, N'Online', -42, 102, 1, N'MasterCard •••• 5100', 0, NULL, 1307, N''),
    (N'jia.teo90@gmail.com', N'305', -32, -28, 2, 2, 0, N'Phone', -33, NULL, 2, N'DuitNow transfer', 0, NULL, 1251, N'Need a cot for our baby.'),
    (N'anitha.kumar72@gmail.com', N'508', -32, -30, 2, 2, 0, N'Online', -47, 103, 1, N'MasterCard •••• 4410', 0, NULL, 1234, N''),
    (N'syazwani.zainal91@gmail.com', N'103', -31, -30, 3, 1, 0, N'Phone', -31, NULL, 2, N'DuitNow transfer', 0, -31, NULL, N'Late arrival around 10 pm.'),
    (N'muhammad.aziz35@icloud.com', N'204', -31, -29, 2, 2, 0, N'Online', -34, 101, 1, N'Visa •••• 1881', 0, NULL, 946, N''),
    (N'amirul.hamzah17@outlook.com', N'205', -31, -28, 2, 1, 0, N'Direct', -33, NULL, 0, N'', 0, NULL, 1254, N''),
    (N'lakshmi.subramaniam46@icloud.com', N'402', -31, -29, 2, 2, 0, N'Direct', -31, NULL, 1, N'Visa •••• 9034 (terminal)', 0, NULL, 1130, N''),
    (N'syazwani.kamarudin52@gmail.com', N'201', -29, -27, 2, 2, 0, N'Direct', -32, NULL, 2, N'DuitNow transfer', 0, NULL, 1238, N''),
    (N'rachel.koh11@gmail.com', N'505', -28, -26, 2, 2, 0, N'Online', -32, 101, 1, N'Visa •••• 3021', 0, NULL, 974, N'Late arrival around 10 pm.'),
    (N'wen.ng@outlook.com', N'406', -27, -25, 2, 1, 0, N'Online', -46, 101, 1, N'Visa •••• 9034', 0, NULL, 904, N''),
    (N'amira.zainal89@hotmail.com', N'504', -27, -24, 2, 2, 0, N'Online', -39, 101, 1, N'Visa •••• 4242', 0, NULL, 906, N'Late arrival around 10 pm.'),
    (N'budi.santoso88@yahoo.com', N'604', -27, -23, 3, 2, 1, N'Online', -44, 102, 1, N'Visa •••• 3021', 1, -38, NULL, N''),
    (N'sophie.muller98@yahoo.com', N'204', -26, -21, 3, 2, 1, N'Online', -52, 101, 1, N'Visa •••• 9034', 1, -31, NULL, N'Late arrival around 10 pm.'),
    (N'jiwoo.park96@gmail.com', N'308', -26, -23, 2, 3, 1, N'Online', -39, 102, 1, N'MasterCard •••• 4410', 0, NULL, 1155, N'Celebrating an anniversary.'),
    (N'wen.ng@gmail.com', N'502', -26, -24, 2, 2, 0, N'Direct', -26, NULL, 1, N'Visa •••• 1881 (terminal)', 0, NULL, 1040, N''),
    (N'nabila.ismail90@icloud.com', N'610', -26, -25, 2, 2, 0, N'Online', -54, 103, 1, N'MasterCard •••• 4410', 0, NULL, 1053, N''),
    (N'lukas.schmidt57@hotmail.com', N'202', -25, -23, 4, 2, 1, N'Direct', -27, NULL, 1, N'Visa •••• 1881 (terminal)', 0, NULL, NULL, N'Need a cot for our baby.'),
    (N'imran.aziz30@outlook.com', N'210', -25, -23, 3, 2, 0, N'Online', -36, 101, 1, N'Visa •••• 3021', 1, -33, NULL, N'High floor please.'),
    (N'thomas.evans93@gmail.com', N'301', -25, -20, 2, 2, 1, N'Online', -54, 104, 1, N'MasterCard •••• 4410', 0, NULL, 1293, N'High floor please.'),
    (N'wen.ng@gmail.com', N'305', -25, -23, 2, 1, 0, N'Direct', -28, NULL, 0, N'', 0, NULL, 1149, N'High floor please.'),
    (N'imran.aziz4@gmail.com', N'407', -24, -21, 2, 1, 0, N'Online', -36, 102, 1, N'Visa •••• 4242', 0, NULL, 1155, N''),
    (N'li.yap36@icloud.com', N'206', -23, -18, 2, 2, 0, N'Online', -47, 104, 1, N'MasterCard •••• 4410', 0, NULL, 1273, N''),
    (N'anitha.selvam71@hotmail.com', N'303', -23, -21, 2, 2, 0, N'Direct', -25, NULL, 0, N'', 0, NULL, 974, N'Honeymoon trip.'),
    (N'muhammad.aziz35@icloud.com', N'406', -23, -21, 3, 3, 1, N'Phone', -26, NULL, 1, N'Visa •••• 3021 (terminal)', 1, -26, NULL, N'High floor please.'),
    (N'wei.zhang@icloud.com', N'408', -23, -20, 2, 3, 0, N'Online', -53, 102, 1, N'MasterCard •••• 7722', 0, NULL, 1064, N'Need a cot for our baby.'),
    (N'arjun.gopal@outlook.com', N'409', -22, -19, 2, 3, 0, N'Direct', -24, NULL, 1, N'MasterCard •••• 4410 (terminal)', 0, NULL, 980, N'Honeymoon trip.'),
    (N'kah.tan@yahoo.com', N'108', -21, -18, 2, 2, 0, N'Online', -31, 101, 1, N'Visa •••• 4242', 0, NULL, 1089, N'Late arrival around 10 pm.'),
    (N'wen.chong@yahoo.com', N'410', -21, -19, 2, 3, 1, N'Online', -31, 102, 1, N'Visa •••• 1881', 0, NULL, 1289, N'Need a cot for our baby.'),
    (N'arjun.nair@gmail.com', N'505', -21, -19, 2, 2, 0, N'Phone', -21, NULL, 1, N'Visa •••• 3021 (terminal)', 0, NULL, 1255, N'High floor please.'),
    (N'rizal.hamzah95@gmail.com', N'510', -21, -17, 2, 2, 0, N'Online', -39, 103, 1, N'MasterCard •••• 4410', 0, NULL, 1191, N''),
    (N'mei.ng@hotmail.com', N'603', -21, -16, 2, 2, 0, N'Online', -34, 102, 1, N'Visa •••• 9034', 0, NULL, 1176, N''),
    (N'naveen.krishnan98@icloud.com', N'406', -20, -17, 2, 3, 0, N'Online', -31, 103, 1, N'MasterCard •••• 4410', 0, NULL, 986, N''),
    (N'zulkifli.hamzah71@icloud.com', N'507', -20, -17, 2, 2, 0, N'Online', -48, 101, 1, N'Visa •••• 9034', 0, NULL, 1088, N'Late arrival around 10 pm.'),
    (N'sophie.muller85@gmail.com', N'609', -19, -18, 2, 3, 1, N'Phone', -21, NULL, 2, N'DuitNow transfer', 0, NULL, 990, N''),
    (N'putri.wulandari@hotmail.com', N'109', -18, -16, 2, 2, 0, N'Online', -48, 102, 1, N'Visa •••• 3021', 0, NULL, 1095, N'Late arrival around 10 pm.'),
    (N'ahmad.ismail80@yahoo.com', N'207', -18, -14, 2, 2, 0, N'Online', -29, 101, 1, N'Visa •••• 1881', 0, NULL, 983, N'Late arrival around 10 pm.'),
    (N'siti.salleh@hotmail.com', N'209', -18, -15, 2, 4, 2, N'Online', -36, 103, 1, N'Visa •••• 3021', 0, NULL, 911, N''),
    (N'lukas.schmidt@gmail.com', N'310', -18, -17, 2, 2, 0, N'Phone', -19, NULL, 0, N'', 0, NULL, 1281, N''),
    (N'budi.santoso88@yahoo.com', N'509', -18, -15, 2, 4, 2, N'Direct', -21, NULL, 0, N'', 0, NULL, 1096, N'Late arrival around 10 pm.'),
    (N'pei.chin@gmail.com', N'202', -17, -16, 2, 2, 1, N'Direct', -18, NULL, 1, N'MasterCard •••• 7722 (terminal)', 0, NULL, 1185, N''),
    (N'haruto.sato@gmail.com', N'103', -16, -11, 2, 1, 0, N'Direct', -16, NULL, 1, N'Visa •••• 1881 (terminal)', 0, NULL, 946, N'Late arrival around 10 pm.'),
    (N'li.yap71@hotmail.com', N'309', -15, -12, 2, 3, 2, N'Online', -43, 101, 1, N'Visa •••• 3021', 0, NULL, 1173, N'Honeymoon trip.'),
    (N'aiman.ibrahim87@yahoo.com', N'308', -14, -11, 2, 3, 1, N'Online', -28, 101, 1, N'Visa •••• 9034', 0, NULL, 1001, N''),
    (N'rachel.koh24@gmail.com', N'508', -14, -9, 2, 2, 0, N'Direct', -15, NULL, 0, N'', 0, NULL, 913, N''),
    (N'angeline.gontuk@gmail.com', N'603', -14, -12, 2, 2, 0, N'Online', -17, 101, 1, N'Visa •••• 3021', 0, NULL, 1317, N'High floor please.'),
    (N'wen.tan38@icloud.com', N'608', -14, -12, 2, 3, 1, N'Online', -21, 101, 1, N'MasterCard •••• 4410', 0, NULL, 1187, N'Late arrival around 10 pm.'),
    (N'jenny.lajim86@gmail.com', N'105', -13, -8, 2, 2, 1, N'Direct', -14, NULL, 0, N'', 0, NULL, 1102, N''),
    (N'angeline.kitingan@icloud.com', N'306', -13, -11, 2, 3, 1, N'Online', -30, 101, 1, N'Visa •••• 3021', 0, NULL, 1164, N'Celebrating an anniversary.'),
    (N'jia.wong92@outlook.com', N'402', -13, -11, 3, 2, 0, N'Phone', -16, NULL, 0, N'', 1, -16, NULL, N'Need a cot for our baby.'),
    (N'kok.yap74@outlook.com', N'404', -13, -11, 2, 2, 0, N'Online', -18, 101, 1, N'Visa •••• 4242', 0, NULL, 1001, N'High floor please.'),
    (N'sofea.zainal1@gmail.com', N'610', -13, -12, 2, 3, 0, N'Direct', -16, NULL, 1, N'Visa •••• 3021 (terminal)', 0, NULL, 1229, N'Early check-in if possible.'),
    (N'li.ong87@gmail.com', N'101', -12, -10, 2, 2, 0, N'Direct', -12, NULL, 0, N'', 0, NULL, 1139, N'Late arrival around 10 pm.'),
    (N'imran.aziz4@gmail.com', N'510', -12, -10, 2, 1, 0, N'Online', -18, 102, 1, N'Visa •••• 1881', 0, NULL, 1282, N'Honeymoon trip.'),
    (N'xin.goh@icloud.com', N'403', -11, -10, 2, 2, 0, N'Direct', -14, NULL, 1, N'Visa •••• 9034 (terminal)', 0, NULL, 1183, N'Honeymoon trip.'),
    (N'xin.wong78@icloud.com', N'608', -11, -9, 3, 3, 0, N'Online', -17, 102, 1, N'Visa •••• 3021', 1, -17, NULL, N'Need a cot for our baby.'),
    (N'minjun.kim21@icloud.com', N'605', -10, -5, 2, 3, 2, N'Online', -16, 101, 1, N'Visa •••• 3021', 0, NULL, 1000, N'Need a cot for our baby.'),
    (N'siti.othman18@gmail.com', N'307', -9, -6, 3, 3, 1, N'Direct', -10, NULL, 0, N'', 0, -10, NULL, N'Early check-in if possible.'),
    (N'wei.yap86@outlook.com', N'402', -9, -8, 4, 2, 1, N'Direct', -11, NULL, 0, N'', 0, NULL, NULL, N'Late arrival around 10 pm.'),
    (N'jack.wilson72@icloud.com', N'504', -8, -6, 2, 1, 0, N'Online', -21, 102, 1, N'MasterCard •••• 7722', 0, NULL, 1020, N'Celebrating an anniversary.'),
    (N'yui.tanaka@icloud.com', N'208', -7, -5, 2, 3, 1, N'Direct', -7, NULL, 1, N'Visa •••• 9034 (terminal)', 0, NULL, 973, N'Late arrival around 10 pm.'),
    (N'haziq.rahman96@outlook.com', N'207', -5, -4, 2, 1, 0, N'Direct', -8, NULL, 1, N'MasterCard •••• 7722 (terminal)', 0, NULL, 965, N'Celebrating an anniversary.'),
    (N'haruto.sato91@yahoo.com', N'508', -5, -4, 2, 3, 0, N'Online', -19, 101, 1, N'Visa •••• 4242', 0, NULL, 949, N'Late arrival around 10 pm.'),
    (N'angeline.kitingan@icloud.com', N'107', 6, 10, 0, 2, 0, N'Online', -21, 103, 1, N'MasterCard •••• 5100', 0, NULL, NULL, N''),
    (N'florence.sigoh95@gmail.com', N'603', 7, 10, 0, 3, 1, N'Phone', 3, NULL, 0, N'', 0, NULL, NULL, N'Need a cot for our baby.'),
    (N'ravi.rajendran@gmail.com', N'504', 9, 10, 0, 2, 0, N'Online', 3, 101, 1, N'Visa •••• 4242', 1, 3, NULL, N'Need a cot for our baby.'),
    (N'siti.ismail11@icloud.com', N'407', 11, 13, 0, 2, 0, N'Online', 4, 101, 1, N'Visa •••• 9034', 0, NULL, NULL, N'Late arrival around 10 pm.'),
    (N'ahmad.ismail80@yahoo.com', N'302', 12, 13, 0, 2, 0, N'Online', 7, 101, 1, N'Visa •••• 3021', 0, NULL, NULL, N'High floor please.'),
    (N'olivia.brown47@gmail.com', N'503', 12, 13, 0, 1, 0, N'Direct', 6, NULL, 3, N'Touch ''n Go eWallet', 0, NULL, NULL, N''),
    (N'shalini.muthu94@icloud.com', N'204', 14, 18, 0, 2, 0, N'Phone', 3, NULL, 0, N'', 0, NULL, NULL, N'Honeymoon trip.'),
    (N'hui.ng@icloud.com', N'406', 14, 16, 0, 3, 1, N'Online', -7, 101, 1, N'Visa •••• 1881', 0, NULL, NULL, N''),
    (N'minjun.kim@gmail.com', N'502', 14, 17, 0, 1, 0, N'Online', -3, 101, 1, N'Visa •••• 9034', 0, NULL, NULL, N'Need a cot for our baby.'),
    (N'seoyeon.lee27@yahoo.com', N'505', 14, 16, 0, 2, 0, N'Direct', 4, NULL, 0, N'', 1, 13, NULL, N'High floor please.'),
    (N'hao.chen@yahoo.com', N'104', 16, 20, 0, 2, 0, N'Online', 0, 101, 1, N'Visa •••• 4242', 0, NULL, NULL, N''),
    (N'hidayah.jaafar45@gmail.com', N'210', 16, 17, 0, 2, 0, N'Direct', 7, NULL, 0, N'', 0, NULL, NULL, N'Late arrival around 10 pm.'),
    (N'olivia.brown@icloud.com', N'209', 17, 19, 0, 3, 1, N'Phone', 7, NULL, 0, N'', 0, NULL, NULL, N''),
    (N'mojinun.gontuk92@outlook.com', N'103', 19, 21, 0, 2, 0, N'Online', -7, 102, 1, N'Visa •••• 3021', 0, NULL, NULL, N'High floor please.'),
    (N'kah.wong83@icloud.com', N'108', 20, 22, 0, 2, 0, N'Phone', 2, NULL, 2, N'DuitNow transfer', 0, NULL, NULL, N''),
    (N'emily.clarke51@hotmail.com', N'501', 20, 22, 0, 2, 0, N'Phone', 12, NULL, 0, N'', 1, 20, NULL, N''),
    (N'hidayah.yusof49@hotmail.com', N'603', 21, 23, 0, 3, 0, N'Direct', 9, NULL, 1, N'Visa •••• 1881 (terminal)', 0, NULL, NULL, N''),
    (N'emily.clarke70@gmail.com', N'607', 23, 25, 0, 1, 0, N'Online', 4, 102, 1, N'Visa •••• 9034', 0, NULL, NULL, N''),
    (N'imran.rahman88@icloud.com', N'410', 26, 28, 0, 2, 0, N'Online', 23, 101, 1, N'Visa •••• 1881', 0, NULL, NULL, N'Late arrival around 10 pm.'),
    (N'wei.zhang68@gmail.com', N'601', 27, 31, 0, 3, 1, N'Online', 21, 101, 1, N'MasterCard •••• 4410', 0, NULL, NULL, N'High floor please.'),
    (N'shalini.selvam73@gmail.com', N'107', 30, 32, 0, 1, 0, N'Phone', 10, NULL, 1, N'Visa •••• 4242 (terminal)', 0, NULL, NULL, N''),
    (N'mojinun.gimbang@gmail.com', N'208', 30, 32, 0, 2, 1, N'Online', 23, 102, 1, N'Visa •••• 3021', 1, 23, NULL, N''),
    (N'vikram.krishnan@gmail.com', N'309', 31, 32, 0, 2, 0, N'Direct', 19, NULL, 1, N'Visa •••• 1881 (terminal)', 0, NULL, NULL, N''),
    (N'jenny.lajim86@gmail.com', N'207', 32, 34, 0, 3, 0, N'Online', 30, 101, 1, N'Visa •••• 9034', 0, NULL, NULL, N''),
    (N'putri.wulandari@hotmail.com', N'309', 32, 33, 0, 3, 0, N'Phone', 19, NULL, 0, N'', 0, NULL, NULL, N'Celebrating an anniversary.'),
    (N'shalini.raman99@gmail.com', N'109', 33, 35, 0, 2, 0, N'Online', 4, 103, 1, N'Visa •••• 9034', 0, NULL, NULL, N'Early check-in if possible.'),
    (N'amirul.hamzah17@outlook.com', N'401', 36, 38, 0, 2, 0, N'Online', 7, 102, 1, N'Visa •••• 3021', 0, NULL, NULL, N'Need a cot for our baby.'),
    (N'azman.ibrahim92@hotmail.com', N'509', 40, 42, 0, 2, 0, N'Online', 13, 101, 1, N'MasterCard •••• 5100', 0, NULL, NULL, N''),
    (N'budi.santoso88@yahoo.com', N'108', -92, -89, 2, 2, 0, N'Online', -97, 101, 1, N'Visa •••• 4242', 0, NULL, 1294, N''),
    (N'aiman.ibrahim87@yahoo.com', N'109', -91, -88, 2, 2, 0, N'Online', -100, 101, 1, N'Visa •••• 4242', 0, NULL, 1166, N''),
    (N'rachel.koh24@gmail.com', N'110', -91, -87, 2, 2, 0, N'Online', -100, 102, 1, N'MasterCard •••• 7722', 0, NULL, 1054, N''),
    (N'wen.tan38@icloud.com', N'101', -90, -89, 2, 2, 0, N'Online', -100, 103, 1, N'MasterCard •••• 7722', 0, NULL, 1309, N''),
    (N'jia.wong92@outlook.com', N'106', -89, -88, 2, 2, 0, N'Online', -100, 105, 1, N'Visa •••• 1881', 0, NULL, 901, N''),
    (N'kok.yap74@outlook.com', N'108', -88, -85, 2, 2, 0, N'Online', -93, 101, 1, N'MasterCard •••• 5100', 0, NULL, 1196, N''),
    (N'li.ong87@gmail.com', N'101', -87, -86, 2, 2, 0, N'Online', -99, 101, 1, N'Visa •••• 4242', 0, NULL, 1155, N''),
    (N'xin.goh@icloud.com', N'109', -87, -83, 2, 2, 0, N'Online', -92, 101, 1, N'Visa •••• 1881', 0, NULL, 967, N''),
    (N'siti.othman18@gmail.com', N'106', -87, -84, 2, 2, 0, N'Online', -100, 106, 1, N'MasterCard •••• 5100', 0, NULL, 1223, N''),
    (N'wei.yap86@outlook.com', N'107', -87, -83, 2, 2, 0, N'Online', -100, 107, 1, N'Visa •••• 1881', 0, NULL, 990, N'');

INSERT INTO Reservations (CustomerEmail, RoomId, CheckIn, CheckOut, ActualCheckOut, Guests, Children, NightlyRateCents, Status,
                          Channel, Notes, CreatedOn, BookingRef, CheckedInAt, ReadySeen, Version)
SELECT h.Email, r.Id, DATEADD(DAY, h.InDay, @today), DATEADD(DAY, h.OutDay, @today),
       CASE WHEN h.Status = 2 THEN DATEADD(DAY, h.OutDay, @today) END,
       h.Guests, h.Children, t.NightlyRateCents, h.Status, h.Channel, h.Notes, DATEADD(DAY, h.CreatedDay, @today),
       CASE WHEN h.Bk IS NULL THEN NULL ELSE 'BK-' + FORMAT(DATEADD(DAY, h.CreatedDay, @today), 'yyMMdd') + '-' + CAST(h.Bk AS NVARCHAR(3)) END,
       CASE WHEN h.CheckInMin IS NULL THEN NULL ELSE DATEADD(MINUTE, h.CheckInMin, CAST(DATEADD(DAY, h.InDay, @today) AS DATETIME2)) END,
       CASE WHEN h.Channel = 'Online' AND h.Status = 0 THEN 0 ELSE 1 END, NEWID()
FROM @hist h
JOIN Rooms r ON r.Number = h.Room
JOIN RoomTypes t ON t.Id = r.RoomTypeId;

-- each sample stay with its row in @hist (email + room + arrival day is unique)
DECLARE @link TABLE (ResId INT, InvId INT NULL, Status INT, Method INT, Ref NVARCHAR(100), Refund BIT, CancelDay INT NULL, CreatedDay INT, InDay INT, OutDay INT, Room NVARCHAR(12));
INSERT INTO @link (ResId, Status, Method, Ref, Refund, CancelDay, CreatedDay, InDay, OutDay, Room)
SELECT v.Id, h.Status, h.Method, h.Ref, h.Refund, h.CancelDay, h.CreatedDay, h.InDay, h.OutDay, h.Room
FROM @hist h
JOIN Rooms r ON r.Number = h.Room
JOIN Reservations v ON v.CustomerEmail = h.Email AND v.RoomId = r.Id AND v.CheckIn = DATEADD(DAY, h.InDay, @today);

INSERT INTO Invoices (ReservationId, CustomerEmail, IssuedOn, DueOn, RoomDescription, Nights, NightlyRateCents, CheckIn, CheckOut, IsCancelled, Version)
SELECT v.Id, v.CustomerEmail, v.CreatedOn, v.CheckOut, t.Name + ' ' + r.Number, DATEDIFF(DAY, v.CheckIn, v.CheckOut), v.NightlyRateCents,
       v.CheckIn, v.CheckOut, CASE WHEN l.Status = 3 THEN 1 ELSE 0 END, NEWID()
FROM @link l
JOIN Reservations v ON v.Id = l.ResId
JOIN Rooms r ON r.Id = v.RoomId
JOIN RoomTypes t ON t.Id = r.RoomTypeId;

UPDATE l SET l.InvId = i.Id FROM @link l JOIN Invoices i ON i.ReservationId = l.ResId;

-- paid in full: online when booking, walk-ins and phone bookings at check-in (no-shows paid ahead)
INSERT INTO Transactions (InvoiceId, Kind, AmountCents, Method, RecordedOn, Reference, Notes, OriginalPaymentId, RequestId, IsImported)
SELECT l.InvId, 0, i.Nights * i.NightlyRateCents, l.Method,
       DATEADD(DAY, CASE WHEN l.Method = 1 AND l.Ref NOT LIKE '%terminal%' THEN l.CreatedDay WHEN l.Status IN (3, 4) THEN l.CreatedDay ELSE l.InDay END, @today),
       l.Ref,
       CASE WHEN l.Method = 1 AND l.Ref NOT LIKE '%terminal%' THEN N'Paid online when booking.' ELSE N'Paid at the front desk.' END,
       NULL, NEWID(), 0
FROM @link l
JOIN Invoices i ON i.Id = l.InvId;

-- free cancellations: refunded in full to the same card / account
INSERT INTO Transactions (InvoiceId, Kind, AmountCents, Method, RecordedOn, Reference, Notes, OriginalPaymentId, RequestId, IsImported)
SELECT l.InvId, 1, p.AmountCents, p.Method, DATEADD(DAY, l.CancelDay, @today), p.Reference, N'Free cancellation.', p.Id, NEWID(), 0
FROM @link l
JOIN Transactions p ON p.InvoiceId = l.InvId AND p.Kind = 0
WHERE l.Status = 3 AND l.Refund = 1;

INSERT INTO InvoiceEvents (InvoiceId, RecordedOn, Description)
SELECT l.InvId, DATEADD(DAY, l.CreatedDay, @today), N'Invoice created and paid.' FROM @link l;
INSERT INTO InvoiceEvents (InvoiceId, RecordedOn, Description)
SELECT l.InvId, DATEADD(DAY, l.OutDay, @today), N'Checked out, room ' + l.Room + N'.' FROM @link l WHERE l.Status = 2;
INSERT INTO InvoiceEvents (InvoiceId, RecordedOn, Description)
SELECT l.InvId, DATEADD(DAY, l.CancelDay, @today),
       CASE WHEN l.Refund = 1 THEN N'Cancelled by the guest, full refund.' ELSE N'Cancelled by the guest after the free cancellation time, no refund.' END
FROM @link l WHERE l.Status = 3;
INSERT INTO InvoiceEvents (InvoiceId, RecordedOn, Description)
SELECT l.InvId, DATEADD(DAY, l.OutDay, @today), N'No-show: the guest never checked in.' FROM @link l WHERE l.Status = 4;

DECLARE @adj TABLE (Room NVARCHAR(12), InDay INT, Descr NVARCHAR(200), Cents BIGINT);
INSERT INTO @adj VALUES
    (N'408', -92, N'Extra towels set', 1500),
    (N'202', -91, N'Laundry express', 4000),
    (N'509', -91, N'Lost key card', 3000),
    (N'607', -91, N'Extra towels set', 1500),
    (N'304', -90, N'Minibar', 6100),
    (N'510', -88, N'Minibar', 5400),
    (N'604', -88, N'Laundry express', 3000),
    (N'104', -87, N'Minibar', 2000),
    (N'209', -87, N'Lost key card', 3000),
    (N'306', -87, N'Lost key card', 3000),
    (N'202', -86, N'Minibar', 2500),
    (N'207', -86, N'Late check-out (1 pm)', 10000),
    (N'305', -86, N'Minibar', 4900),
    (N'608', -86, N'Lost key card', 3000),
    (N'208', -85, N'Laundry express', 3700),
    (N'208', -83, N'Late check-out (1 pm)', 10000),
    (N'209', -82, N'Laundry express', 3400),
    (N'304', -81, N'Late check-out (1 pm)', 10000),
    (N'307', -80, N'Late check-out (1 pm)', 10000),
    (N'607', -80, N'Laundry express', 3100),
    (N'310', -79, N'Extra towels set', 1500),
    (N'507', -79, N'Late check-out (1 pm)', 10000),
    (N'602', -78, N'Minibar', 6400),
    (N'506', -77, N'Extra towels set', 1500),
    (N'502', -76, N'Minibar', 6200),
    (N'305', -75, N'Late check-out (1 pm)', 10000),
    (N'408', -75, N'Extra towels set', 1500),
    (N'501', -74, N'Extra towels set', 1500),
    (N'110', -72, N'Lost key card', 3000),
    (N'407', -71, N'Lost key card', 3000),
    (N'408', -71, N'Late check-out (1 pm)', 10000),
    (N'109', -70, N'Lost key card', 3000),
    (N'503', -70, N'Late check-out (1 pm)', 10000),
    (N'301', -68, N'Lost key card', 3000),
    (N'110', -65, N'Minibar', 3500),
    (N'102', -63, N'Minibar', 1800),
    (N'605', -62, N'Extra towels set', 1500),
    (N'208', -61, N'Lost key card', 3000),
    (N'603', -61, N'Lost key card', 3000),
    (N'608', -61, N'Lost key card', 3000),
    (N'109', -60, N'Extra towels set', 1500),
    (N'609', -60, N'Laundry express', 3300),
    (N'503', -58, N'Lost key card', 3000),
    (N'305', -57, N'Late check-out (1 pm)', 10000),
    (N'309', -57, N'Minibar', 3600),
    (N'404', -57, N'Extra towels set', 1500),
    (N'508', -55, N'Lost key card', 3000),
    (N'610', -55, N'Extra towels set', 1500),
    (N'107', -50, N'Late check-out (1 pm)', 10000),
    (N'409', -49, N'Laundry express', 3500),
    (N'410', -49, N'Laundry express', 3100),
    (N'607', -49, N'Extra towels set', 1500),
    (N'204', -48, N'Extra towels set', 1500),
    (N'401', -48, N'Extra towels set', 1500),
    (N'202', -47, N'Minibar', 2200),
    (N'301', -47, N'Lost key card', 3000),
    (N'609', -47, N'Extra towels set', 1500),
    (N'303', -45, N'Late check-out (1 pm)', 10000),
    (N'307', -45, N'Late check-out (1 pm)', 10000),
    (N'205', -44, N'Late check-out (1 pm)', 10000),
    (N'609', -42, N'Minibar', 3700),
    (N'206', -41, N'Late check-out (1 pm)', 10000),
    (N'606', -41, N'Minibar', 6100),
    (N'207', -40, N'Laundry express', 2600),
    (N'110', -39, N'Minibar', 4100),
    (N'403', -39, N'Lost key card', 3000),
    (N'205', -37, N'Lost key card', 3000),
    (N'108', -36, N'Late check-out (1 pm)', 10000),
    (N'602', -34, N'Extra towels set', 1500),
    (N'105', -32, N'Late check-out (1 pm)', 10000),
    (N'508', -32, N'Late check-out (1 pm)', 10000),
    (N'402', -31, N'Laundry express', 2900),
    (N'505', -28, N'Late check-out (1 pm)', 10000),
    (N'406', -27, N'Extra towels set', 1500),
    (N'504', -27, N'Lost key card', 3000),
    (N'308', -26, N'Late check-out (1 pm)', 10000),
    (N'502', -26, N'Minibar', 3100),
    (N'610', -26, N'Lost key card', 3000),
    (N'301', -25, N'Minibar', 2000),
    (N'206', -23, N'Lost key card', 3000),
    (N'410', -21, N'Lost key card', 3000),
    (N'510', -21, N'Late check-out (1 pm)', 10000),
    (N'603', -21, N'Lost key card', 3000),
    (N'609', -19, N'Minibar', 1900),
    (N'207', -18, N'Minibar', 2200),
    (N'310', -18, N'Extra towels set', 1500),
    (N'103', -16, N'Laundry express', 3000),
    (N'608', -14, N'Lost key card', 3000),
    (N'105', -13, N'Laundry express', 3300),
    (N'306', -13, N'Laundry express', 3500),
    (N'404', -13, N'Lost key card', 3000),
    (N'610', -13, N'Extra towels set', 1500),
    (N'510', -12, N'Late check-out (1 pm)', 10000),
    (N'605', -10, N'Extra towels set', 1500),
    (N'504', -8, N'Laundry express', 3200),
    (N'508', -5, N'Laundry express', 3600),
    (N'101', -90, N'Late check-out (1 pm)', 10000),
    (N'106', -89, N'Extra towels set', 1500),
    (N'107', -87, N'Extra towels set', 1500);

INSERT INTO Adjustments (InvoiceId, Description, AmountCents, RecordedOn)
SELECT l.InvId, a.Descr, a.Cents, DATEADD(DAY, l.OutDay, @today)
FROM @adj a JOIN @link l ON l.Room = a.Room AND l.InDay = a.InDay;
INSERT INTO Transactions (InvoiceId, Kind, AmountCents, Method, RecordedOn, Reference, Notes, OriginalPaymentId, RequestId, IsImported)
SELECT l.InvId, 0, a.Cents, 0, DATEADD(DAY, l.OutDay, @today), N'', N'Extra charges paid at check-out.', NULL, NEWID(), 0
FROM @adj a JOIN @link l ON l.Room = a.Room AND l.InDay = a.InDay;

DECLARE @act TABLE (DayOff INT, MinOff INT, Title NVARCHAR(100), Detail NVARCHAR(400), Actor NVARCHAR(100));
INSERT INTO @act VALUES
    (-97, 609, N'Online booking', N'Room booked online for -92', N'budi.santoso88@yahoo.com'),
    (-100, 1043, N'Online booking', N'Room booked online for -91', N'aiman.ibrahim87@yahoo.com'),
    (-100, 903, N'Online booking', N'Room booked online for -91', N'rachel.koh24@gmail.com'),
    (-100, 1190, N'Online booking', N'Room booked online for -90', N'wen.tan38@icloud.com'),
    (-100, 793, N'Online booking', N'Room booked online for -89', N'angeline.kitingan@icloud.com'),
    (-100, 506, N'Online booking', N'Room booked online for -89', N'jia.wong92@outlook.com'),
    (-93, 788, N'Online booking', N'Room booked online for -88', N'kok.yap74@outlook.com'),
    (-99, 1126, N'Online booking', N'Room booked online for -87', N'li.ong87@gmail.com'),
    (-92, 1247, N'Online booking', N'Room booked online for -87', N'xin.goh@icloud.com'),
    (-100, 1013, N'Online booking', N'Room booked online for -87', N'siti.othman18@gmail.com'),
    (-100, 878, N'Online booking', N'Room booked online for -87', N'wei.yap86@outlook.com'),
    (-92, 1201, N'Online booking', N'Room booked online for -86', N'haziq.rahman96@outlook.com'),
    (-100, 824, N'Online booking', N'Room booked online for -86', N'haruto.sato91@yahoo.com'),
    (-100, 785, N'Online booking', N'Room booked online for -85', N'florence.sigoh95@gmail.com'),
    (-95, 1174, N'Online booking', N'Room booked online for -83', N'ravi.rajendran@gmail.com'),
    (-100, 1125, N'Online booking', N'Room booked online for -83', N'siti.ismail11@icloud.com'),
    (-97, 1373, N'Online booking', N'Room booked online for -82', N'shalini.muthu94@icloud.com'),
    (-100, 932, N'Online booking', N'Room booked online for -81', N'hui.ng@icloud.com'),
    (-84, 615, N'Online booking', N'Room booked online for -81', N'minjun.kim@gmail.com'),
    (-94, 491, N'Online booking', N'Room booked online for -81', N'seoyeon.lee27@yahoo.com'),
    (-98, 1031, N'Online booking', N'Room booked online for -80', N'hao.chen@yahoo.com'),
    (-92, 1234, N'Online booking', N'Room booked online for -80', N'hidayah.jaafar45@gmail.com'),
    (-100, 960, N'Online booking', N'Room booked online for -79', N'mojinun.gontuk92@outlook.com'),
    (-100, 915, N'Online booking', N'Room booked online for -79', N'kah.wong83@icloud.com'),
    (-89, 900, N'Online booking', N'Room booked online for -79', N'emily.clarke51@hotmail.com'),
    (-99, 1053, N'Online booking', N'Room booked online for -78', N'emily.clarke70@gmail.com'),
    (-80, 1305, N'Online booking', N'Room booked online for -78', N'imran.rahman88@icloud.com'),
    (-100, 886, N'Online booking', N'Room booked online for -77', N'shalini.selvam73@gmail.com'),
    (-94, 807, N'Online booking', N'Room booked online for -75', N'vikram.krishnan@gmail.com'),
    (-80, 523, N'Online booking', N'Room booked online for -75', N'jenny.lajim86@gmail.com'),
    (-86, 914, N'Online booking', N'Room booked online for -75', N'putri.wulandari@hotmail.com'),
    (-93, 1025, N'Online booking', N'Room booked online for -74', N'amirul.hamzah17@outlook.com'),
    (-87, 614, N'Online booking', N'Room booked online for -74', N'azman.ibrahim92@hotmail.com'),
    (-91, 917, N'Online booking', N'Room booked online for -72', N'nadia.kamarudin4@gmail.com'),
    (-78, 1166, N'Online booking', N'Room booked online for -71', N'shalini.muthu94@icloud.com'),
    (-97, 521, N'Online booking', N'Room booked online for -71', N'putri.wulandari19@outlook.com'),
    (-75, 516, N'Online booking', N'Room booked online for -71', N'zhi.chan73@icloud.com'),
    (-75, 920, N'Online booking', N'Room booked online for -70', N'yong.chong2@gmail.com'),
    (-96, 1046, N'Online booking', N'Room booked online for -70', N'benedict.majimbun59@yahoo.com'),
    (-81, 892, N'Online booking', N'Room booked online for -70', N'xin.wong78@icloud.com'),
    (-92, 693, N'Online booking', N'Room booked online for -70', N'zhi.chan73@icloud.com'),
    (-76, 514, N'Online booking', N'Room booked online for -66', N'seoyeon.lee28@gmail.com'),
    (-90, 1337, N'Online booking', N'Room booked online for -65', N'angeline.gontuk@gmail.com'),
    (-82, 600, N'Online booking', N'Room booked online for -65', N'hui.tan@outlook.com'),
    (-83, 1295, N'Online booking', N'Room booked online for -65', N'wen.tan28@gmail.com'),
    (-90, 1357, N'Online booking', N'Room booked online for -63', N'atiqah.ismail@outlook.com'),
    (-71, 682, N'Online booking', N'Room booked online for -62', N'maria.santos@yahoo.com'),
    (-64, 780, N'Online booking', N'Room booked online for -61', N'juliana.kitingan95@gmail.com'),
    (-65, 702, N'Online booking', N'Room booked online for -61', N'thomas.evans78@outlook.com'),
    (-79, 1285, N'Online booking', N'Room booked online for -60', N'firdaus.rahman92@yahoo.com'),
    (-68, 1277, N'Online booking', N'Room booked online for -60', N'nabila.ismail90@icloud.com'),
    (-70, 842, N'Online booking', N'Room booked online for -59', N'ravi.rajendran@gmail.com'),
    (-74, 1158, N'Online booking', N'Room booked online for -59', N'vikram.krishnan@gmail.com'),
    (-74, 786, N'Online booking', N'Room booked online for -59', N'seoyeon.lee27@yahoo.com'),
    (-68, 1259, N'Online booking', N'Room booked online for -58', N'hui.wong71@outlook.com'),
    (-68, 781, N'Online booking', N'Room booked online for -58', N'syafiq.rahman@yahoo.com'),
    (-59, 827, N'Online booking', N'Room booked online for -57', N'benedict.gimbang80@gmail.com'),
    (-68, 916, N'Online booking', N'Room booked online for -57', N'naveen.krishnan98@icloud.com'),
    (-60, 1141, N'Online booking', N'Room booked online for -55', N'siti.othman18@gmail.com'),
    (-60, 979, N'Online booking', N'Room booked online for -54', N'ethan.miller91@icloud.com'),
    (-54, 649, N'Online booking', N'Room booked online for -52', N'olivia.brown@icloud.com'),
    (-54, 1260, N'Online booking', N'Room booked online for -51', N'kok.yap74@outlook.com'),
    (-56, 899, N'Online booking', N'Room booked online for -50', N'benedict.moguring81@gmail.com'),
    (-76, 1213, N'Online booking', N'Room booked online for -50', N'benedict.sigoh13@icloud.com'),
    (-76, 1267, N'Online booking', N'Room booked online for -49', N'xin.ong86@gmail.com'),
    (-57, 1053, N'Online booking', N'Room booked online for -49', N'kok.teo21@gmail.com'),
    (-74, 1128, N'Online booking', N'Room booked online for -49', N'arjun.nair@gmail.com'),
    (-65, 1043, N'Online booking', N'Room booked online for -49', N'fang.liu50@gmail.com'),
    (-56, 1141, N'Online booking', N'Room booked online for -48', N'anitha.nair@hotmail.com'),
    (-60, 1241, N'Online booking', N'Room booked online for -48', N'imran.zainal95@gmail.com'),
    (-62, 560, N'Online booking', N'Room booked online for -48', N'hao.chen33@gmail.com'),
    (-53, 989, N'Online booking', N'Room booked online for -47', N'budi.santoso@gmail.com'),
    (-72, 538, N'Online booking', N'Room booked online for -47', N'jiwoo.park78@gmail.com'),
    (-68, 722, N'Online booking', N'Room booked online for -45', N'juliana.lajim80@gmail.com'),
    (-61, 922, N'Online booking', N'Room booked online for -45', N'hui.ng@icloud.com'),
    (-65, 914, N'Online booking', N'Room booked online for -45', N'wen.ong70@gmail.com'),
    (-63, 1244, N'Online booking', N'Room booked online for -41', N'siew.lee@gmail.com'),
    (-65, 568, N'Online booking', N'Room booked online for -41', N'hidayah.yusof49@hotmail.com'),
    (-47, 669, N'Online booking', N'Room booked online for -40', N'thomas.evans93@gmail.com'),
    (-69, 1274, N'Online booking', N'Room booked online for -40', N'emily.clarke51@hotmail.com'),
    (-42, 713, N'Online booking', N'Room booked online for -39', N'yong.chong2@gmail.com'),
    (-66, 1293, N'Online booking', N'Room booked online for -39', N'azman.ibrahim92@hotmail.com'),
    (-47, 1044, N'Online booking', N'Room booked online for -38', N'siew.lee@gmail.com'),
    (-44, 1171, N'Online booking', N'Room booked online for -35', N'vikram.rajendran19@yahoo.com'),
    (-40, 1319, N'Online booking', N'Room booked online for -34', N'azman.abdullah16@outlook.com'),
    (-42, 685, N'Online booking', N'Room booked online for -32', N'yui.tanaka@icloud.com'),
    (-47, 1079, N'Online booking', N'Room booked online for -32', N'anitha.kumar72@gmail.com'),
    (-34, 1159, N'Online booking', N'Room booked online for -31', N'muhammad.aziz35@icloud.com'),
    (-32, 598, N'Online booking', N'Room booked online for -28', N'rachel.koh11@gmail.com'),
    (-46, 484, N'Online booking', N'Room booked online for -27', N'wen.ng@outlook.com'),
    (-39, 877, N'Online booking', N'Room booked online for -27', N'amira.zainal89@hotmail.com'),
    (-44, 736, N'Online booking', N'Room booked online for -27', N'budi.santoso88@yahoo.com'),
    (-52, 719, N'Online booking', N'Room booked online for -26', N'sophie.muller98@yahoo.com'),
    (-39, 573, N'Online booking', N'Room booked online for -26', N'jiwoo.park96@gmail.com'),
    (-54, 710, N'Online booking', N'Room booked online for -26', N'nabila.ismail90@icloud.com'),
    (-36, 1266, N'Online booking', N'Room booked online for -25', N'imran.aziz30@outlook.com'),
    (-54, 660, N'Online booking', N'Room booked online for -25', N'thomas.evans93@gmail.com'),
    (-36, 1092, N'Online booking', N'Room booked online for -24', N'imran.aziz4@gmail.com'),
    (-47, 672, N'Online booking', N'Room booked online for -23', N'li.yap36@icloud.com'),
    (-53, 1038, N'Online booking', N'Room booked online for -23', N'wei.zhang@icloud.com'),
    (-31, 1250, N'Online booking', N'Room booked online for -21', N'kah.tan@yahoo.com'),
    (-31, 985, N'Online booking', N'Room booked online for -21', N'wen.chong@yahoo.com'),
    (-39, 511, N'Online booking', N'Room booked online for -21', N'rizal.hamzah95@gmail.com'),
    (-34, 736, N'Online booking', N'Room booked online for -21', N'mei.ng@hotmail.com'),
    (-31, 1272, N'Online booking', N'Room booked online for -20', N'naveen.krishnan98@icloud.com'),
    (-48, 1154, N'Online booking', N'Room booked online for -20', N'zulkifli.hamzah71@icloud.com'),
    (-48, 1050, N'Online booking', N'Room booked online for -18', N'putri.wulandari@hotmail.com'),
    (-29, 672, N'Online booking', N'Room booked online for -18', N'ahmad.ismail80@yahoo.com'),
    (-36, 1105, N'Online booking', N'Room booked online for -18', N'siti.salleh@hotmail.com'),
    (-43, 1105, N'Online booking', N'Room booked online for -15', N'li.yap71@hotmail.com'),
    (-28, 985, N'Online booking', N'Room booked online for -14', N'aiman.ibrahim87@yahoo.com'),
    (-17, 499, N'Online booking', N'Room booked online for -14', N'angeline.gontuk@gmail.com'),
    (-21, 1072, N'Online booking', N'Room booked online for -14', N'wen.tan38@icloud.com'),
    (-30, 688, N'Online booking', N'Room booked online for -13', N'angeline.kitingan@icloud.com'),
    (-18, 1343, N'Online booking', N'Room booked online for -13', N'kok.yap74@outlook.com'),
    (-18, 960, N'Online booking', N'Room booked online for -12', N'imran.aziz4@gmail.com'),
    (-17, 749, N'Online booking', N'Room booked online for -11', N'xin.wong78@icloud.com'),
    (-16, 1090, N'Online booking', N'Room booked online for -10', N'minjun.kim21@icloud.com'),
    (-21, 1298, N'Online booking', N'Room booked online for -8', N'jack.wilson72@icloud.com'),
    (-19, 917, N'Online booking', N'Room booked online for -5', N'haruto.sato91@yahoo.com'),
    (-21, 749, N'Online booking', N'Room booked online for 6', N'angeline.kitingan@icloud.com'),
    (3, 595, N'Online booking', N'Room booked online for 9', N'ravi.rajendran@gmail.com'),
    (4, 1077, N'Online booking', N'Room booked online for 11', N'siti.ismail11@icloud.com'),
    (7, 1063, N'Online booking', N'Room booked online for 12', N'ahmad.ismail80@yahoo.com'),
    (-7, 841, N'Online booking', N'Room booked online for 14', N'hui.ng@icloud.com'),
    (-3, 1113, N'Online booking', N'Room booked online for 14', N'minjun.kim@gmail.com'),
    (0, 717, N'Online booking', N'Room booked online for 16', N'hao.chen@yahoo.com'),
    (-7, 562, N'Online booking', N'Room booked online for 19', N'mojinun.gontuk92@outlook.com'),
    (4, 1209, N'Online booking', N'Room booked online for 23', N'emily.clarke70@gmail.com'),
    (23, 497, N'Online booking', N'Room booked online for 26', N'imran.rahman88@icloud.com'),
    (21, 916, N'Online booking', N'Room booked online for 27', N'wei.zhang68@gmail.com'),
    (23, 782, N'Online booking', N'Room booked online for 30', N'mojinun.gimbang@gmail.com'),
    (30, 789, N'Online booking', N'Room booked online for 32', N'jenny.lajim86@gmail.com'),
    (4, 663, N'Online booking', N'Room booked online for 33', N'shalini.raman99@gmail.com'),
    (7, 1358, N'Online booking', N'Room booked online for 36', N'amirul.hamzah17@outlook.com'),
    (13, 848, N'Online booking', N'Room booked online for 40', N'azman.ibrahim92@hotmail.com'),
    (-97, 530, N'Online booking', N'Room booked online for -92', N'budi.santoso88@yahoo.com'),
    (-100, 1289, N'Online booking', N'Room booked online for -91', N'aiman.ibrahim87@yahoo.com'),
    (-100, 926, N'Online booking', N'Room booked online for -91', N'rachel.koh24@gmail.com'),
    (-100, 611, N'Online booking', N'Room booked online for -90', N'wen.tan38@icloud.com'),
    (-100, 1350, N'Online booking', N'Room booked online for -89', N'jia.wong92@outlook.com'),
    (-93, 931, N'Online booking', N'Room booked online for -88', N'kok.yap74@outlook.com'),
    (-99, 840, N'Online booking', N'Room booked online for -87', N'li.ong87@gmail.com'),
    (-92, 1024, N'Online booking', N'Room booked online for -87', N'xin.goh@icloud.com'),
    (-100, 642, N'Online booking', N'Room booked online for -87', N'siti.othman18@gmail.com'),
    (-100, 565, N'Online booking', N'Room booked online for -87', N'wei.yap86@outlook.com'),
    (-89, 616, N'Check-out', N'Room 408 checked out.', N'Front desk'),
    (-90, 569, N'Check-out', N'Room 105 checked out.', N'Front desk'),
    (-87, 550, N'Check-out', N'Room 202 checked out.', N'Front desk'),
    (-86, 543, N'Check-out', N'Room 503 checked out.', N'Front desk'),
    (-88, 659, N'Check-out', N'Room 509 checked out.', N'Front desk'),
    (-87, 547, N'Check-out', N'Room 607 checked out.', N'Front desk'),
    (-88, 572, N'Check-out', N'Room 107 checked out.', N'Front desk'),
    (-89, 658, N'Check-out', N'Room 304 checked out.', N'Front desk'),
    (-88, 639, N'Check-out', N'Room 606 checked out.', N'Front desk'),
    (-88, 629, N'Check-out', N'Room 307 checked out.', N'Front desk'),
    (-85, 591, N'Check-out', N'Room 510 checked out.', N'Front desk'),
    (-85, 596, N'Check-out', N'Room 604 checked out.', N'Front desk'),
    (-86, 609, N'Check-out', N'Room 104 checked out.', N'Front desk'),
    (-82, 643, N'Check-out', N'Room 206 checked out.', N'Front desk'),
    (-83, 599, N'Check-out', N'Room 209 checked out.', N'Front desk'),
    (-84, 551, N'Check-out', N'Room 210 checked out.', N'Front desk'),
    (-84, 545, N'Check-out', N'Room 302 checked out.', N'Front desk'),
    (-84, 612, N'Check-out', N'Room 306 checked out.', N'Front desk'),
    (-83, 569, N'Check-out', N'Room 603 checked out.', N'Front desk'),
    (-84, 577, N'Check-out', N'Room 202 checked out.', N'Front desk'),
    (-82, 597, N'Check-out', N'Room 207 checked out.', N'Front desk'),
    (-84, 589, N'Check-out', N'Room 305 checked out.', N'Front desk'),
    (-85, 608, N'Check-out', N'Room 608 checked out.', N'Front desk'),
    (-84, 549, N'Check-out', N'Room 208 checked out.', N'Front desk'),
    (-78, 542, N'Check-out', N'Room 208 checked out.', N'Front desk'),
    (-81, 555, N'Check-out', N'Room 305 checked out.', N'Front desk'),
    (-80, 600, N'Check-out', N'Room 209 checked out.', N'Front desk'),
    (-79, 626, N'Check-out', N'Room 407 checked out.', N'Front desk'),
    (-78, 542, N'Check-out', N'Room 304 checked out.', N'Front desk'),
    (-76, 541, N'Check-out', N'Room 503 checked out.', N'Front desk'),
    (-79, 548, N'Check-out', N'Room 509 checked out.', N'Front desk'),
    (-76, 639, N'Check-out', N'Room 206 checked out.', N'Front desk'),
    (-79, 622, N'Check-out', N'Room 307 checked out.', N'Front desk'),
    (-76, 630, N'Check-out', N'Room 607 checked out.', N'Front desk'),
    (-77, 571, N'Check-out', N'Room 310 checked out.', N'Front desk'),
    (-77, 569, N'Check-out', N'Room 406 checked out.', N'Front desk'),
    (-76, 564, N'Check-out', N'Room 507 checked out.', N'Front desk'),
    (-75, 549, N'Check-out', N'Room 401 checked out.', N'Front desk'),
    (-77, 581, N'Check-out', N'Room 601 checked out.', N'Front desk'),
    (-76, 595, N'Check-out', N'Room 602 checked out.', N'Front desk'),
    (-75, 566, N'Check-out', N'Room 506 checked out.', N'Front desk'),
    (-73, 564, N'Check-out', N'Room 502 checked out.', N'Front desk'),
    (-73, 607, N'Check-out', N'Room 103 checked out.', N'Front desk'),
    (-74, 559, N'Check-out', N'Room 305 checked out.', N'Front desk'),
    (-74, 587, N'Check-out', N'Room 408 checked out.', N'Front desk'),
    (-73, 541, N'Check-out', N'Room 605 checked out.', N'Front desk'),
    (-71, 545, N'Check-out', N'Room 308 checked out.', N'Front desk'),
    (-73, 548, N'Check-out', N'Room 501 checked out.', N'Front desk'),
    (-68, 541, N'Check-out', N'Room 102 checked out.', N'Front desk'),
    (-68, 648, N'Check-out', N'Room 104 checked out.', N'Front desk'),
    (-67, 540, N'Check-out', N'Room 110 checked out.', N'Front desk'),
    (-68, 605, N'Check-out', N'Room 406 checked out.', N'Front desk'),
    (-66, 558, N'Check-out', N'Room 407 checked out.', N'Front desk'),
    (-70, 631, N'Check-out', N'Room 408 checked out.', N'Front desk'),
    (-69, 551, N'Check-out', N'Room 109 checked out.', N'Front desk'),
    (-69, 610, N'Check-out', N'Room 204 checked out.', N'Front desk'),
    (-67, 571, N'Check-out', N'Room 402 checked out.', N'Front desk'),
    (-68, 626, N'Check-out', N'Room 405 checked out.', N'Front desk'),
    (-67, 576, N'Check-out', N'Room 503 checked out.', N'Front desk'),
    (-66, 608, N'Check-out', N'Room 301 checked out.', N'Front desk'),
    (-64, 639, N'Check-out', N'Room 307 checked out.', N'Front desk'),
    (-60, 543, N'Check-out', N'Room 110 checked out.', N'Front desk'),
    (-62, 575, N'Check-out', N'Room 204 checked out.', N'Front desk'),
    (-60, 583, N'Check-out', N'Room 404 checked out.', N'Front desk'),
    (-63, 571, N'Check-out', N'Room 502 checked out.', N'Front desk'),
    (-62, 575, N'Check-out', N'Room 301 checked out.', N'Front desk'),
    (-59, 620, N'Check-out', N'Room 102 checked out.', N'Front desk'),
    (-59, 552, N'Check-out', N'Room 303 checked out.', N'Front desk'),
    (-58, 629, N'Check-out', N'Room 506 checked out.', N'Front desk'),
    (-59, 646, N'Check-out', N'Room 507 checked out.', N'Front desk'),
    (-61, 610, N'Check-out', N'Room 605 checked out.', N'Front desk'),
    (-58, 571, N'Check-out', N'Room 208 checked out.', N'Front desk'),
    (-57, 644, N'Check-out', N'Room 603 checked out.', N'Front desk'),
    (-58, 545, N'Check-out', N'Room 608 checked out.', N'Front desk'),
    (-56, 573, N'Check-out', N'Room 109 checked out.', N'Front desk'),
    (-58, 546, N'Check-out', N'Room 209 checked out.', N'Front desk'),
    (-57, 552, N'Check-out', N'Room 501 checked out.', N'Front desk'),
    (-56, 594, N'Check-out', N'Room 609 checked out.', N'Front desk'),
    (-57, 575, N'Check-out', N'Room 201 checked out.', N'Front desk'),
    (-57, 563, N'Check-out', N'Room 602 checked out.', N'Front desk'),
    (-53, 613, N'Check-out', N'Room 503 checked out.', N'Front desk'),
    (-55, 616, N'Check-out', N'Room 504 checked out.', N'Front desk'),
    (-56, 566, N'Check-out', N'Room 508 checked out.', N'Front desk'),
    (-55, 629, N'Check-out', N'Room 305 checked out.', N'Front desk'),
    (-56, 644, N'Check-out', N'Room 309 checked out.', N'Front desk'),
    (-55, 608, N'Check-out', N'Room 404 checked out.', N'Front desk'),
    (-52, 591, N'Check-out', N'Room 508 checked out.', N'Front desk'),
    (-52, 656, N'Check-out', N'Room 610 checked out.', N'Front desk'),
    (-50, 650, N'Check-out', N'Room 104 checked out.', N'Front desk'),
    (-53, 575, N'Check-out', N'Room 209 checked out.', N'Front desk'),
    (-49, 549, N'Check-out', N'Room 105 checked out.', N'Front desk'),
    (-50, 571, N'Check-out', N'Room 208 checked out.', N'Front desk'),
    (-49, 597, N'Check-out', N'Room 602 checked out.', N'Front desk'),
    (-49, 657, N'Check-out', N'Room 304 checked out.', N'Front desk'),
    (-46, 603, N'Check-out', N'Room 107 checked out.', N'Front desk'),
    (-46, 590, N'Check-out', N'Room 303 checked out.', N'Front desk'),
    (-46, 657, N'Check-out', N'Room 409 checked out.', N'Front desk'),
    (-44, 639, N'Check-out', N'Room 410 checked out.', N'Front desk'),
    (-45, 601, N'Check-out', N'Room 607 checked out.', N'Front desk'),
    (-44, 605, N'Check-out', N'Room 204 checked out.', N'Front desk'),
    (-46, 588, N'Check-out', N'Room 401 checked out.', N'Front desk'),
    (-46, 578, N'Check-out', N'Room 501 checked out.', N'Front desk'),
    (-46, 551, N'Check-out', N'Room 202 checked out.', N'Front desk'),
    (-44, 561, N'Check-out', N'Room 301 checked out.', N'Front desk'),
    (-46, 658, N'Check-out', N'Room 609 checked out.', N'Front desk'),
    (-43, 629, N'Check-out', N'Room 302 checked out.', N'Front desk'),
    (-44, 602, N'Check-out', N'Room 303 checked out.', N'Front desk'),
    (-42, 630, N'Check-out', N'Room 307 checked out.', N'Front desk'),
    (-43, 613, N'Check-out', N'Room 602 checked out.', N'Front desk'),
    (-41, 617, N'Check-out', N'Room 205 checked out.', N'Front desk'),
    (-41, 632, N'Check-out', N'Room 407 checked out.', N'Front desk'),
    (-40, 626, N'Check-out', N'Room 609 checked out.', N'Front desk'),
    (-38, 635, N'Check-out', N'Room 206 checked out.', N'Front desk'),
    (-36, 610, N'Check-out', N'Room 606 checked out.', N'Front desk'),
    (-37, 542, N'Check-out', N'Room 105 checked out.', N'Front desk'),
    (-35, 556, N'Check-out', N'Room 207 checked out.', N'Front desk'),
    (-35, 612, N'Check-out', N'Room 305 checked out.', N'Front desk'),
    (-38, 595, N'Check-out', N'Room 603 checked out.', N'Front desk'),
    (-37, 643, N'Check-out', N'Room 110 checked out.', N'Front desk'),
    (-36, 558, N'Check-out', N'Room 403 checked out.', N'Front desk'),
    (-37, 600, N'Check-out', N'Room 108 checked out.', N'Front desk'),
    (-36, 590, N'Check-out', N'Room 307 checked out.', N'Front desk'),
    (-33, 548, N'Check-out', N'Room 205 checked out.', N'Front desk'),
    (-35, 551, N'Check-out', N'Room 108 checked out.', N'Front desk'),
    (-33, 652, N'Check-out', N'Room 608 checked out.', N'Front desk'),
    (-31, 622, N'Check-out', N'Room 602 checked out.', N'Front desk'),
    (-31, 543, N'Check-out', N'Room 304 checked out.', N'Front desk'),
    (-27, 578, N'Check-out', N'Room 105 checked out.', N'Front desk'),
    (-28, 659, N'Check-out', N'Room 305 checked out.', N'Front desk'),
    (-30, 566, N'Check-out', N'Room 508 checked out.', N'Front desk'),
    (-29, 585, N'Check-out', N'Room 204 checked out.', N'Front desk'),
    (-28, 630, N'Check-out', N'Room 205 checked out.', N'Front desk'),
    (-29, 655, N'Check-out', N'Room 402 checked out.', N'Front desk'),
    (-27, 611, N'Check-out', N'Room 201 checked out.', N'Front desk'),
    (-26, 619, N'Check-out', N'Room 505 checked out.', N'Front desk'),
    (-25, 541, N'Check-out', N'Room 406 checked out.', N'Front desk'),
    (-24, 630, N'Check-out', N'Room 504 checked out.', N'Front desk'),
    (-23, 646, N'Check-out', N'Room 308 checked out.', N'Front desk'),
    (-24, 601, N'Check-out', N'Room 502 checked out.', N'Front desk'),
    (-25, 540, N'Check-out', N'Room 610 checked out.', N'Front desk'),
    (-20, 629, N'Check-out', N'Room 301 checked out.', N'Front desk'),
    (-23, 579, N'Check-out', N'Room 305 checked out.', N'Front desk'),
    (-21, 591, N'Check-out', N'Room 407 checked out.', N'Front desk'),
    (-18, 564, N'Check-out', N'Room 206 checked out.', N'Front desk'),
    (-21, 562, N'Check-out', N'Room 303 checked out.', N'Front desk'),
    (-20, 553, N'Check-out', N'Room 408 checked out.', N'Front desk'),
    (-19, 657, N'Check-out', N'Room 409 checked out.', N'Front desk'),
    (-18, 640, N'Check-out', N'Room 108 checked out.', N'Front desk'),
    (-19, 615, N'Check-out', N'Room 410 checked out.', N'Front desk'),
    (-19, 546, N'Check-out', N'Room 505 checked out.', N'Front desk'),
    (-17, 573, N'Check-out', N'Room 510 checked out.', N'Front desk'),
    (-16, 587, N'Check-out', N'Room 603 checked out.', N'Front desk'),
    (-17, 633, N'Check-out', N'Room 406 checked out.', N'Front desk'),
    (-17, 573, N'Check-out', N'Room 507 checked out.', N'Front desk'),
    (-18, 651, N'Check-out', N'Room 609 checked out.', N'Front desk'),
    (-16, 557, N'Check-out', N'Room 109 checked out.', N'Front desk'),
    (-14, 575, N'Check-out', N'Room 207 checked out.', N'Front desk'),
    (-15, 647, N'Check-out', N'Room 209 checked out.', N'Front desk'),
    (-17, 633, N'Check-out', N'Room 310 checked out.', N'Front desk'),
    (-15, 629, N'Check-out', N'Room 509 checked out.', N'Front desk'),
    (-16, 548, N'Check-out', N'Room 202 checked out.', N'Front desk'),
    (-11, 606, N'Check-out', N'Room 103 checked out.', N'Front desk'),
    (-12, 568, N'Check-out', N'Room 309 checked out.', N'Front desk'),
    (-11, 636, N'Check-out', N'Room 308 checked out.', N'Front desk'),
    (-9, 553, N'Check-out', N'Room 508 checked out.', N'Front desk'),
    (-12, 594, N'Check-out', N'Room 603 checked out.', N'Front desk'),
    (-12, 578, N'Check-out', N'Room 608 checked out.', N'Front desk'),
    (-8, 642, N'Check-out', N'Room 105 checked out.', N'Front desk'),
    (-11, 554, N'Check-out', N'Room 306 checked out.', N'Front desk'),
    (-11, 572, N'Check-out', N'Room 404 checked out.', N'Front desk'),
    (-12, 540, N'Check-out', N'Room 610 checked out.', N'Front desk'),
    (-10, 656, N'Check-out', N'Room 101 checked out.', N'Front desk'),
    (-10, 555, N'Check-out', N'Room 510 checked out.', N'Front desk'),
    (-10, 554, N'Check-out', N'Room 403 checked out.', N'Front desk'),
    (-5, 583, N'Check-out', N'Room 605 checked out.', N'Front desk'),
    (-6, 599, N'Check-out', N'Room 504 checked out.', N'Front desk'),
    (-5, 647, N'Check-out', N'Room 208 checked out.', N'Front desk'),
    (-4, 578, N'Check-out', N'Room 207 checked out.', N'Front desk'),
    (-4, 610, N'Check-out', N'Room 508 checked out.', N'Front desk'),
    (-89, 575, N'Check-out', N'Room 108 checked out.', N'Front desk'),
    (-88, 639, N'Check-out', N'Room 109 checked out.', N'Front desk'),
    (-87, 619, N'Check-out', N'Room 110 checked out.', N'Front desk'),
    (-89, 609, N'Check-out', N'Room 101 checked out.', N'Front desk'),
    (-88, 631, N'Check-out', N'Room 106 checked out.', N'Front desk'),
    (-85, 540, N'Check-out', N'Room 108 checked out.', N'Front desk'),
    (-86, 599, N'Check-out', N'Room 101 checked out.', N'Front desk'),
    (-83, 592, N'Check-out', N'Room 109 checked out.', N'Front desk'),
    (-84, 626, N'Check-out', N'Room 106 checked out.', N'Front desk'),
    (-83, 572, N'Check-out', N'Room 107 checked out.', N'Front desk');

-- "Room booked online for <day>" becomes the real dates; times are stored in UTC (Malaysia - 8 h)
INSERT INTO Activity (RecordedAtUtc, Title, Detail, Actor)
SELECT DATEADD(HOUR, -@tz, DATEADD(MINUTE, a.MinOff, CAST(DATEADD(DAY, a.DayOff, @today) AS DATETIME2))), a.Title,
       CASE WHEN a.Title = 'Online booking'
            THEN N'Room booked online for ' + FORMAT(DATEADD(DAY, CAST(SUBSTRING(a.Detail, 24, 10) AS INT), @today), 'd MMM yyyy') + N'.'
            ELSE a.Detail END,
       CASE WHEN a.Title = 'Online booking' THEN ISNULL((SELECT Name FROM [User] WHERE Email = a.Actor), a.Actor) ELSE a.Actor END
FROM @act a;

DECLARE @so TABLE (Seq INT, PaidDay INT, Service NVARCHAR(100), Email NVARCHAR(100), Room NVARCHAR(12), InDay INT, Qty INT, Days INT, TDay INT, TMin INT, Status NVARCHAR(15), Refund NVARCHAR(10) NULL, CardType NVARCHAR(10), Last4 CHAR(4), Note NVARCHAR(200));
INSERT INTO @so VALUES
    (101, -91, N'Airport transfer', N'pei.chin@gmail.com', N'105', -91, 1, 1, -91, 1020, N'Completed', NULL, N'Visa', '9034', N'Flight MH2633.'),
    (101, -100, N'Island tour', N'rachel.koh24@gmail.com', N'607', -91, 1, 1, -91, 960, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -90, N'Room decoration', N'angeline.gontuk@gmail.com', N'107', -90, 1, 1, -90, 930, N'Completed', NULL, N'MasterCard', '5100', N'Birthday, please add a cake.'),
    (102, -100, N'Baby cot', N'wen.tan38@icloud.com', N'304', -90, 1, 1, -90, 1050, N'Completed', NULL, N'MasterCard', '5100', NULL),
    (102, -90, N'Baby cot', N'jenny.lajim86@gmail.com', N'606', -90, 1, 2, -90, 990, N'Cancelled', N'guest', N'Visa', '4242', NULL),
    (101, -88, N'Laundry', N'sofea.zainal1@gmail.com', N'604', -88, 1, 1, -87, 900, N'Completed', NULL, N'Visa', '9034', NULL),
    (101, -99, N'Island tour', N'li.ong87@gmail.com', N'104', -87, 2, 1, -87, 960, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (101, -87, N'Room decoration', N'imran.aziz4@gmail.com', N'206', -87, 1, 1, -86, 870, N'Completed', NULL, N'MasterCard', '4410', N'Anniversary, red roses.'),
    (102, -87, N'Baby cot', N'xin.goh@icloud.com', N'209', -87, 1, 4, -87, 1050, N'Completed', NULL, N'Visa', '4242', NULL),
    (103, -87, N'Airport transfer', N'xin.goh@icloud.com', N'209', -87, 1, 1, -87, 960, N'Completed', NULL, N'Visa', '1881', NULL),
    (104, -87, N'Laundry', N'minjun.kim21@icloud.com', N'302', -87, 1, 1, -86, 870, N'Completed', NULL, N'Visa', '4242', NULL),
    (103, -100, N'Room-service meal', N'siti.othman18@gmail.com', N'306', -87, 1, 1, -87, 900, N'Completed', NULL, N'Visa', '1881', N'No chilli please.'),
    (104, -100, N'Baby cot', N'wei.yap86@outlook.com', N'603', -87, 1, 4, -87, 960, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -86, N'Room-service meal', N'angeline.kitingan@icloud.com', N'608', -86, 1, 1, -86, 1050, N'Completed', NULL, N'Visa', '1881', N'Extra rice.'),
    (102, -86, N'Island tour', N'angeline.kitingan@icloud.com', N'608', -86, 2, 1, -86, 960, N'Completed', NULL, N'MasterCard', '5100', N'First time snorkelling.'),
    (105, -100, N'Breakfast buffet', N'florence.sigoh95@gmail.com', N'208', -85, 2, 1, -84, 540, N'Completed', NULL, N'Visa', '1881', NULL),
    (101, -85, N'Laundry', N'florence.sigoh95@gmail.com', N'208', -85, 1, 1, -85, 960, N'Completed', NULL, N'Visa', '1881', NULL),
    (101, -82, N'Airport transfer', N'olivia.brown47@gmail.com', N'209', -82, 1, 1, -82, 960, N'Completed', NULL, N'MasterCard', '5100', N'Two big suitcases.'),
    (102, -82, N'Baby cot', N'shalini.muthu94@icloud.com', N'407', -82, 1, 3, -82, 900, N'Completed', NULL, N'Visa', '9034', NULL),
    (101, -81, N'Laundry', N'hui.ng@icloud.com', N'304', -81, 1, 1, -79, 720, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (101, -84, N'Breakfast buffet', N'minjun.kim@gmail.com', N'503', -81, 1, 1, -80, 450, N'Completed', NULL, N'Visa', '1881', NULL),
    (102, -81, N'Room-service meal', N'seoyeon.lee27@yahoo.com', N'509', -81, 1, 1, -81, 1230, N'Completed', NULL, N'Visa', '1881', NULL),
    (101, -78, N'Room-service meal', N'emily.clarke70@gmail.com', N'601', -78, 1, 1, -78, 1200, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (101, -94, N'Airport transfer', N'vikram.krishnan@gmail.com', N'103', -75, 1, 1, -74, 930, N'Completed', NULL, N'Visa', '9034', N'Flight MH2633.'),
    (101, -75, N'Airport transfer', N'shalini.raman99@gmail.com', N'605', -75, 1, 1, -75, 1050, N'Completed', NULL, N'MasterCard', '5100', N'Flight MH2615.'),
    (101, -74, N'Room-service meal', N'amirul.hamzah17@outlook.com', N'308', -74, 1, 1, -73, 1230, N'Completed', NULL, N'MasterCard', '5100', N'Extra rice.'),
    (105, -87, N'Airport transfer', N'azman.ibrahim92@hotmail.com', N'501', -74, 1, 1, -74, 960, N'Completed', NULL, N'Visa', '1881', N'Flight MH2633.'),
    (101, -72, N'Airport transfer', N'wen.ong70@gmail.com', N'104', -72, 1, 1, -72, 960, N'Completed', NULL, N'MasterCard', '7722', N'Flight MH2615.'),
    (101, -71, N'Breakfast buffet', N'shalini.muthu94@icloud.com', N'406', -71, 3, 1, -70, 510, N'Completed', NULL, N'MasterCard', '5100', NULL),
    (102, -71, N'Airport transfer', N'putri.wulandari19@outlook.com', N'407', -71, 1, 1, -69, 930, N'Completed', NULL, N'MasterCard', '5100', N'Flight MH2633.'),
    (101, -70, N'Laundry', N'fang.liu83@yahoo.com', N'204', -70, 1, 1, -70, 960, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (103, -81, N'Room decoration', N'xin.wong78@icloud.com', N'405', -70, 1, 1, -69, 900, N'Completed', NULL, N'MasterCard', '4410', N'Birthday, please add a cake.'),
    (102, -70, N'Extra bed', N'mei.goh97@outlook.com', N'503', -70, 1, 3, -70, 1050, N'Completed', NULL, N'Visa', '9034', NULL),
    (101, -68, N'Room decoration', N'chee.lau88@icloud.com', N'301', -68, 1, 1, -67, 900, N'Completed', NULL, N'Visa', '9034', N'Birthday, please add a cake.'),
    (103, -90, N'Island tour', N'angeline.gontuk@gmail.com', N'110', -65, 3, 1, -65, 960, N'Completed', NULL, N'Visa', '4242', NULL),
    (104, -90, N'Room decoration', N'angeline.gontuk@gmail.com', N'110', -65, 1, 1, -64, 960, N'Completed', NULL, N'MasterCard', '5100', N'Birthday, please add a cake.'),
    (101, -65, N'Room-service meal', N'daniel.tan@yahoo.com', N'204', -65, 1, 1, -63, 990, N'Completed', NULL, N'Visa', '3021', NULL),
    (102, -65, N'Breakfast buffet', N'daniel.tan@yahoo.com', N'204', -65, 2, 1, -64, 540, N'Completed', NULL, N'Visa', '9034', NULL),
    (101, -64, N'Laundry', N'daniel.tan92@gmail.com', N'301', -64, 1, 1, -63, 780, N'Completed', NULL, N'MasterCard', '5100', N'Please fold the shirts.'),
    (105, -90, N'Laundry', N'atiqah.ismail@outlook.com', N'102', -63, 1, 1, -61, 870, N'Completed', NULL, N'MasterCard', '5100', NULL),
    (101, -63, N'Baby cot', N'mei.lim88@icloud.com', N'303', -63, 1, 4, -63, 1050, N'Completed', NULL, N'Visa', '3021', NULL),
    (102, -63, N'Extra bed', N'lakshmi.subramaniam46@icloud.com', N'506', -63, 1, 5, -63, 1020, N'Completed', NULL, N'Visa', '9034', NULL),
    (103, -71, N'Room-service meal', N'maria.santos@yahoo.com', N'507', -62, 1, 1, -62, 960, N'Completed', NULL, N'MasterCard', '5100', NULL),
    (102, -64, N'Room decoration', N'juliana.kitingan95@gmail.com', N'603', -61, 1, 1, -58, 900, N'Completed', NULL, N'Visa', '3021', N'Birthday, please add a cake.'),
    (101, -60, N'Island tour', N'haruto.sato91@yahoo.com', N'109', -60, 3, 1, -60, 960, N'Completed', NULL, N'Visa', '3021', NULL),
    (102, -60, N'Room-service meal', N'siti.ibrahim@gmail.com', N'209', -60, 1, 1, -60, 960, N'Completed', NULL, N'Visa', '9034', NULL),
    (101, -79, N'Extra bed', N'firdaus.rahman92@yahoo.com', N'501', -60, 1, 3, -60, 960, N'Completed', NULL, N'MasterCard', '5100', NULL),
    (102, -79, N'Laundry', N'firdaus.rahman92@yahoo.com', N'501', -60, 1, 1, -58, 630, N'Completed', NULL, N'Visa', '4242', NULL),
    (101, -59, N'Room-service meal', N'vikram.krishnan@gmail.com', N'201', -59, 1, 1, -58, 720, N'Cancelled', N'hotel', N'MasterCard', '5100', NULL),
    (102, -59, N'Room decoration', N'vikram.krishnan@gmail.com', N'201', -59, 1, 1, -59, 930, N'Cancelled', N'guest', N'MasterCard', '7722', N'Birthday, please add a cake.'),
    (102, -74, N'Laundry', N'seoyeon.lee27@yahoo.com', N'602', -59, 1, 1, -59, 960, N'Completed', NULL, N'Visa', '9034', NULL),
    (103, -59, N'Room-service meal', N'seoyeon.lee27@yahoo.com', N'602', -59, 1, 1, -59, 930, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -58, N'Baby cot', N'angeline.moguring@hotmail.com', N'504', -58, 1, 3, -58, 990, N'Completed', NULL, N'Visa', '4242', NULL),
    (104, -59, N'Extra bed', N'benedict.gimbang80@gmail.com', N'305', -57, 1, 2, -57, 1080, N'Completed', NULL, N'Visa', '3021', NULL),
    (105, -59, N'Breakfast buffet', N'benedict.gimbang80@gmail.com', N'305', -57, 2, 1, -56, 510, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -57, N'Airport transfer', N'daniel.tan@yahoo.com', N'309', -57, 1, 1, -57, 960, N'Completed', NULL, N'Visa', '4242', N'Flight MH2615.'),
    (102, -57, N'Baby cot', N'naveen.krishnan98@icloud.com', N'404', -57, 1, 2, -57, 1170, N'Completed', NULL, N'Visa', '1881', NULL),
    (101, -55, N'Laundry', N'siti.othman18@gmail.com', N'508', -55, 1, 1, -53, 870, N'Completed', NULL, N'MasterCard', '5100', N'Please fold the shirts.'),
    (102, -55, N'Baby cot', N'shalini.selvam73@gmail.com', N'610', -55, 1, 3, -55, 900, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (101, -54, N'Laundry', N'li.ong87@gmail.com', N'104', -54, 1, 1, -52, 840, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (103, -60, N'Room decoration', N'ethan.miller91@icloud.com', N'209', -54, 1, 1, -54, 1020, N'Completed', NULL, N'MasterCard', '4410', N'Anniversary, red roses.'),
    (101, -53, N'Baby cot', N'firdaus.rahman92@yahoo.com', N'105', -53, 1, 4, -53, 990, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -52, N'Laundry', N'wen.chin@gmail.com', N'208', -52, 1, 1, -52, 960, N'Completed', NULL, N'Visa', '1881', N'Please fold the shirts.'),
    (101, -50, N'Baby cot', N'benedict.moguring81@gmail.com', N'107', -50, 1, 4, -50, 900, N'Completed', NULL, N'Visa', '1881', NULL),
    (101, -56, N'Airport transfer', N'benedict.moguring81@gmail.com', N'107', -50, 1, 1, -49, 1200, N'Completed', NULL, N'MasterCard', '5100', N'Flight MH2633.'),
    (101, -76, N'Island tour', N'xin.ong86@gmail.com', N'303', -49, 1, 1, -49, 960, N'Completed', NULL, N'Visa', '3021', N'First time snorkelling.'),
    (101, -49, N'Laundry', N'xin.ong86@gmail.com', N'303', -49, 1, 1, -49, 960, N'Completed', NULL, N'Visa', '1881', N'Please fold the shirts.'),
    (103, -74, N'Airport transfer', N'arjun.nair@gmail.com', N'410', -49, 1, 1, -47, 450, N'Completed', NULL, N'MasterCard', '7722', N'Flight MH2633.'),
    (104, -74, N'Room decoration', N'arjun.nair@gmail.com', N'410', -49, 1, 1, -47, 1050, N'Completed', NULL, N'MasterCard', '5100', N'Birthday, please add a cake.'),
    (102, -49, N'Baby cot', N'fang.liu50@gmail.com', N'607', -49, 1, 4, -49, 1020, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (101, -48, N'Airport transfer', N'imran.zainal95@gmail.com', N'401', -48, 1, 1, -48, 1230, N'Completed', NULL, N'Visa', '1881', N'Flight MH2615.'),
    (101, -47, N'Extra bed', N'hui.tan@outlook.com', N'301', -47, 1, 3, -47, 900, N'Completed', NULL, N'Visa', '4242', NULL),
    (102, -47, N'Laundry', N'hui.tan@outlook.com', N'301', -47, 1, 1, -46, 750, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (101, -45, N'Island tour', N'jenny.majimbun@icloud.com', N'303', -45, 2, 1, -45, 960, N'Completed', NULL, N'Visa', '4242', N'First time snorkelling.'),
    (101, -43, N'Extra bed', N'wen.tan38@icloud.com', N'407', -43, 1, 2, -43, 900, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (103, -63, N'Breakfast buffet', N'siew.lee@gmail.com', N'206', -41, 3, 1, -40, 420, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -40, N'Room decoration', N'farah.ismail88@outlook.com', N'207', -40, 1, 1, -39, 1020, N'Completed', NULL, N'MasterCard', '7722', N'Anniversary, red roses.'),
    (102, -40, N'Island tour', N'emily.clarke51@hotmail.com', N'603', -40, 2, 1, -40, 960, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -69, N'Island tour', N'emily.clarke51@hotmail.com', N'603', -40, 2, 1, -39, 510, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (101, -42, N'Room decoration', N'yong.chong2@gmail.com', N'110', -39, 1, 1, -39, 960, N'Completed', NULL, N'Visa', '4242', N'Birthday, please add a cake.'),
    (101, -39, N'Airport transfer', N'yong.chong2@gmail.com', N'110', -39, 1, 1, -39, 960, N'Completed', NULL, N'Visa', '1881', NULL),
    (102, -39, N'Baby cot', N'azman.ibrahim92@hotmail.com', N'403', -39, 1, 3, -39, 1170, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (101, -38, N'Laundry', N'jack.wilson22@icloud.com', N'108', -38, 1, 1, -38, 960, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (102, -38, N'Extra bed', N'jack.wilson22@icloud.com', N'108', -38, 1, 1, -38, 1080, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (103, -38, N'Extra bed', N'atiqah.ismail@outlook.com', N'307', -38, 1, 2, -38, 990, N'Completed', NULL, N'Visa', '1881', NULL),
    (101, -37, N'Island tour', N'yui.tanaka89@gmail.com', N'205', -37, 1, 1, -37, 960, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -35, N'Room decoration', N'vikram.rajendran19@yahoo.com', N'608', -35, 1, 1, -35, 990, N'Completed', NULL, N'MasterCard', '4410', N'Birthday, please add a cake.'),
    (103, -40, N'Airport transfer', N'azman.abdullah16@outlook.com', N'602', -34, 1, 1, -34, 960, N'Completed', NULL, N'Visa', '9034', N'Flight MH2633.'),
    (101, -32, N'Baby cot', N'jia.teo90@gmail.com', N'305', -32, 1, 4, -32, 900, N'Completed', NULL, N'Visa', '9034', NULL),
    (101, -34, N'Baby cot', N'muhammad.aziz35@icloud.com', N'204', -31, 1, 2, -31, 1050, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -31, N'Breakfast buffet', N'lakshmi.subramaniam46@icloud.com', N'402', -31, 2, 1, -30, 510, N'Cancelled', N'hotel', N'Visa', '4242', NULL),
    (101, -29, N'Extra bed', N'syazwani.kamarudin52@gmail.com', N'201', -29, 1, 2, -29, 1080, N'Completed', NULL, N'Visa', '1881', NULL),
    (102, -32, N'Baby cot', N'rachel.koh11@gmail.com', N'505', -28, 1, 2, -28, 1170, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (101, -28, N'Laundry', N'rachel.koh11@gmail.com', N'505', -28, 1, 1, -28, 960, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (101, -46, N'Room-service meal', N'wen.ng@outlook.com', N'406', -27, 1, 1, -27, 1230, N'Completed', NULL, N'Visa', '4242', N'Extra rice.'),
    (101, -27, N'Laundry', N'amira.zainal89@hotmail.com', N'504', -27, 1, 1, -27, 960, N'Completed', NULL, N'Visa', '4242', NULL),
    (101, -26, N'Breakfast buffet', N'jiwoo.park96@gmail.com', N'308', -26, 3, 1, -25, 510, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (101, -25, N'Room decoration', N'thomas.evans93@gmail.com', N'301', -25, 1, 1, -24, 930, N'Completed', NULL, N'Visa', '9034', N'Birthday, please add a cake.'),
    (102, -25, N'Island tour', N'wen.ng@gmail.com', N'305', -25, 1, 1, -25, 960, N'Completed', NULL, N'MasterCard', '4410', N'First time snorkelling.'),
    (103, -25, N'Room decoration', N'wen.ng@gmail.com', N'305', -25, 1, 1, -24, 900, N'Completed', NULL, N'MasterCard', '7722', N'Birthday, please add a cake.'),
    (101, -22, N'Room decoration', N'arjun.gopal@outlook.com', N'409', -22, 1, 1, -22, 960, N'Cancelled', N'guest', N'MasterCard', '7722', N'Birthday, please add a cake.'),
    (102, -31, N'Island tour', N'wen.chong@yahoo.com', N'410', -21, 3, 1, -20, 510, N'Completed', NULL, N'MasterCard', '4410', N'First time snorkelling.'),
    (101, -21, N'Breakfast buffet', N'arjun.nair@gmail.com', N'505', -21, 2, 1, -20, 450, N'Completed', NULL, N'MasterCard', '5100', NULL),
    (103, -39, N'Baby cot', N'rizal.hamzah95@gmail.com', N'510', -21, 1, 4, -21, 960, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (102, -48, N'Laundry', N'zulkifli.hamzah71@icloud.com', N'507', -20, 1, 1, -19, 570, N'Completed', NULL, N'Visa', '1881', NULL),
    (101, -18, N'Island tour', N'putri.wulandari@hotmail.com', N'109', -18, 2, 1, -17, 570, N'Completed', NULL, N'Visa', '9034', NULL),
    (103, -48, N'Extra bed', N'putri.wulandari@hotmail.com', N'109', -18, 1, 2, -18, 1110, N'Cancelled', N'hotel', N'Visa', '4242', NULL),
    (102, -29, N'Airport transfer', N'ahmad.ismail80@yahoo.com', N'207', -18, 1, 1, -16, 450, N'Completed', NULL, N'MasterCard', '7722', N'Flight AK6107.'),
    (102, -18, N'Room-service meal', N'ahmad.ismail80@yahoo.com', N'207', -18, 1, 1, -16, 960, N'Completed', NULL, N'Visa', '9034', N'Extra rice.'),
    (101, -36, N'Island tour', N'siti.salleh@hotmail.com', N'209', -18, 4, 1, -17, 510, N'Completed', NULL, N'Visa', '1881', NULL),
    (103, -18, N'Island tour', N'siti.salleh@hotmail.com', N'209', -18, 4, 1, -18, 960, N'Completed', NULL, N'MasterCard', '5100', NULL),
    (101, -14, N'Extra bed', N'aiman.ibrahim87@yahoo.com', N'308', -14, 1, 3, -14, 1110, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (102, -28, N'Breakfast buffet', N'aiman.ibrahim87@yahoo.com', N'308', -14, 3, 1, -13, 420, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (102, -14, N'Room-service meal', N'angeline.gontuk@gmail.com', N'603', -14, 1, 1, -13, 750, N'Completed', NULL, N'Visa', '9034', NULL),
    (101, -13, N'Room decoration', N'kok.yap74@outlook.com', N'404', -13, 1, 1, -13, 900, N'Completed', NULL, N'Visa', '9034', N'Anniversary, red roses.'),
    (102, -13, N'Breakfast buffet', N'sofea.zainal1@gmail.com', N'610', -13, 3, 1, -12, 510, N'Completed', NULL, N'MasterCard', '5100', NULL),
    (101, -12, N'Laundry', N'li.ong87@gmail.com', N'101', -12, 1, 1, -11, 780, N'Completed', NULL, N'MasterCard', '7722', NULL),
    (102, -12, N'Extra bed', N'imran.aziz4@gmail.com', N'510', -12, 1, 2, -12, 960, N'Completed', NULL, N'Visa', '3021', NULL),
    (102, -21, N'Island tour', N'jack.wilson72@icloud.com', N'504', -8, 1, 1, -7, 510, N'Completed', NULL, N'MasterCard', '4410', NULL),
    (101, -7, N'Room decoration', N'yui.tanaka@icloud.com', N'208', -7, 1, 1, -7, 1020, N'Completed', NULL, N'Visa', '1881', N'Birthday, please add a cake.'),
    (101, -5, N'Baby cot', N'haziq.rahman96@outlook.com', N'207', -5, 1, 1, -5, 930, N'Completed', NULL, N'Visa', '3021', NULL),
    (101, -19, N'Extra bed', N'haruto.sato91@yahoo.com', N'508', -5, 1, 1, -5, 1050, N'Completed', NULL, N'Visa', '4242', NULL),
    (102, -5, N'Airport transfer', N'haruto.sato91@yahoo.com', N'508', -5, 1, 1, -5, 1200, N'Completed', NULL, N'Visa', '9034', N'Two big suitcases.'),
    (102, -99, N'Island tour', N'li.ong87@gmail.com', N'101', -87, 2, 1, -87, 960, N'Completed', NULL, N'Visa', '4242', NULL),
    (106, -87, N'Extra bed', N'xin.goh@icloud.com', N'109', -87, 1, 4, -87, 930, N'Completed', NULL, N'Visa', '4242', NULL),
    (101, -92, N'Baby cot', N'xin.goh@icloud.com', N'109', -87, 1, 4, -87, 960, N'Completed', NULL, N'Visa', '1881', NULL),
    (106, -100, N'Room-service meal', N'siti.othman18@gmail.com', N'106', -87, 1, 1, -85, 810, N'Completed', NULL, N'MasterCard', '4410', N'Extra rice.'),
    (107, -100, N'Breakfast buffet', N'wei.yap86@outlook.com', N'107', -87, 2, 1, -86, 480, N'Completed', NULL, N'MasterCard', '5100', NULL);

INSERT INTO ServiceOrder (OrderNo, ServiceId, GuestEmail, ReservationId, BookingRef, RoomNumber, Quantity, Days, ServiceTime, UnitPrice, TotalPaid,
                          Note, CardType, CardLast4, PaidAt, Status, StartedAt, OnTheWayAt, CompletedAt,
                          CancelledAt, CancelledByEmail, CancelReason, RefundAmount, RefundedAt, CancelSeen)
SELECT 'SO-' + FORMAT(DATEADD(DAY, o.PaidDay, @today), 'yyMMdd') + '-' + CAST(o.Seq AS NVARCHAR(3)),
       s.Id, o.Email, v.Id, ISNULL(v.BookingRef, 'VR-' + RIGHT('0000' + CAST(v.Id AS NVARCHAR(10)), 4)), o.Room, o.Qty, o.Days,
       DATEADD(MINUTE, o.TMin, CAST(DATEADD(DAY, o.TDay, @today) AS DATETIME2)),
       s.Price, s.Price * o.Qty * o.Days, o.Note, o.CardType, o.Last4,
       DATEADD(MINUTE, CASE WHEN o.PaidDay = o.TDay THEN o.TMin - 240 ELSE 600 END, CAST(DATEADD(DAY, o.PaidDay, @today) AS DATETIME2)),
       o.Status,
       CASE WHEN o.Status = 'Completed' THEN DATEADD(MINUTE, o.TMin - 10, CAST(DATEADD(DAY, o.TDay, @today) AS DATETIME2)) END,
       NULL,
       CASE WHEN o.Status = 'Completed' THEN DATEADD(MINUTE, o.TMin + s.StandardMinutes, CAST(DATEADD(DAY, o.TDay, @today) AS DATETIME2)) END,
       CASE WHEN o.Status = 'Cancelled' THEN DATEADD(MINUTE, o.TMin - 120, CAST(DATEADD(DAY, o.TDay, @today) AS DATETIME2)) END,
       CASE WHEN o.Refund = 'guest' THEN o.Email WHEN o.Refund = 'hotel' THEN 'supervisor@vier.com' END,
       CASE WHEN o.Refund = 'guest' THEN N'Change of plans.' WHEN o.Refund = 'hotel' THEN N'Fully booked at that time, sorry for the trouble.' END,
       CASE WHEN o.Status = 'Cancelled' THEN s.Price * o.Qty * o.Days END,
       CASE WHEN o.Status = 'Cancelled' THEN DATEADD(MINUTE, o.TMin - 120, CAST(DATEADD(DAY, o.TDay, @today) AS DATETIME2)) END,
       1
FROM @so o
JOIN Service s ON s.Name = o.Service
JOIN Rooms r ON r.Number = o.Room
JOIN Reservations v ON v.RoomId = r.Id AND v.CustomerEmail = o.Email AND v.CheckIn = DATEADD(DAY, o.InDay, @today);

-- housekeepers delivered the in-room services
INSERT INTO HousekeepingTask (RoomNumber, TaskType, Priority, Status, Notes, ReadyBy, CreatedAt, AssignedAt, StartedAt, CompletedAt, AssignedToEmail, ServiceOrderId)
SELECT o.RoomNumber, 'Service Delivery', 'Normal', 'Completed', o.OrderNo + N' · ' + s.Name + N' x' + CAST(o.Quantity AS NVARCHAR(5)),
       o.ServiceTime, o.PaidAt, DATEADD(MINUTE, 1, o.PaidAt), o.StartedAt, o.CompletedAt,
       'hk' + CAST(1 + o.Id % 10 AS NVARCHAR(2)) + '@vier.com', o.Id
FROM ServiceOrder o
JOIN Service s ON s.Id = o.ServiceId
WHERE s.HandledBy = 'Housekeeper' AND o.Status = 'Completed' AND o.ServiceTime < @todayDt AND RIGHT(o.OrderNo, 3) > '100';

DECLARE @hk TABLE (Room NVARCHAR(12), TaskType NVARCHAR(20), Priority NVARCHAR(10), Status NVARCHAR(15), DayOff INT, ReadyMin INT, CreatedMin INT, StartMin INT NULL, DoneMin INT, Email NVARCHAR(100), Notes NVARCHAR(200));
INSERT INTO @hk VALUES
    (N'408', N'Checkout Clean', N'High', N'Completed', -89, 900, 660, 697, 766, N'hk4@vier.com', N'Guest checked out'),
    (N'105', N'Checkout Clean', N'High', N'Completed', -90, 900, 660, 745, 793, N'hk3@vier.com', N'Guest checked out'),
    (N'202', N'Checkout Clean', N'High', N'Completed', -87, 900, 660, 759, 796, N'hk2@vier.com', N'Guest checked out'),
    (N'503', N'Checkout Clean', N'High', N'Completed', -86, 900, 660, 790, 852, N'hk6@vier.com', N'Guest checked out'),
    (N'509', N'Checkout Clean', N'High', N'Completed', -88, 900, 660, 787, 831, N'hk4@vier.com', N'Guest checked out'),
    (N'607', N'Checkout Clean', N'High', N'Completed', -87, 900, 660, 693, 751, N'hk8@vier.com', N'Guest checked out'),
    (N'107', N'Checkout Clean', N'High', N'Completed', -88, 900, 660, 703, 760, N'hk6@vier.com', N'Guest checked out'),
    (N'304', N'Checkout Clean', N'High', N'Completed', -89, 900, 660, 699, 750, N'hk2@vier.com', N'Guest checked out'),
    (N'606', N'Checkout Clean', N'High', N'Completed', -88, 900, 660, 805, 878, N'hk6@vier.com', N'Guest checked out'),
    (N'307', N'Checkout Clean', N'High', N'Completed', -88, 900, 660, 752, 808, N'hk9@vier.com', N'Guest checked out'),
    (N'510', N'Checkout Clean', N'High', N'Completed', -85, 900, 660, 781, 834, N'hk10@vier.com', N'Guest checked out'),
    (N'604', N'Checkout Clean', N'High', N'Completed', -85, 900, 660, 709, 758, N'hk2@vier.com', N'Guest checked out'),
    (N'104', N'Checkout Clean', N'High', N'Completed', -86, 900, 660, 683, 755, N'hk8@vier.com', N'Guest checked out'),
    (N'206', N'Checkout Clean', N'High', N'Completed', -82, 900, 660, 733, 778, N'hk5@vier.com', N'Guest checked out'),
    (N'209', N'Checkout Clean', N'High', N'Completed', -83, 900, 660, 704, 759, N'hk6@vier.com', N'Guest checked out'),
    (N'210', N'Checkout Clean', N'High', N'Completed', -84, 900, 660, 805, 862, N'hk4@vier.com', N'Guest checked out'),
    (N'302', N'Checkout Clean', N'High', N'Completed', -84, 900, 660, 781, 854, N'hk5@vier.com', N'Guest checked out'),
    (N'306', N'Checkout Clean', N'High', N'Completed', -84, 900, 660, 674, 737, N'hk2@vier.com', N'Guest checked out'),
    (N'603', N'Checkout Clean', N'High', N'Completed', -83, 900, 660, 798, 834, N'hk1@vier.com', N'Guest checked out'),
    (N'202', N'Checkout Clean', N'High', N'Completed', -84, 900, 660, 775, 821, N'hk1@vier.com', N'Guest checked out'),
    (N'207', N'Checkout Clean', N'High', N'Completed', -82, 900, 660, 758, 813, N'hk4@vier.com', N'Guest checked out'),
    (N'305', N'Checkout Clean', N'High', N'Completed', -84, 900, 660, 730, 799, N'hk6@vier.com', N'Guest checked out'),
    (N'608', N'Checkout Clean', N'High', N'Completed', -85, 900, 660, 727, 797, N'hk5@vier.com', N'Guest checked out'),
    (N'208', N'Checkout Clean', N'High', N'Completed', -84, 900, 660, 772, 820, N'hk5@vier.com', N'Guest checked out'),
    (N'208', N'Checkout Clean', N'High', N'Completed', -78, 900, 660, 724, 791, N'hk9@vier.com', N'Guest checked out'),
    (N'305', N'Checkout Clean', N'High', N'Completed', -81, 900, 660, 780, 825, N'hk7@vier.com', N'Guest checked out'),
    (N'209', N'Checkout Clean', N'High', N'Completed', -80, 900, 660, 758, 794, N'hk4@vier.com', N'Guest checked out'),
    (N'407', N'Checkout Clean', N'High', N'Completed', -79, 900, 660, 759, 800, N'hk1@vier.com', N'Guest checked out'),
    (N'304', N'Checkout Clean', N'High', N'Completed', -78, 900, 660, 803, 863, N'hk5@vier.com', N'Guest checked out'),
    (N'503', N'Checkout Clean', N'High', N'Completed', -76, 900, 660, 759, 819, N'hk4@vier.com', N'Guest checked out'),
    (N'509', N'Checkout Clean', N'High', N'Completed', -79, 900, 660, 721, 788, N'hk7@vier.com', N'Guest checked out'),
    (N'206', N'Checkout Clean', N'High', N'Completed', -76, 900, 660, 736, 807, N'hk1@vier.com', N'Guest checked out'),
    (N'307', N'Checkout Clean', N'High', N'Completed', -79, 900, 660, 677, 738, N'hk4@vier.com', N'Guest checked out'),
    (N'607', N'Checkout Clean', N'High', N'Completed', -76, 900, 660, 696, 751, N'hk6@vier.com', N'Guest checked out'),
    (N'310', N'Checkout Clean', N'High', N'Completed', -77, 900, 660, 694, 729, N'hk8@vier.com', N'Guest checked out'),
    (N'406', N'Checkout Clean', N'High', N'Completed', -77, 900, 660, 744, 809, N'hk7@vier.com', N'Guest checked out'),
    (N'507', N'Checkout Clean', N'High', N'Completed', -76, 900, 660, 697, 768, N'hk8@vier.com', N'Guest checked out'),
    (N'401', N'Checkout Clean', N'High', N'Completed', -75, 900, 660, 665, 723, N'hk6@vier.com', N'Guest checked out'),
    (N'601', N'Checkout Clean', N'High', N'Completed', -77, 900, 660, 753, 811, N'hk9@vier.com', N'Guest checked out'),
    (N'602', N'Checkout Clean', N'High', N'Completed', -76, 900, 660, 772, 823, N'hk7@vier.com', N'Guest checked out'),
    (N'506', N'Checkout Clean', N'High', N'Completed', -75, 900, 660, 678, 734, N'hk4@vier.com', N'Guest checked out'),
    (N'502', N'Checkout Clean', N'High', N'Completed', -73, 900, 660, 717, 756, N'hk8@vier.com', N'Guest checked out'),
    (N'103', N'Checkout Clean', N'High', N'Completed', -73, 900, 660, 733, 772, N'hk2@vier.com', N'Guest checked out'),
    (N'305', N'Checkout Clean', N'High', N'Completed', -74, 900, 660, 803, 845, N'hk2@vier.com', N'Guest checked out'),
    (N'408', N'Checkout Clean', N'High', N'Completed', -74, 900, 660, 716, 760, N'hk8@vier.com', N'Guest checked out'),
    (N'605', N'Checkout Clean', N'High', N'Completed', -73, 900, 660, 702, 769, N'hk10@vier.com', N'Guest checked out'),
    (N'308', N'Checkout Clean', N'High', N'Completed', -71, 900, 660, 740, 813, N'hk10@vier.com', N'Guest checked out'),
    (N'501', N'Checkout Clean', N'High', N'Completed', -73, 900, 660, 717, 784, N'hk2@vier.com', N'Guest checked out'),
    (N'102', N'Checkout Clean', N'High', N'Completed', -68, 900, 660, 789, 831, N'hk2@vier.com', N'Guest checked out'),
    (N'104', N'Checkout Clean', N'High', N'Completed', -68, 900, 660, 793, 857, N'hk2@vier.com', N'Guest checked out'),
    (N'110', N'Checkout Clean', N'High', N'Completed', -67, 900, 660, 736, 803, N'hk3@vier.com', N'Guest checked out'),
    (N'406', N'Checkout Clean', N'High', N'Completed', -68, 900, 660, 781, 851, N'hk7@vier.com', N'Guest checked out'),
    (N'407', N'Checkout Clean', N'High', N'Completed', -66, 900, 660, 773, 823, N'hk9@vier.com', N'Guest checked out'),
    (N'408', N'Checkout Clean', N'High', N'Completed', -70, 900, 660, 746, 787, N'hk4@vier.com', N'Guest checked out'),
    (N'109', N'Checkout Clean', N'High', N'Completed', -69, 900, 660, 717, 775, N'hk6@vier.com', N'Guest checked out'),
    (N'204', N'Checkout Clean', N'High', N'Completed', -69, 900, 660, 722, 787, N'hk7@vier.com', N'Guest checked out'),
    (N'402', N'Checkout Clean', N'High', N'Completed', -67, 900, 660, 780, 833, N'hk1@vier.com', N'Guest checked out'),
    (N'405', N'Checkout Clean', N'High', N'Completed', -68, 900, 660, 786, 854, N'hk3@vier.com', N'Guest checked out'),
    (N'503', N'Checkout Clean', N'High', N'Completed', -67, 900, 660, 709, 754, N'hk2@vier.com', N'Guest checked out'),
    (N'301', N'Checkout Clean', N'High', N'Completed', -66, 900, 660, 722, 793, N'hk4@vier.com', N'Guest checked out'),
    (N'307', N'Checkout Clean', N'High', N'Completed', -64, 900, 660, 724, 798, N'hk3@vier.com', N'Guest checked out'),
    (N'110', N'Checkout Clean', N'High', N'Completed', -60, 900, 660, 708, 753, N'hk10@vier.com', N'Guest checked out'),
    (N'204', N'Checkout Clean', N'High', N'Completed', -62, 900, 660, 680, 723, N'hk9@vier.com', N'Guest checked out'),
    (N'404', N'Checkout Clean', N'High', N'Completed', -60, 900, 660, 672, 734, N'hk2@vier.com', N'Guest checked out'),
    (N'502', N'Checkout Clean', N'High', N'Completed', -63, 900, 660, 784, 831, N'hk10@vier.com', N'Guest checked out'),
    (N'301', N'Checkout Clean', N'High', N'Completed', -62, 900, 660, 704, 750, N'hk7@vier.com', N'Guest checked out'),
    (N'102', N'Checkout Clean', N'High', N'Completed', -59, 900, 660, 725, 792, N'hk8@vier.com', N'Guest checked out'),
    (N'303', N'Checkout Clean', N'High', N'Completed', -59, 900, 660, 777, 821, N'hk3@vier.com', N'Guest checked out'),
    (N'506', N'Checkout Clean', N'High', N'Completed', -58, 900, 660, 751, 791, N'hk10@vier.com', N'Guest checked out'),
    (N'507', N'Checkout Clean', N'High', N'Completed', -59, 900, 660, 719, 768, N'hk3@vier.com', N'Guest checked out'),
    (N'605', N'Checkout Clean', N'High', N'Completed', -61, 900, 660, 697, 749, N'hk4@vier.com', N'Guest checked out'),
    (N'208', N'Checkout Clean', N'High', N'Completed', -58, 900, 660, 797, 843, N'hk4@vier.com', N'Guest checked out'),
    (N'603', N'Checkout Clean', N'High', N'Completed', -57, 900, 660, 693, 750, N'hk10@vier.com', N'Guest checked out'),
    (N'608', N'Checkout Clean', N'High', N'Completed', -58, 900, 660, 686, 751, N'hk3@vier.com', N'Guest checked out'),
    (N'109', N'Checkout Clean', N'High', N'Completed', -56, 900, 660, 744, 782, N'hk5@vier.com', N'Guest checked out'),
    (N'209', N'Checkout Clean', N'High', N'Completed', -58, 900, 660, 714, 761, N'hk4@vier.com', N'Guest checked out'),
    (N'501', N'Checkout Clean', N'High', N'Completed', -57, 900, 660, 781, 855, N'hk1@vier.com', N'Guest checked out'),
    (N'609', N'Checkout Clean', N'High', N'Completed', -56, 900, 660, 770, 829, N'hk7@vier.com', N'Guest checked out'),
    (N'201', N'Checkout Clean', N'High', N'Completed', -57, 900, 660, 670, 724, N'hk1@vier.com', N'Guest checked out'),
    (N'602', N'Checkout Clean', N'High', N'Completed', -57, 900, 660, 749, 809, N'hk10@vier.com', N'Guest checked out'),
    (N'503', N'Checkout Clean', N'High', N'Completed', -53, 900, 660, 773, 839, N'hk9@vier.com', N'Guest checked out'),
    (N'504', N'Checkout Clean', N'High', N'Completed', -55, 900, 660, 741, 788, N'hk1@vier.com', N'Guest checked out'),
    (N'508', N'Checkout Clean', N'High', N'Completed', -56, 900, 660, 770, 813, N'hk9@vier.com', N'Guest checked out'),
    (N'305', N'Checkout Clean', N'High', N'Completed', -55, 900, 660, 684, 758, N'hk2@vier.com', N'Guest checked out'),
    (N'309', N'Checkout Clean', N'High', N'Completed', -56, 900, 660, 795, 861, N'hk10@vier.com', N'Guest checked out'),
    (N'404', N'Checkout Clean', N'High', N'Completed', -55, 900, 660, 685, 743, N'hk2@vier.com', N'Guest checked out'),
    (N'508', N'Checkout Clean', N'High', N'Completed', -52, 900, 660, 676, 748, N'hk10@vier.com', N'Guest checked out'),
    (N'610', N'Checkout Clean', N'High', N'Completed', -52, 900, 660, 798, 858, N'hk5@vier.com', N'Guest checked out'),
    (N'104', N'Checkout Clean', N'High', N'Completed', -50, 900, 660, 787, 855, N'hk10@vier.com', N'Guest checked out'),
    (N'209', N'Checkout Clean', N'High', N'Completed', -53, 900, 660, 737, 774, N'hk2@vier.com', N'Guest checked out'),
    (N'105', N'Checkout Clean', N'High', N'Completed', -49, 900, 660, 807, 859, N'hk1@vier.com', N'Guest checked out'),
    (N'208', N'Checkout Clean', N'High', N'Completed', -50, 900, 660, 779, 828, N'hk8@vier.com', N'Guest checked out'),
    (N'602', N'Checkout Clean', N'High', N'Completed', -49, 900, 660, 704, 767, N'hk10@vier.com', N'Guest checked out'),
    (N'304', N'Checkout Clean', N'High', N'Completed', -49, 900, 660, 752, 807, N'hk1@vier.com', N'Guest checked out'),
    (N'107', N'Checkout Clean', N'High', N'Completed', -46, 900, 660, 767, 809, N'hk1@vier.com', N'Guest checked out'),
    (N'303', N'Checkout Clean', N'High', N'Completed', -46, 900, 660, 732, 802, N'hk6@vier.com', N'Guest checked out'),
    (N'409', N'Checkout Clean', N'High', N'Completed', -46, 900, 660, 683, 734, N'hk5@vier.com', N'Guest checked out'),
    (N'410', N'Checkout Clean', N'High', N'Completed', -44, 900, 660, 717, 763, N'hk7@vier.com', N'Guest checked out'),
    (N'410', N'Daily Service', N'Normal', N'Completed', -45, 1020, 420, 726, 756, N'hk9@vier.com', N'Daily clean'),
    (N'607', N'Checkout Clean', N'High', N'Completed', -45, 900, 660, 794, 847, N'hk6@vier.com', N'Guest checked out'),
    (N'204', N'Checkout Clean', N'High', N'Completed', -44, 900, 660, 742, 797, N'hk8@vier.com', N'Guest checked out'),
    (N'204', N'Daily Service', N'Normal', N'Completed', -45, 1020, 420, 665, 695, N'hk8@vier.com', N'Daily clean'),
    (N'401', N'Checkout Clean', N'High', N'Completed', -46, 900, 660, 718, 772, N'hk3@vier.com', N'Guest checked out'),
    (N'501', N'Checkout Clean', N'High', N'Completed', -46, 900, 660, 788, 842, N'hk10@vier.com', N'Guest checked out'),
    (N'202', N'Checkout Clean', N'High', N'Completed', -46, 900, 660, 747, 788, N'hk2@vier.com', N'Guest checked out'),
    (N'301', N'Checkout Clean', N'High', N'Completed', -44, 900, 660, 793, 859, N'hk10@vier.com', N'Guest checked out'),
    (N'609', N'Checkout Clean', N'High', N'Completed', -46, 900, 660, 687, 740, N'hk3@vier.com', N'Guest checked out'),
    (N'302', N'Checkout Clean', N'High', N'Completed', -43, 900, 660, 670, 721, N'hk7@vier.com', N'Guest checked out'),
    (N'302', N'Daily Service', N'Normal', N'Completed', -44, 1020, 420, 629, 657, N'hk5@vier.com', N'Daily clean'),
    (N'303', N'Checkout Clean', N'High', N'Completed', -44, 900, 660, 726, 797, N'hk6@vier.com', N'Guest checked out'),
    (N'307', N'Checkout Clean', N'High', N'Completed', -42, 900, 660, 705, 745, N'hk3@vier.com', N'Guest checked out'),
    (N'307', N'Daily Service', N'Normal', N'Completed', -44, 1020, 420, 641, 673, N'hk6@vier.com', N'Daily clean'),
    (N'307', N'Daily Service', N'Normal', N'Completed', -43, 1020, 420, 559, 584, N'hk7@vier.com', N'Daily clean'),
    (N'602', N'Checkout Clean', N'High', N'Completed', -43, 900, 660, 734, 807, N'hk2@vier.com', N'Guest checked out'),
    (N'602', N'Daily Service', N'Normal', N'Skipped (DND)', -44, 1020, 420, NULL, 674, N'hk7@vier.com', N'Daily clean'),
    (N'205', N'Checkout Clean', N'High', N'Completed', -41, 900, 660, 789, 855, N'hk7@vier.com', N'Guest checked out'),
    (N'205', N'Daily Service', N'Normal', N'Completed', -43, 1020, 420, 549, 575, N'hk9@vier.com', N'Daily clean'),
    (N'407', N'Checkout Clean', N'High', N'Completed', -41, 900, 660, 674, 731, N'hk5@vier.com', N'Guest checked out'),
    (N'407', N'Daily Service', N'Normal', N'Skipped (DND)', -42, 1020, 420, NULL, 603, N'hk4@vier.com', N'Daily clean'),
    (N'609', N'Checkout Clean', N'High', N'Completed', -40, 900, 660, 719, 777, N'hk7@vier.com', N'Guest checked out'),
    (N'609', N'Daily Service', N'Normal', N'Completed', -41, 1020, 420, 750, 784, N'hk8@vier.com', N'Daily clean'),
    (N'206', N'Checkout Clean', N'High', N'Completed', -38, 900, 660, 776, 825, N'hk2@vier.com', N'Guest checked out'),
    (N'206', N'Daily Service', N'Normal', N'Completed', -39, 1020, 420, 600, 623, N'hk2@vier.com', N'Daily clean'),
    (N'606', N'Checkout Clean', N'High', N'Completed', -36, 900, 660, 810, 884, N'hk3@vier.com', N'Guest checked out'),
    (N'606', N'Daily Service', N'Normal', N'Completed', -40, 1020, 420, 552, 587, N'hk10@vier.com', N'Daily clean'),
    (N'606', N'Daily Service', N'Normal', N'Completed', -39, 1020, 420, 718, 746, N'hk7@vier.com', N'Daily clean'),
    (N'606', N'Daily Service', N'Normal', N'Completed', -38, 1020, 420, 569, 596, N'hk5@vier.com', N'Daily clean'),
    (N'606', N'Daily Service', N'Normal', N'Completed', -37, 1020, 420, 651, 687, N'hk8@vier.com', N'Daily clean'),
    (N'105', N'Checkout Clean', N'High', N'Completed', -37, 900, 660, 795, 848, N'hk9@vier.com', N'Guest checked out'),
    (N'105', N'Daily Service', N'Normal', N'Completed', -38, 1020, 420, 575, 603, N'hk10@vier.com', N'Daily clean'),
    (N'207', N'Checkout Clean', N'High', N'Completed', -35, 900, 660, 785, 849, N'hk2@vier.com', N'Guest checked out'),
    (N'207', N'Daily Service', N'Normal', N'Completed', -38, 1020, 420, 622, 648, N'hk1@vier.com', N'Daily clean'),
    (N'207', N'Daily Service', N'Normal', N'Completed', -37, 1020, 420, 687, 720, N'hk3@vier.com', N'Daily clean'),
    (N'207', N'Daily Service', N'Normal', N'Completed', -36, 1020, 420, 751, 776, N'hk9@vier.com', N'Daily clean'),
    (N'305', N'Checkout Clean', N'High', N'Completed', -35, 900, 660, 752, 800, N'hk7@vier.com', N'Guest checked out'),
    (N'305', N'Daily Service', N'Normal', N'Completed', -38, 1020, 420, 647, 680, N'hk6@vier.com', N'Daily clean'),
    (N'305', N'Daily Service', N'Normal', N'Completed', -36, 1020, 420, 750, 773, N'hk2@vier.com', N'Daily clean'),
    (N'603', N'Checkout Clean', N'High', N'Completed', -38, 900, 660, 735, 801, N'hk2@vier.com', N'Guest checked out'),
    (N'603', N'Daily Service', N'Normal', N'Completed', -39, 1020, 420, 811, 837, N'hk2@vier.com', N'Daily clean'),
    (N'110', N'Checkout Clean', N'High', N'Completed', -37, 900, 660, 707, 772, N'hk3@vier.com', N'Guest checked out'),
    (N'110', N'Daily Service', N'Normal', N'Completed', -38, 1020, 420, 573, 601, N'hk2@vier.com', N'Daily clean'),
    (N'403', N'Checkout Clean', N'High', N'Completed', -36, 900, 660, 751, 819, N'hk2@vier.com', N'Guest checked out'),
    (N'403', N'Daily Service', N'Normal', N'Completed', -38, 1020, 420, 752, 777, N'hk4@vier.com', N'Daily clean'),
    (N'403', N'Daily Service', N'Normal', N'Completed', -37, 1020, 420, 839, 860, N'hk6@vier.com', N'Daily clean'),
    (N'108', N'Checkout Clean', N'High', N'Completed', -37, 900, 660, 753, 795, N'hk3@vier.com', N'Guest checked out'),
    (N'307', N'Checkout Clean', N'High', N'Completed', -36, 900, 660, 690, 763, N'hk3@vier.com', N'Guest checked out'),
    (N'307', N'Daily Service', N'Normal', N'Completed', -37, 1020, 420, 760, 783, N'hk8@vier.com', N'Daily clean'),
    (N'205', N'Checkout Clean', N'High', N'Completed', -33, 900, 660, 776, 816, N'hk1@vier.com', N'Guest checked out'),
    (N'205', N'Daily Service', N'Normal', N'Completed', -35, 1020, 420, 688, 724, N'hk6@vier.com', N'Daily clean'),
    (N'108', N'Checkout Clean', N'High', N'Completed', -35, 900, 660, 722, 774, N'hk6@vier.com', N'Guest checked out'),
    (N'608', N'Checkout Clean', N'High', N'Completed', -33, 900, 660, 689, 738, N'hk5@vier.com', N'Guest checked out'),
    (N'608', N'Daily Service', N'Normal', N'Completed', -34, 1020, 420, 734, 766, N'hk9@vier.com', N'Daily clean'),
    (N'602', N'Checkout Clean', N'High', N'Completed', -31, 900, 660, 727, 767, N'hk3@vier.com', N'Guest checked out'),
    (N'304', N'Checkout Clean', N'High', N'Completed', -31, 900, 660, 684, 758, N'hk5@vier.com', N'Guest checked out'),
    (N'304', N'Daily Service', N'Normal', N'Completed', -32, 1020, 420, 699, 722, N'hk2@vier.com', N'Daily clean'),
    (N'105', N'Checkout Clean', N'High', N'Completed', -27, 900, 660, 667, 719, N'hk6@vier.com', N'Guest checked out'),
    (N'105', N'Daily Service', N'Normal', N'Completed', -31, 1020, 420, 577, 601, N'hk6@vier.com', N'Daily clean'),
    (N'105', N'Daily Service', N'Normal', N'Completed', -30, 1020, 420, 785, 824, N'hk7@vier.com', N'Daily clean'),
    (N'105', N'Daily Service', N'Normal', N'Completed', -29, 1020, 420, 598, 618, N'hk2@vier.com', N'Daily clean'),
    (N'105', N'Daily Service', N'Normal', N'Completed', -28, 1020, 420, 540, 563, N'hk9@vier.com', N'Daily clean'),
    (N'305', N'Checkout Clean', N'High', N'Completed', -28, 900, 660, 673, 733, N'hk2@vier.com', N'Guest checked out'),
    (N'305', N'Daily Service', N'Normal', N'Completed', -31, 1020, 420, 816, 841, N'hk7@vier.com', N'Daily clean'),
    (N'305', N'Daily Service', N'Normal', N'Completed', -29, 1020, 420, 737, 758, N'hk6@vier.com', N'Daily clean'),
    (N'508', N'Checkout Clean', N'High', N'Completed', -30, 900, 660, 696, 737, N'hk4@vier.com', N'Guest checked out'),
    (N'508', N'Daily Service', N'Normal', N'Completed', -31, 1020, 420, 690, 728, N'hk10@vier.com', N'Daily clean'),
    (N'204', N'Checkout Clean', N'High', N'Completed', -29, 900, 660, 716, 754, N'hk7@vier.com', N'Guest checked out'),
    (N'205', N'Checkout Clean', N'High', N'Completed', -28, 900, 660, 749, 815, N'hk2@vier.com', N'Guest checked out'),
    (N'205', N'Daily Service', N'Normal', N'Skipped (DND)', -30, 1020, 420, NULL, 704, N'hk8@vier.com', N'Daily clean'),
    (N'205', N'Daily Service', N'Normal', N'Completed', -29, 1020, 420, 621, 655, N'hk4@vier.com', N'Daily clean'),
    (N'402', N'Checkout Clean', N'High', N'Completed', -29, 900, 660, 705, 747, N'hk5@vier.com', N'Guest checked out'),
    (N'201', N'Checkout Clean', N'High', N'Completed', -27, 900, 660, 703, 760, N'hk1@vier.com', N'Guest checked out'),
    (N'505', N'Checkout Clean', N'High', N'Completed', -26, 900, 660, 724, 798, N'hk8@vier.com', N'Guest checked out'),
    (N'505', N'Daily Service', N'Normal', N'Completed', -27, 1020, 420, 715, 738, N'hk5@vier.com', N'Daily clean'),
    (N'406', N'Checkout Clean', N'High', N'Completed', -25, 900, 660, 666, 714, N'hk10@vier.com', N'Guest checked out'),
    (N'406', N'Daily Service', N'Normal', N'Skipped (DND)', -26, 1020, 420, NULL, 652, N'hk3@vier.com', N'Daily clean'),
    (N'504', N'Checkout Clean', N'High', N'Completed', -24, 900, 660, 776, 832, N'hk4@vier.com', N'Guest checked out'),
    (N'504', N'Daily Service', N'Normal', N'Completed', -26, 1020, 420, 691, 722, N'hk6@vier.com', N'Daily clean'),
    (N'504', N'Daily Service', N'Normal', N'Skipped (DND)', -25, 1020, 420, NULL, 721, N'hk4@vier.com', N'Daily clean'),
    (N'308', N'Checkout Clean', N'High', N'Completed', -23, 900, 660, 747, 811, N'hk3@vier.com', N'Guest checked out'),
    (N'308', N'Daily Service', N'Normal', N'Completed', -25, 1020, 420, 606, 626, N'hk4@vier.com', N'Daily clean'),
    (N'308', N'Daily Service', N'Normal', N'Completed', -24, 1020, 420, 821, 857, N'hk7@vier.com', N'Daily clean'),
    (N'502', N'Checkout Clean', N'High', N'Completed', -24, 900, 660, 801, 841, N'hk6@vier.com', N'Guest checked out'),
    (N'502', N'Daily Service', N'Normal', N'Completed', -25, 1020, 420, 826, 851, N'hk1@vier.com', N'Daily clean'),
    (N'610', N'Checkout Clean', N'High', N'Completed', -25, 900, 660, 751, 823, N'hk6@vier.com', N'Guest checked out'),
    (N'301', N'Checkout Clean', N'High', N'Completed', -20, 900, 660, 695, 760, N'hk5@vier.com', N'Guest checked out'),
    (N'301', N'Daily Service', N'Normal', N'Completed', -22, 1020, 420, 758, 793, N'hk6@vier.com', N'Daily clean'),
    (N'305', N'Checkout Clean', N'High', N'Completed', -23, 900, 660, 770, 824, N'hk5@vier.com', N'Guest checked out'),
    (N'305', N'Daily Service', N'Normal', N'Completed', -24, 1020, 420, 770, 790, N'hk3@vier.com', N'Daily clean'),
    (N'407', N'Checkout Clean', N'High', N'Completed', -21, 900, 660, 801, 874, N'hk5@vier.com', N'Guest checked out'),
    (N'407', N'Daily Service', N'Normal', N'Completed', -23, 1020, 420, 636, 661, N'hk5@vier.com', N'Daily clean'),
    (N'407', N'Daily Service', N'Normal', N'Completed', -22, 1020, 420, 567, 594, N'hk3@vier.com', N'Daily clean'),
    (N'206', N'Checkout Clean', N'High', N'Completed', -18, 900, 660, 764, 816, N'hk3@vier.com', N'Guest checked out'),
    (N'206', N'Daily Service', N'Normal', N'Completed', -22, 1020, 420, 722, 759, N'hk10@vier.com', N'Daily clean'),
    (N'206', N'Daily Service', N'Normal', N'Skipped (DND)', -21, 1020, 420, NULL, 567, N'hk6@vier.com', N'Daily clean'),
    (N'206', N'Daily Service', N'Normal', N'Completed', -20, 1020, 420, 568, 603, N'hk7@vier.com', N'Daily clean'),
    (N'206', N'Daily Service', N'Normal', N'Completed', -19, 1020, 420, 785, 825, N'hk8@vier.com', N'Daily clean'),
    (N'303', N'Checkout Clean', N'High', N'Completed', -21, 900, 660, 803, 843, N'hk6@vier.com', N'Guest checked out'),
    (N'303', N'Daily Service', N'Normal', N'Completed', -22, 1020, 420, 691, 721, N'hk10@vier.com', N'Daily clean'),
    (N'408', N'Checkout Clean', N'High', N'Completed', -20, 900, 660, 754, 803, N'hk7@vier.com', N'Guest checked out'),
    (N'408', N'Daily Service', N'Normal', N'Completed', -22, 1020, 420, 632, 672, N'hk1@vier.com', N'Daily clean'),
    (N'408', N'Daily Service', N'Normal', N'Completed', -21, 1020, 420, 615, 652, N'hk1@vier.com', N'Daily clean'),
    (N'409', N'Checkout Clean', N'High', N'Completed', -19, 900, 660, 727, 768, N'hk5@vier.com', N'Guest checked out'),
    (N'409', N'Daily Service', N'Normal', N'Completed', -21, 1020, 420, 579, 610, N'hk3@vier.com', N'Daily clean'),
    (N'409', N'Daily Service', N'Normal', N'Completed', -20, 1020, 420, 801, 821, N'hk5@vier.com', N'Daily clean'),
    (N'108', N'Checkout Clean', N'High', N'Completed', -18, 900, 660, 707, 765, N'hk3@vier.com', N'Guest checked out'),
    (N'108', N'Daily Service', N'Normal', N'Completed', -20, 1020, 420, 737, 761, N'hk1@vier.com', N'Daily clean'),
    (N'108', N'Daily Service', N'Normal', N'Completed', -19, 1020, 420, 791, 820, N'hk6@vier.com', N'Daily clean'),
    (N'410', N'Checkout Clean', N'High', N'Completed', -19, 900, 660, 725, 781, N'hk10@vier.com', N'Guest checked out'),
    (N'505', N'Checkout Clean', N'High', N'Completed', -19, 900, 660, 761, 807, N'hk7@vier.com', N'Guest checked out'),
    (N'505', N'Daily Service', N'Normal', N'Completed', -20, 1020, 420, 610, 638, N'hk1@vier.com', N'Daily clean'),
    (N'510', N'Checkout Clean', N'High', N'Completed', -17, 900, 660, 681, 752, N'hk2@vier.com', N'Guest checked out'),
    (N'510', N'Daily Service', N'Normal', N'Skipped (DND)', -19, 1020, 420, NULL, 601, N'hk7@vier.com', N'Daily clean'),
    (N'510', N'Daily Service', N'Normal', N'Completed', -18, 1020, 420, 581, 605, N'hk5@vier.com', N'Daily clean'),
    (N'603', N'Checkout Clean', N'High', N'Completed', -16, 900, 660, 746, 804, N'hk3@vier.com', N'Guest checked out'),
    (N'603', N'Daily Service', N'Normal', N'Completed', -20, 1020, 420, 727, 767, N'hk6@vier.com', N'Daily clean'),
    (N'603', N'Daily Service', N'Normal', N'Completed', -19, 1020, 420, 607, 629, N'hk7@vier.com', N'Daily clean'),
    (N'603', N'Daily Service', N'Normal', N'Completed', -18, 1020, 420, 688, 715, N'hk4@vier.com', N'Daily clean'),
    (N'406', N'Checkout Clean', N'High', N'Completed', -17, 900, 660, 671, 726, N'hk6@vier.com', N'Guest checked out'),
    (N'406', N'Daily Service', N'Normal', N'Completed', -19, 1020, 420, 611, 643, N'hk7@vier.com', N'Daily clean'),
    (N'406', N'Daily Service', N'Normal', N'Completed', -18, 1020, 420, 622, 648, N'hk2@vier.com', N'Daily clean'),
    (N'507', N'Checkout Clean', N'High', N'Completed', -17, 900, 660, 806, 870, N'hk3@vier.com', N'Guest checked out'),
    (N'507', N'Daily Service', N'Normal', N'Completed', -19, 1020, 420, 620, 657, N'hk10@vier.com', N'Daily clean'),
    (N'507', N'Daily Service', N'Normal', N'Completed', -18, 1020, 420, 631, 662, N'hk3@vier.com', N'Daily clean'),
    (N'609', N'Checkout Clean', N'High', N'Completed', -18, 900, 660, 783, 833, N'hk6@vier.com', N'Guest checked out'),
    (N'109', N'Checkout Clean', N'High', N'Completed', -16, 900, 660, 700, 735, N'hk7@vier.com', N'Guest checked out'),
    (N'109', N'Daily Service', N'Normal', N'Completed', -17, 1020, 420, 821, 860, N'hk7@vier.com', N'Daily clean'),
    (N'207', N'Checkout Clean', N'High', N'Completed', -14, 900, 660, 789, 853, N'hk10@vier.com', N'Guest checked out'),
    (N'207', N'Daily Service', N'Normal', N'Completed', -16, 1020, 420, 584, 617, N'hk9@vier.com', N'Daily clean'),
    (N'207', N'Daily Service', N'Normal', N'Skipped (DND)', -15, 1020, 420, NULL, 646, N'hk6@vier.com', N'Daily clean'),
    (N'209', N'Checkout Clean', N'High', N'Completed', -15, 900, 660, 786, 844, N'hk10@vier.com', N'Guest checked out'),
    (N'209', N'Daily Service', N'Normal', N'Skipped (DND)', -17, 1020, 420, NULL, 768, N'hk1@vier.com', N'Daily clean'),
    (N'209', N'Daily Service', N'Normal', N'Completed', -16, 1020, 420, 540, 565, N'hk4@vier.com', N'Daily clean'),
    (N'310', N'Checkout Clean', N'High', N'Completed', -17, 900, 660, 802, 845, N'hk1@vier.com', N'Guest checked out'),
    (N'509', N'Checkout Clean', N'High', N'Completed', -15, 900, 660, 783, 824, N'hk8@vier.com', N'Guest checked out'),
    (N'202', N'Checkout Clean', N'High', N'Completed', -16, 900, 660, 673, 710, N'hk3@vier.com', N'Guest checked out'),
    (N'103', N'Checkout Clean', N'High', N'Completed', -11, 900, 660, 677, 715, N'hk7@vier.com', N'Guest checked out'),
    (N'103', N'Daily Service', N'Normal', N'Completed', -14, 1020, 420, 618, 656, N'hk3@vier.com', N'Daily clean'),
    (N'103', N'Daily Service', N'Normal', N'Skipped (DND)', -13, 1020, 420, NULL, 755, N'hk7@vier.com', N'Daily clean'),
    (N'103', N'Daily Service', N'Normal', N'Completed', -12, 1020, 420, 655, 678, N'hk3@vier.com', N'Daily clean'),
    (N'309', N'Checkout Clean', N'High', N'Completed', -12, 900, 660, 718, 761, N'hk10@vier.com', N'Guest checked out'),
    (N'309', N'Daily Service', N'Normal', N'Completed', -14, 1020, 420, 546, 581, N'hk6@vier.com', N'Daily clean'),
    (N'309', N'Daily Service', N'Normal', N'Completed', -13, 1020, 420, 695, 719, N'hk3@vier.com', N'Daily clean'),
    (N'308', N'Checkout Clean', N'High', N'Completed', -11, 900, 660, 753, 815, N'hk9@vier.com', N'Guest checked out'),
    (N'308', N'Daily Service', N'Normal', N'Skipped (DND)', -13, 1020, 420, NULL, 633, N'hk1@vier.com', N'Daily clean'),
    (N'308', N'Daily Service', N'Normal', N'Completed', -12, 1020, 420, 578, 608, N'hk6@vier.com', N'Daily clean'),
    (N'508', N'Checkout Clean', N'High', N'Completed', -9, 900, 660, 724, 768, N'hk7@vier.com', N'Guest checked out'),
    (N'508', N'Daily Service', N'Normal', N'Completed', -13, 1020, 420, 688, 709, N'hk6@vier.com', N'Daily clean'),
    (N'508', N'Daily Service', N'Normal', N'Completed', -12, 1020, 420, 599, 639, N'hk10@vier.com', N'Daily clean'),
    (N'508', N'Daily Service', N'Normal', N'Completed', -11, 1020, 420, 724, 759, N'hk8@vier.com', N'Daily clean'),
    (N'508', N'Daily Service', N'Normal', N'Completed', -10, 1020, 420, 683, 705, N'hk7@vier.com', N'Daily clean'),
    (N'603', N'Checkout Clean', N'High', N'Completed', -12, 900, 660, 809, 864, N'hk3@vier.com', N'Guest checked out'),
    (N'603', N'Daily Service', N'Normal', N'Completed', -13, 1020, 420, 736, 771, N'hk7@vier.com', N'Daily clean'),
    (N'608', N'Checkout Clean', N'High', N'Completed', -12, 900, 660, 744, 784, N'hk4@vier.com', N'Guest checked out'),
    (N'608', N'Daily Service', N'Normal', N'Completed', -13, 1020, 420, 772, 799, N'hk7@vier.com', N'Daily clean'),
    (N'105', N'Checkout Clean', N'High', N'Completed', -8, 900, 660, 791, 834, N'hk6@vier.com', N'Guest checked out'),
    (N'105', N'Daily Service', N'Normal', N'Completed', -12, 1020, 420, 645, 684, N'hk1@vier.com', N'Daily clean'),
    (N'105', N'Daily Service', N'Normal', N'Completed', -10, 1020, 420, 803, 840, N'hk5@vier.com', N'Daily clean'),
    (N'105', N'Daily Service', N'Normal', N'Skipped (DND)', -9, 1020, 420, NULL, 779, N'hk10@vier.com', N'Daily clean'),
    (N'306', N'Checkout Clean', N'High', N'Completed', -11, 900, 660, 668, 713, N'hk5@vier.com', N'Guest checked out'),
    (N'306', N'Daily Service', N'Normal', N'Completed', -12, 1020, 420, 647, 671, N'hk7@vier.com', N'Daily clean'),
    (N'404', N'Checkout Clean', N'High', N'Completed', -11, 900, 660, 703, 768, N'hk9@vier.com', N'Guest checked out'),
    (N'404', N'Daily Service', N'Normal', N'Completed', -12, 1020, 420, 676, 713, N'hk8@vier.com', N'Daily clean'),
    (N'610', N'Checkout Clean', N'High', N'Completed', -12, 900, 660, 755, 794, N'hk8@vier.com', N'Guest checked out'),
    (N'101', N'Checkout Clean', N'High', N'Completed', -10, 900, 660, 682, 725, N'hk1@vier.com', N'Guest checked out'),
    (N'101', N'Daily Service', N'Normal', N'Completed', -11, 1020, 420, 661, 682, N'hk7@vier.com', N'Daily clean'),
    (N'510', N'Checkout Clean', N'High', N'Completed', -10, 900, 660, 799, 850, N'hk5@vier.com', N'Guest checked out'),
    (N'510', N'Daily Service', N'Normal', N'Skipped (DND)', -11, 1020, 420, NULL, 816, N'hk3@vier.com', N'Daily clean'),
    (N'403', N'Checkout Clean', N'High', N'Completed', -10, 900, 660, 744, 813, N'hk6@vier.com', N'Guest checked out'),
    (N'605', N'Checkout Clean', N'High', N'Completed', -5, 900, 660, 754, 807, N'hk6@vier.com', N'Guest checked out'),
    (N'605', N'Daily Service', N'Normal', N'Completed', -9, 1020, 420, 631, 651, N'hk3@vier.com', N'Daily clean'),
    (N'605', N'Daily Service', N'Normal', N'Completed', -8, 1020, 420, 785, 810, N'hk6@vier.com', N'Daily clean'),
    (N'605', N'Daily Service', N'Normal', N'Completed', -7, 1020, 420, 578, 616, N'hk5@vier.com', N'Daily clean'),
    (N'504', N'Checkout Clean', N'High', N'Completed', -6, 900, 660, 803, 854, N'hk1@vier.com', N'Guest checked out'),
    (N'208', N'Checkout Clean', N'High', N'Completed', -5, 900, 660, 710, 763, N'hk10@vier.com', N'Guest checked out'),
    (N'208', N'Daily Service', N'Normal', N'Completed', -6, 1020, 420, 596, 635, N'hk10@vier.com', N'Daily clean'),
    (N'207', N'Checkout Clean', N'High', N'Completed', -4, 900, 660, 719, 778, N'hk5@vier.com', N'Guest checked out'),
    (N'508', N'Checkout Clean', N'High', N'Completed', -4, 900, 660, 780, 851, N'hk1@vier.com', N'Guest checked out'),
    (N'108', N'Checkout Clean', N'High', N'Completed', -89, 900, 660, 727, 774, N'hk6@vier.com', N'Guest checked out'),
    (N'109', N'Checkout Clean', N'High', N'Completed', -88, 900, 660, 692, 736, N'hk4@vier.com', N'Guest checked out'),
    (N'110', N'Checkout Clean', N'High', N'Completed', -87, 900, 660, 768, 830, N'hk7@vier.com', N'Guest checked out'),
    (N'101', N'Checkout Clean', N'High', N'Completed', -89, 900, 660, 804, 852, N'hk4@vier.com', N'Guest checked out'),
    (N'106', N'Checkout Clean', N'High', N'Completed', -88, 900, 660, 745, 808, N'hk2@vier.com', N'Guest checked out'),
    (N'108', N'Checkout Clean', N'High', N'Completed', -85, 900, 660, 722, 786, N'hk10@vier.com', N'Guest checked out'),
    (N'101', N'Checkout Clean', N'High', N'Completed', -86, 900, 660, 757, 818, N'hk10@vier.com', N'Guest checked out'),
    (N'109', N'Checkout Clean', N'High', N'Completed', -83, 900, 660, 793, 856, N'hk2@vier.com', N'Guest checked out'),
    (N'106', N'Checkout Clean', N'High', N'Completed', -84, 900, 660, 720, 773, N'hk10@vier.com', N'Guest checked out'),
    (N'107', N'Checkout Clean', N'High', N'Completed', -83, 900, 660, 720, 765, N'hk8@vier.com', N'Guest checked out'),
    (N'104', N'Deep Clean', N'Low', N'Completed', -66, 1080, 480, 744, 881, N'hk5@vier.com', N'Curtain wash'),
    (N'202', N'Deep Clean', N'Low', N'Completed', -83, 1080, 480, 661, 760, N'hk2@vier.com', N'Mattress flip and steam'),
    (N'607', N'Deep Clean', N'Low', N'Completed', -79, 1080, 480, 718, 859, N'hk4@vier.com', N'Carpet shampoo'),
    (N'209', N'Deep Clean', N'Low', N'Completed', -75, 1080, 480, 695, 809, N'hk6@vier.com', N'Carpet shampoo'),
    (N'303', N'Deep Clean', N'Low', N'Completed', -46, 1080, 480, 681, 773, N'hk1@vier.com', N'Curtain wash'),
    (N'604', N'Deep Clean', N'Low', N'Completed', -8, 1080, 480, 676, 802, N'hk8@vier.com', N'Curtain wash'),
    (N'405', N'Deep Clean', N'Low', N'Completed', -34, 1080, 480, 775, 891, N'hk3@vier.com', N'Mattress flip and steam'),
    (N'502', N'Deep Clean', N'Low', N'Completed', -40, 1080, 480, 751, 894, N'hk6@vier.com', N'Curtain wash'),
    (N'309', N'Deep Clean', N'Low', N'Completed', -6, 1080, 480, 824, 950, N'hk9@vier.com', N'Carpet shampoo'),
    (N'407', N'Deep Clean', N'Low', N'Completed', -57, 1080, 480, 604, 697, N'hk1@vier.com', N'Carpet shampoo'),
    (N'302', N'Deep Clean', N'Low', N'Completed', -55, 1080, 480, 603, 699, N'hk5@vier.com', N'Mattress flip and steam'),
    (N'408', N'Deep Clean', N'Low', N'Completed', -44, 1080, 480, 771, 900, N'hk2@vier.com', N'Carpet shampoo'),
    (N'408', N'Deep Clean', N'Low', N'Completed', -33, 1080, 480, 769, 919, N'hk4@vier.com', N'Carpet shampoo'),
    (N'405', N'Deep Clean', N'Low', N'Completed', -16, 1080, 480, 673, 810, N'hk7@vier.com', N'Carpet shampoo');

INSERT INTO HousekeepingTask (RoomNumber, TaskType, Priority, Status, Notes, ReadyBy, CreatedAt, AssignedAt, StartedAt, CompletedAt, AssignedToEmail)
SELECT h.Room, h.TaskType, h.Priority, h.Status, h.Notes,
       DATEADD(MINUTE, h.ReadyMin, CAST(DATEADD(DAY, h.DayOff, @today) AS DATETIME2)),
       DATEADD(MINUTE, h.CreatedMin, CAST(DATEADD(DAY, h.DayOff, @today) AS DATETIME2)),
       DATEADD(MINUTE, h.CreatedMin + 5, CAST(DATEADD(DAY, h.DayOff, @today) AS DATETIME2)),
       CASE WHEN h.StartMin IS NULL THEN NULL ELSE DATEADD(MINUTE, h.StartMin, CAST(DATEADD(DAY, h.DayOff, @today) AS DATETIME2)) END,
       DATEADD(MINUTE, h.DoneMin, CAST(DATEADD(DAY, h.DayOff, @today) AS DATETIME2)),
       h.Email
FROM @hk h;

DECLARE @mr TABLE (Seq INT, DayOff INT, Room NVARCHAR(12), Category NVARCHAR(20), Priority NVARCHAR(10), Descr NVARCHAR(500), FixNote NVARCHAR(500), CMin INT, Win INT, Cancelled BIT, StartMin INT, DoneMin INT, Email NVARCHAR(100), Late BIT);
INSERT INTO @mr VALUES
    (101, -15, N'108', N'Air-conditioning', N'Normal', N'Air-con blowing warm air.', N'Topped up gas and cleaned the coil.', 699, 180, 0, 714, 763, N'tech2@vier.com', 0),
    (101, -34, N'501', N'Air-conditioning', N'Normal', N'Air-con very noisy at night.', N'Tightened the fan mount.', 1216, 180, 0, 1227, 1328, N'tech2@vier.com', 0),
    (101, -73, N'209', N'Plumbing', N'Normal', N'Bathroom sink drains slowly.', N'Cleared the drain trap.', 1143, 180, 0, 1160, 1180, N'tech1@vier.com', 0),
    (101, -50, N'408', N'Electrical', N'Normal', N'Room key card slot not working.', N'Replaced the key card switch.', 1210, 180, 0, 1222, 1368, N'tech2@vier.com', 0),
    (101, -31, N'106', N'Furniture', N'High', N'Curtain rail loose.', N'Re-screwed the curtain rail.', 897, 60, 0, 926, 949, N'tech1@vier.com', 0),
    (101, -43, N'208', N'Other', N'Normal', N'In-room safe will not open.', N'Reset the safe code.', 1168, 180, 1, 1194, 1340, N'tech1@vier.com', 0),
    (101, -81, N'206', N'Other', N'Normal', N'In-room safe will not open.', N'Reset the safe code.', 937, 180, 0, 974, 994, N'tech2@vier.com', 1),
    (101, -53, N'604', N'Other', N'Normal', N'Door lock battery low.', N'Replaced the lock batteries.', 858, 180, 0, 892, 1019, N'tech1@vier.com', 0),
    (101, -65, N'104', N'Appliance', N'Normal', N'Kettle switches off after a few seconds.', N'Replaced the kettle.', 582, 180, 0, 609, 739, N'tech2@vier.com', 0),
    (101, -37, N'603', N'Appliance', N'Normal', N'Hair dryer not working.', N'Replaced the hair dryer.', 1142, 180, 0, 1187, 1285, N'tech2@vier.com', 0),
    (101, -88, N'406', N'Other', N'Normal', N'In-room safe will not open.', N'Reset the safe code.', 546, 180, 0, 594, 617, N'tech2@vier.com', 0),
    (102, -31, N'501', N'Air-conditioning', N'High', N'Air-con remote not working.', N'Replaced the remote batteries.', 509, 60, 0, 530, 579, N'tech3@vier.com', 0),
    (102, -43, N'504', N'Plumbing', N'Normal', N'Leaking tap in the bathroom.', N'Replaced the tap washer.', 1260, 180, 0, 1299, 1448, N'tech2@vier.com', 0),
    (101, -46, N'603', N'Other', N'Normal', N'Door lock battery low.', N'Replaced the lock batteries.', 1097, 180, 0, 1129, 1251, N'tech2@vier.com', 0),
    (101, -66, N'510', N'Plumbing', N'Low', N'Bathroom sink drains slowly.', N'Cleared the drain trap.', 819, 1440, 0, 853, 955, N'tech3@vier.com', 1),
    (102, -73, N'505', N'Air-conditioning', N'Normal', N'Air-con very noisy at night.', N'Tightened the fan mount.', 727, 180, 0, 741, 788, N'tech2@vier.com', 1),
    (102, -65, N'105', N'Other', N'Normal', N'Window latch stuck.', N'Oiled and adjusted the latch.', 778, 180, 0, 795, 949, N'tech1@vier.com', 0),
    (101, -5, N'503', N'Electrical', N'Normal', N'Corridor light flickering outside the room.', N'Replaced the light tube.', 915, 180, 0, 931, 1091, N'tech2@vier.com', 0),
    (101, -32, N'407', N'Air-conditioning', N'Normal', N'Air-con blowing warm air.', N'Topped up gas and cleaned the coil.', 584, 180, 0, 602, 712, N'tech1@vier.com', 0),
    (103, -65, N'404', N'Furniture', N'Normal', N'Desk chair wheel broken.', N'Replaced the chair wheel.', 936, 180, 0, 980, 1023, N'tech1@vier.com', 0),
    (101, -61, N'401', N'Air-conditioning', N'Normal', N'Air-con remote not working.', N'Replaced the remote batteries.', 992, 180, 0, 1040, 1198, N'tech2@vier.com', 0),
    (101, -14, N'503', N'Appliance', N'Normal', N'Hair dryer not working.', N'Replaced the hair dryer.', 1101, 180, 0, 1131, 1202, N'tech2@vier.com', 0),
    (101, -71, N'105', N'Furniture', N'Normal', N'Wardrobe door came off its hinge.', N'Refitted the hinge.', 1042, 180, 0, 1091, 1152, N'tech2@vier.com', 0),
    (101, -19, N'104', N'Furniture', N'Low', N'Curtain rail loose.', N'Re-screwed the curtain rail.', 513, 1440, 0, 558, 612, N'tech3@vier.com', 0),
    (104, -65, N'406', N'Furniture', N'Normal', N'Wardrobe door came off its hinge.', N'Refitted the hinge.', 1002, 180, 0, 1045, 1111, N'tech1@vier.com', 0),
    (101, -26, N'102', N'Other', N'Normal', N'Window latch stuck.', N'Oiled and adjusted the latch.', 523, 180, 0, 539, 679, N'tech2@vier.com', 0),
    (101, -30, N'102', N'Plumbing', N'High', N'Leaking tap in the bathroom.', N'Replaced the tap washer.', 1210, 60, 0, 1245, 1288, N'tech2@vier.com', 0),
    (101, -4, N'103', N'Electrical', N'Low', N'Bedside lamp not working.', N'Replaced the bulb and switch.', 595, 1440, 0, 614, 719, N'tech3@vier.com', 1),
    (102, -88, N'603', N'Furniture', N'Normal', N'Desk chair wheel broken.', N'Replaced the chair wheel.', 832, 180, 0, 873, 1021, N'tech1@vier.com', 0),
    (101, -90, N'110', N'Electrical', N'Normal', N'Room key card slot not working.', N'Replaced the key card switch.', 842, 180, 0, 873, 1005, N'tech2@vier.com', 0),
    (101, -27, N'509', N'Other', N'Normal', N'Door lock battery low.', N'Replaced the lock batteries.', 872, 180, 0, 898, 1019, N'tech3@vier.com', 0),
    (102, -61, N'502', N'Furniture', N'High', N'Curtain rail loose.', N'Re-screwed the curtain rail.', 729, 60, 0, 739, 772, N'tech1@vier.com', 0),
    (101, -6, N'405', N'Appliance', N'Normal', N'Kettle switches off after a few seconds.', N'Replaced the kettle.', 1179, 180, 0, 1199, 1248, N'tech2@vier.com', 1),
    (101, -25, N'408', N'Appliance', N'High', N'Hair dryer not working.', N'Replaced the hair dryer.', 1241, 60, 0, 1263, 1317, N'tech2@vier.com', 0),
    (102, -81, N'206', N'Plumbing', N'High', N'Shower water is not hot.', N'Reset the water heater.', 527, 60, 0, 551, 596, N'tech2@vier.com', 0),
    (101, -75, N'601', N'Other', N'Normal', N'In-room safe will not open.', N'Reset the safe code.', 1042, 180, 0, 1057, 1173, N'tech2@vier.com', 0),
    (102, -75, N'506', N'Other', N'Low', N'Door lock battery low.', N'Replaced the lock batteries.', 580, 1440, 0, 613, 668, N'tech2@vier.com', 0),
    (102, -32, N'601', N'Plumbing', N'Normal', N'Shower water is not hot.', N'Reset the water heater.', 483, 180, 0, 493, 604, N'tech2@vier.com', 0),
    (101, -62, N'502', N'Furniture', N'Low', N'Desk chair wheel broken.', N'Replaced the chair wheel.', 857, 1440, 0, 890, 983, N'tech2@vier.com', 0),
    (101, -45, N'208', N'Plumbing', N'Normal', N'Leaking tap in the bathroom.', N'Replaced the tap washer.', 926, 180, 0, 940, 1019, N'tech2@vier.com', 0),
    (101, -89, N'202', N'Plumbing', N'Normal', N'Bathroom sink drains slowly.', N'Cleared the drain trap.', 1105, 180, 0, 1145, 1279, N'tech1@vier.com', 0),
    (101, -42, N'601', N'Furniture', N'Normal', N'Bed frame squeaks.', N'Tightened the bed frame bolts.', 919, 180, 0, 929, 1003, N'tech3@vier.com', 0),
    (101, -63, N'605', N'Furniture', N'Normal', N'Wardrobe door came off its hinge.', N'Refitted the hinge.', 1238, 180, 0, 1248, 1401, N'tech3@vier.com', 1),
    (102, -46, N'105', N'Appliance', N'Low', N'TV has no signal.', N'Re-tuned the TV channels.', 1167, 1440, 0, 1209, 1464, N'tech2@vier.com', 0),
    (101, -47, N'109', N'Air-conditioning', N'Normal', N'Air-con remote not working.', N'Replaced the remote batteries.', 556, 180, 0, 603, 699, N'tech2@vier.com', 0),
    (101, -41, N'403', N'Air-conditioning', N'High', N'Air-con dripping water.', N'Cleared the drain pipe.', 491, 60, 0, 524, 557, N'tech2@vier.com', 0),
    (103, -61, N'605', N'Other', N'Normal', N'In-room safe will not open.', N'Reset the safe code.', 1150, 180, 0, 1193, 1283, N'tech2@vier.com', 1),
    (101, -21, N'604', N'Appliance', N'High', N'Minibar fridge not cold.', N'Replaced the fridge thermostat.', 739, 60, 0, 782, 834, N'tech1@vier.com', 0),
    (101, -82, N'501', N'Furniture', N'Normal', N'Wardrobe door came off its hinge.', N'Refitted the hinge.', 601, 180, 0, 640, 730, N'tech2@vier.com', 0),
    (101, -23, N'303', N'Furniture', N'Normal', N'Curtain rail loose.', N'Re-screwed the curtain rail.', 708, 180, 0, 728, 867, N'tech1@vier.com', 0),
    (101, -64, N'404', N'Other', N'Normal', N'Door lock battery low.', N'Replaced the lock batteries.', 1182, 180, 0, 1231, 1322, N'tech2@vier.com', 0),
    (102, -53, N'510', N'Other', N'Normal', N'In-room safe will not open.', N'Reset the safe code.', 961, 180, 0, 990, 1028, N'tech2@vier.com', 0),
    (101, -44, N'505', N'Electrical', N'Normal', N'Corridor light flickering outside the room.', N'Replaced the light tube.', 1193, 180, 0, 1242, 1270, N'tech2@vier.com', 0),
    (103, -81, N'107', N'Other', N'Normal', N'Window latch stuck.', N'Oiled and adjusted the latch.', 957, 180, 0, 969, 1013, N'tech1@vier.com', 0),
    (101, -80, N'103', N'Air-conditioning', N'Normal', N'Air-con dripping water.', N'Cleared the drain pipe.', 1112, 180, 0, 1161, 1268, N'tech3@vier.com', 0),
    (101, -85, N'502', N'Air-conditioning', N'Low', N'Air-con blowing warm air.', N'Topped up gas and cleaned the coil.', 890, 1440, 0, 919, 1136, N'tech2@vier.com', 0),
    (101, -38, N'404', N'Air-conditioning', N'Normal', N'Air-con remote not working.', N'Replaced the remote batteries.', 614, 180, 0, 637, 751, N'tech3@vier.com', 0),
    (104, -81, N'309', N'Furniture', N'Normal', N'Curtain rail loose.', N'Re-screwed the curtain rail.', 1175, 180, 0, 1199, 1288, N'tech2@vier.com', 0),
    (101, -76, N'605', N'Plumbing', N'Low', N'Bathroom sink drains slowly.', N'Cleared the drain trap.', 537, 1440, 0, 555, 732, N'tech1@vier.com', 0),
    (101, -70, N'408', N'Electrical', N'Normal', N'Corridor light flickering outside the room.', N'Replaced the light tube.', 754, 180, 0, 779, 851, N'tech1@vier.com', 0),
    (102, -64, N'302', N'Furniture', N'Normal', N'Bed frame squeaks.', N'Tightened the bed frame bolts.', 848, 180, 0, 859, 905, N'tech3@vier.com', 0),
    (101, -13, N'103', N'Plumbing', N'High', N'Toilet keeps running.', N'Replaced the flush valve.', 1003, 60, 0, 1038, 1079, N'tech1@vier.com', 0),
    (102, -63, N'305', N'Electrical', N'Normal', N'Room key card slot not working.', N'Replaced the key card switch.', 786, 180, 1, 831, 925, N'tech3@vier.com', 0),
    (101, -10, N'602', N'Plumbing', N'High', N'Shower water is not hot.', N'Reset the water heater.', 880, 60, 0, 898, 941, N'tech1@vier.com', 0),
    (101, -58, N'308', N'Appliance', N'Normal', N'TV has no signal.', N'Re-tuned the TV channels.', 521, 180, 0, 568, 616, N'tech3@vier.com', 0),
    (102, -21, N'605', N'Other', N'Low', N'Window latch stuck.', N'Oiled and adjusted the latch.', 980, 1440, 0, 1021, 1278, N'tech3@vier.com', 0),
    (101, -39, N'406', N'Plumbing', N'Normal', N'Toilet keeps running.', N'Replaced the flush valve.', 1188, 180, 0, 1211, 1343, N'tech3@vier.com', 0),
    (101, -8, N'208', N'Plumbing', N'High', N'Toilet keeps running.', N'Replaced the flush valve.', 701, 60, 0, 742, 773, N'tech2@vier.com', 1),
    (103, -32, N'104', N'Plumbing', N'Normal', N'Leaking tap in the bathroom.', N'Replaced the tap washer.', 834, 180, 0, 852, 993, N'tech2@vier.com', 0),
    (102, -42, N'510', N'Electrical', N'High', N'Room key card slot not working.', N'Replaced the key card switch.', 795, 60, 0, 824, 857, N'tech2@vier.com', 0),
    (103, -53, N'108', N'Furniture', N'Normal', N'Bed frame squeaks.', N'Tightened the bed frame bolts.', 935, 180, 0, 982, 1109, N'tech3@vier.com', 0),
    (101, -16, N'109', N'Air-conditioning', N'High', N'Air-con dripping water.', N'Cleared the drain pipe.', 538, 60, 0, 575, 625, N'tech3@vier.com', 0),
    (101, -12, N'308', N'Appliance', N'Normal', N'Hair dryer not working.', N'Replaced the hair dryer.', 879, 180, 0, 917, 1040, N'tech3@vier.com', 0),
    (101, -7, N'510', N'Air-conditioning', N'High', N'Air-con very noisy at night.', N'Tightened the fan mount.', 1060, 60, 0, 1106, 1152, N'tech1@vier.com', 0),
    (103, -31, N'503', N'Electrical', N'Normal', N'Power socket near the desk has no power.', N'Reset the breaker and fixed loose wiring.', 974, 180, 1, 1001, 1033, N'tech2@vier.com', 0),
    (102, -66, N'106', N'Furniture', N'Low', N'Wardrobe door came off its hinge.', N'Refitted the hinge.', 1235, 1440, 0, 1268, 1421, N'tech2@vier.com', 0),
    (102, -19, N'303', N'Other', N'Normal', N'In-room safe will not open.', N'Reset the safe code.', 678, 180, 0, 713, 862, N'tech2@vier.com', 0),
    (102, -50, N'409', N'Electrical', N'Normal', N'Bedside lamp not working.', N'Replaced the bulb and switch.', 519, 180, 0, 550, 679, N'tech2@vier.com', 0),
    (101, -29, N'401', N'Furniture', N'Normal', N'Desk chair wheel broken.', N'Replaced the chair wheel.', 979, 180, 0, 1017, 1046, N'tech2@vier.com', 0),
    (101, -33, N'103', N'Other', N'Low', N'Door lock battery low.', N'Replaced the lock batteries.', 981, 1440, 0, 1010, 1150, N'tech1@vier.com', 0),
    (101, -67, N'605', N'Furniture', N'Normal', N'Bed frame squeaks.', N'Tightened the bed frame bolts.', 491, 180, 0, 524, 679, N'tech3@vier.com', 0),
    (102, -13, N'309', N'Furniture', N'Normal', N'Curtain rail loose.', N'Re-screwed the curtain rail.', 626, 180, 0, 658, 782, N'tech2@vier.com', 0),
    (103, -64, N'301', N'Electrical', N'Normal', N'Power socket near the desk has no power.', N'Reset the breaker and fixed loose wiring.', 607, 180, 0, 635, 667, N'tech3@vier.com', 0),
    (102, -58, N'606', N'Furniture', N'High', N'Wardrobe door came off its hinge.', N'Refitted the hinge.', 1260, 60, 0, 1308, 1361, N'tech1@vier.com', 0),
    (101, -1, N'406', N'Plumbing', N'High', N'Toilet keeps running.', N'Replaced the flush valve.', 1106, 60, 0, 1127, 1175, N'tech2@vier.com', 0),
    (103, -43, N'503', N'Furniture', N'Normal', N'Desk chair wheel broken.', N'Replaced the chair wheel.', 682, 180, 0, 707, 759, N'tech1@vier.com', 0),
    (101, -72, N'201', N'Air-conditioning', N'Normal', N'Air-con blowing warm air.', N'Topped up gas and cleaned the coil.', 532, 180, 0, 555, 715, N'tech3@vier.com', 0),
    (101, -57, N'309', N'Air-conditioning', N'High', N'Air-con very noisy at night.', N'Tightened the fan mount.', 804, 60, 1, 833, 877, N'tech1@vier.com', 0),
    (101, -59, N'609', N'Plumbing', N'Normal', N'Toilet keeps running.', N'Replaced the flush valve.', 686, 180, 0, 710, 759, N'tech3@vier.com', 0),
    (101, -9, N'307', N'Other', N'Normal', N'Door lock battery low.', N'Replaced the lock batteries.', 1135, 180, 0, 1183, 1329, N'tech1@vier.com', 0),
    (101, -35, N'303', N'Appliance', N'Normal', N'Minibar fridge not cold.', N'Replaced the fridge thermostat.', 1019, 180, 0, 1063, 1136, N'tech1@vier.com', 0),
    (102, -10, N'401', N'Other', N'Normal', N'In-room safe will not open.', N'Reset the safe code.', 539, 180, 0, 555, 580, N'tech1@vier.com', 0),
    (102, -26, N'205', N'Air-conditioning', N'Normal', N'Air-con dripping water.', N'Cleared the drain pipe.', 1123, 180, 0, 1148, 1218, N'tech2@vier.com', 0),
    (103, -10, N'108', N'Plumbing', N'Normal', N'Leaking tap in the bathroom.', N'Replaced the tap washer.', 804, 180, 0, 840, 909, N'tech3@vier.com', 0),
    (102, -38, N'607', N'Electrical', N'Normal', N'Corridor light flickering outside the room.', N'Replaced the light tube.', 891, 180, 0, 926, 1008, N'tech2@vier.com', 0),
    (101, -60, N'410', N'Other', N'Normal', N'In-room safe will not open.', N'Reset the safe code.', 588, 180, 0, 615, 665, N'tech1@vier.com', 0),
    (104, -43, N'604', N'Other', N'High', N'Door lock battery low.', N'Replaced the lock batteries.', 889, 60, 0, 934, 956, N'tech1@vier.com', 0),
    (102, -62, N'106', N'Appliance', N'Normal', N'Minibar fridge not cold.', N'Replaced the fridge thermostat.', 743, 180, 0, 790, 923, N'tech2@vier.com', 0),
    (103, -50, N'103', N'Air-conditioning', N'Low', N'Air-con remote not working.', N'Replaced the remote batteries.', 698, 1440, 1, 720, 977, N'tech2@vier.com', 0),
    (102, -23, N'509', N'Furniture', N'Normal', N'Bed frame squeaks.', N'Tightened the bed frame bolts.', 528, 180, 0, 553, 714, N'tech2@vier.com', 0),
    (104, -31, N'608', N'Electrical', N'Normal', N'Corridor light flickering outside the room.', N'Replaced the light tube.', 1159, 180, 0, 1189, 1335, N'tech1@vier.com', 0),
    (101, -56, N'504', N'Plumbing', N'Normal', N'Shower water is not hot.', N'Reset the water heater.', 829, 180, 0, 855, 1002, N'tech2@vier.com', 0),
    (101, -3, N'110', N'Furniture', N'Normal', N'Desk chair wheel broken.', N'Replaced the chair wheel.', 605, 180, 0, 641, 681, N'tech3@vier.com', 0),
    (101, -28, N'502', N'Other', N'Low', N'Window latch stuck.', N'Oiled and adjusted the latch.', 714, 1440, 0, 744, 1032, N'tech2@vier.com', 0),
    (102, -76, N'309', N'Appliance', N'Normal', N'Kettle switches off after a few seconds.', N'Replaced the kettle.', 967, 180, 0, 990, 1080, N'tech2@vier.com', 0),
    (101, -79, N'109', N'Other', N'Normal', N'Window latch stuck.', N'Oiled and adjusted the latch.', 828, 180, 0, 839, 892, N'tech2@vier.com', 1),
    (102, -16, N'602', N'Air-conditioning', N'Normal', N'Air-con blowing warm air.', N'Topped up gas and cleaned the coil.', 1119, 180, 0, 1149, 1176, N'tech1@vier.com', 0),
    (101, -68, N'206', N'Furniture', N'High', N'Wardrobe door came off its hinge.', N'Refitted the hinge.', 1246, 60, 0, 1264, 1306, N'tech3@vier.com', 0),
    (102, -60, N'210', N'Other', N'Normal', N'Window latch stuck.', N'Oiled and adjusted the latch.', 530, 180, 0, 573, 704, N'tech3@vier.com', 0),
    (102, -34, N'304', N'Air-conditioning', N'Low', N'Air-con remote not working.', N'Replaced the remote batteries.', 770, 1440, 0, 813, 1068, N'tech3@vier.com', 0),
    (104, -10, N'609', N'Furniture', N'Normal', N'Wardrobe door came off its hinge.', N'Refitted the hinge.', 870, 180, 1, 914, 973, N'tech2@vier.com', 0),
    (102, -35, N'607', N'Other', N'Low', N'In-room safe will not open.', N'Reset the safe code.', 546, 1440, 1, 584, 866, N'tech1@vier.com', 0);

INSERT INTO MaintenanceRequest (TicketNo, RoomNumber, Category, Priority, Description, Status, ReadyBy, CreatedAt, AssignedAt, StartedAt, CompletedAt,
                                RaisedAt, FixNote, CancelledAt, CancelReason, CancelSeen, AssignedToEmail, ReportedByEmail, BookingRef)
SELECT 'MR-' + FORMAT(DATEADD(DAY, m.DayOff, @today), 'yyMMdd') + '-' + CAST(m.Seq AS NVARCHAR(3)),
       m.Room, m.Category, m.Priority, m.Descr,
       CASE WHEN m.Cancelled = 1 THEN 'Cancelled' ELSE 'Completed' END,
       DATEADD(MINUTE, m.CMin + m.Win, CAST(DATEADD(DAY, m.DayOff, @today) AS DATETIME2)),
       DATEADD(MINUTE, m.CMin, CAST(DATEADD(DAY, m.DayOff, @today) AS DATETIME2)),
       CASE WHEN m.Cancelled = 1 THEN NULL ELSE DATEADD(MINUTE, m.CMin + 5, CAST(DATEADD(DAY, m.DayOff, @today) AS DATETIME2)) END,
       CASE WHEN m.Cancelled = 1 THEN NULL ELSE DATEADD(MINUTE, m.StartMin, CAST(DATEADD(DAY, m.DayOff, @today) AS DATETIME2)) END,
       CASE WHEN m.Cancelled = 1 THEN NULL ELSE DATEADD(MINUTE, m.DoneMin + CASE WHEN m.Late = 1 THEN m.Win ELSE 0 END, CAST(DATEADD(DAY, m.DayOff, @today) AS DATETIME2)) END,
       CASE WHEN m.Late = 1 THEN DATEADD(MINUTE, m.CMin + m.Win, CAST(DATEADD(DAY, m.DayOff, @today) AS DATETIME2)) END,
       CASE WHEN m.Cancelled = 1 THEN NULL ELSE m.FixNote END,
       CASE WHEN m.Cancelled = 1 THEN DATEADD(MINUTE, m.CMin + 30, CAST(DATEADD(DAY, m.DayOff, @today) AS DATETIME2)) END,
       CASE WHEN m.Cancelled = 1 THEN N'Fixed by the guest / no longer needed.' END,
       1,
       CASE WHEN m.Cancelled = 1 THEN NULL ELSE m.Email END,
       'supervisor@vier.com', NULL
FROM @mr m;

-- ---------------------------------------------------------------
-- 11) PRESENTATION TIDY-UP (calm boards, nothing left over from rehearsing)
-- ---------------------------------------------------------------

-- rehearsal leftovers: everything from the test data is switched on again
UPDATE Service SET IsActive = 1
WHERE Name IN ('Breakfast buffet', 'Room-service meal', 'Laundry', 'Extra bed', 'Baby cot', 'Room decoration', 'Airport transfer', 'Island tour');
UPDATE RoomTypes SET IsActive = 1, Version = NEWID()
WHERE Name IN ('Standard Room', 'Deluxe Sea View', 'Premier Seaside', 'Family Suite', 'Presidential Suite');
UPDATE Rooms SET IsActive = 1, Version = NEWID() WHERE IsActive = 0;
DELETE FROM Service WHERE Name = 'Sunset spa massage' AND NOT EXISTS (SELECT 1 FROM ServiceOrder o WHERE o.ServiceId = Service.Id);

-- guests leaving today: after 11 am they have already checked out and their room is cleaned
-- (before 11 am they stay, and the system checks them out at 11 am by itself)
IF CAST(@now AS TIME) >= '11:00'
BEGIN
    DECLARE @gone TABLE (ResId INT, Room NVARCHAR(12), Rn INT);
    INSERT INTO @gone
    SELECT v.Id, r.Number, ROW_NUMBER() OVER (ORDER BY r.Number)
    FROM Reservations v JOIN Rooms r ON r.Id = v.RoomId
    WHERE v.Status = 1 AND v.CheckOut = @today;

    UPDATE v SET v.Status = 2, v.ActualCheckOut = @today, v.Version = NEWID()
    FROM Reservations v JOIN @gone g ON g.ResId = v.Id;

    INSERT INTO InvoiceEvents (InvoiceId, RecordedOn, Description)
    SELECT i.Id, @today, N'Checked out, room ' + g.Room + N'.'
    FROM @gone g JOIN Invoices i ON i.ReservationId = g.ResId;

    -- the checkout cleans were done between 11:00 and now
    DECLARE @outDone DATETIME2 = CASE WHEN @now > DATEADD(MINUTE, 720, @todayDt) THEN DATEADD(MINUTE, 700, @todayDt) ELSE DATEADD(MINUTE, -5, @now) END;
    INSERT INTO HousekeepingTask (RoomNumber, TaskType, Priority, Status, Notes, ReadyBy, CreatedAt, AssignedAt, StartedAt, CompletedAt, AssignedToEmail)
    SELECT g.Room, 'Checkout Clean', 'High', 'Completed', 'Guest checked out',
           DATEADD(MINUTE, 720, @todayDt), DATEADD(MINUTE, 660, @todayDt), DATEADD(MINUTE, 661, @todayDt),
           DATEADD(MINUTE, -35 + g.Rn, @outDone), DATEADD(MINUTE, g.Rn, @outDone),
           'hk' + CAST(1 + g.Rn % 10 AS NVARCHAR(2)) + '@vier.com'
    FROM @gone g;

    INSERT INTO Activity (RecordedAtUtc, Title, Detail, Actor)
    SELECT DATEADD(HOUR, -@tz, DATEADD(MINUTE, 660, @todayDt)), N'Automatic check-out', N'Room ' + g.Room + N' checked out at 11:00 am.', N'System'
    FROM @gone g;
END

-- today's daily cleans are already done (after 8 am), so the system doesn't add ~25 new ones at once
DECLARE @sinceSeven INT = DATEDIFF(MINUTE, DATEADD(HOUR, 7, @todayDt), @now);
IF @sinceSeven > 60 AND CAST(@now AS TIME) < '15:00'
BEGIN
    ;WITH stays AS (
        SELECT r.Number AS Room, ROW_NUMBER() OVER (ORDER BY r.Number) AS Rn
        FROM Reservations v JOIN Rooms r ON r.Id = v.RoomId
        WHERE v.Status = 1 AND v.CheckIn < @today AND v.CheckOut > @today
          AND NOT EXISTS (SELECT 1 FROM HousekeepingTask t
                          WHERE t.RoomNumber = r.Number AND t.TaskType = 'Daily Service' AND t.CreatedAt >= @todayDt)
          AND NOT EXISTS (SELECT 1 FROM HousekeepingTask t
                          WHERE t.RoomNumber = r.Number AND t.TaskType <> 'Service Delivery'
                            AND t.Status IN ('Queued', 'Assigned', 'In Progress'))
    )
    INSERT INTO HousekeepingTask (RoomNumber, TaskType, Priority, Status, Notes, ReadyBy, CreatedAt, AssignedAt, StartedAt, CompletedAt, AssignedToEmail)
    SELECT s.Room, 'Daily Service', 'Normal', 'Completed', 'Daily clean',
           DATEADD(HOUR, 15, @todayDt), DATEADD(HOUR, 7, @todayDt), DATEADD(MINUTE, 421, @todayDt),
           DATEADD(MINUTE, 395 + 30 + (s.Rn * 37) % (@sinceSeven - 45), @todayDt),
           DATEADD(MINUTE, 420 + 30 + (s.Rn * 37) % (@sinceSeven - 45), @todayDt),
           'hk' + CAST(1 + s.Rn % 10 AS NVARCHAR(2)) + '@vier.com'
    FROM stays s;
END

COMMIT;

-- check
SELECT (SELECT COUNT(*) FROM RoomTypes) AS RoomTypes, (SELECT COUNT(*) FROM Rooms) AS Rooms,
       (SELECT COUNT(*) FROM Reservations) AS Reservations, (SELECT COUNT(*) FROM Reservations WHERE Status = 1) AS StayingNow,
       (SELECT COUNT(*) FROM ServiceOrder) AS Orders, (SELECT COUNT(*) FROM HousekeepingTask) AS CleaningTasks,
       (SELECT COUNT(*) FROM MaintenanceRequest) AS Maintenance, (SELECT COUNT(*) FROM [User]) AS Users,
       (SELECT COUNT(*) FROM Invoices) AS Invoices, (SELECT COUNT(*) FROM Transactions) AS Payments,
       (SELECT COUNT(*) FROM Adjustments) AS Adjustments, (SELECT COUNT(*) FROM InvoiceEvents) AS InvoiceEvents,
       (SELECT COUNT(*) FROM Activity) AS Activity;
GO

-- ---------------------------------------------------------------
-- PHOTOS: which photo in wwwroot/uploads belongs to which room type, feature block, service and banner
-- ---------------------------------------------------------------
SET NOCOUNT ON;
UPDATE RoomTypes SET ImagePath = N'/uploads/rooms/85a4f7f651914093bfa9912df7ff6567.jpg', Version = NEWID() WHERE Name = N'Standard Room';
UPDATE f SET ImagePath = N'/uploads/rooms/57e873059aba405cb8506bb3fbb3a82c.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Standard Room' AND f.SortOrder = 1;
UPDATE f SET ImagePath = N'/uploads/rooms/955254e7dec64a31abae176fa59783ce.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Standard Room' AND f.SortOrder = 2;
UPDATE f SET ImagePath = N'/uploads/rooms/56fad14445ee491ba8e51f4ceba8cff7.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Standard Room' AND f.SortOrder = 3;
UPDATE RoomTypes SET ImagePath = N'/uploads/rooms/a522a1c54a33426bafadeeececf8fb6b.jpg', Version = NEWID() WHERE Name = N'Deluxe Sea View';
UPDATE f SET ImagePath = N'/uploads/rooms/c79bc12281444fc58ffdd3100d148a6d.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Deluxe Sea View' AND f.SortOrder = 1;
UPDATE f SET ImagePath = N'/uploads/rooms/1116c715055d432c9f50641b011ed59c.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Deluxe Sea View' AND f.SortOrder = 2;
UPDATE f SET ImagePath = N'/uploads/rooms/d24c1c76b5d249ec94cc6a39b02f3e29.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Deluxe Sea View' AND f.SortOrder = 3;
UPDATE RoomTypes SET ImagePath = N'/uploads/rooms/416942a7e74946a9920935df660ba8a4.jpg', Version = NEWID() WHERE Name = N'Premier Seaside';
UPDATE f SET ImagePath = N'/uploads/rooms/2e55db2dd586408c9e11b0a30a9fada7.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Premier Seaside' AND f.SortOrder = 1;
UPDATE f SET ImagePath = N'/uploads/rooms/c7636ba4213946ea8e8c5b2bce2a6591.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Premier Seaside' AND f.SortOrder = 2;
UPDATE f SET ImagePath = N'/uploads/rooms/9a74e0fc67204041aa7d79a0af496fa1.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Premier Seaside' AND f.SortOrder = 3;
UPDATE RoomTypes SET ImagePath = N'/uploads/rooms/43202091095c447a9aec6a513b499509.jpg', Version = NEWID() WHERE Name = N'Family Suite';
UPDATE f SET ImagePath = N'/uploads/rooms/c18bffdf8cac41d2b7ceeb3657294584.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Family Suite' AND f.SortOrder = 1;
UPDATE f SET ImagePath = N'/uploads/rooms/62ab31f76e0c4d41a1a6a3f229a1c58e.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Family Suite' AND f.SortOrder = 2;
UPDATE f SET ImagePath = N'/uploads/rooms/251add8dadaf4affb2a09db9937344f7.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Family Suite' AND f.SortOrder = 3;
UPDATE RoomTypes SET ImagePath = N'/uploads/rooms/a165be3badf548119e4bb0d83b85fa50.jpg', Version = NEWID() WHERE Name = N'Presidential Suite';
UPDATE f SET ImagePath = N'/uploads/rooms/6f16ffd220b54ea4837ded67b79c5cc3.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Presidential Suite' AND f.SortOrder = 1;
UPDATE f SET ImagePath = N'/uploads/rooms/84908dc88a7b46518ec24bb94118c799.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Presidential Suite' AND f.SortOrder = 2;
UPDATE f SET ImagePath = N'/uploads/rooms/a165be3badf548119e4bb0d83b85fa50.jpg' FROM RoomTypeFeatures f JOIN RoomTypes t ON t.Id = f.RoomTypeId WHERE t.Name = N'Presidential Suite' AND f.SortOrder = 3;
UPDATE Service SET ImagePath = N'/uploads/services/87b051b2409e4e59bb794fb4b715b05e.jpg' WHERE Name = N'Breakfast buffet';
UPDATE Service SET ImagePath = N'/uploads/services/32867f9540c6405b9186ce27aef589b7.jpg' WHERE Name = N'Room-service meal';
UPDATE Service SET ImagePath = N'/uploads/services/c1cbd4eaa740482988f1915f4fec5e10.jpg' WHERE Name = N'Laundry';
UPDATE Service SET ImagePath = N'/uploads/services/df61b9824d0e4e50a7ba7e5af1e15e29.jpg' WHERE Name = N'Extra bed';
UPDATE Service SET ImagePath = N'/uploads/services/26784681a93e41b4b91296e904d2d66d.jpg' WHERE Name = N'Baby cot';
UPDATE Service SET ImagePath = N'/uploads/services/f7c7f385c3224c1992e2f51e62c64c02.jpg' WHERE Name = N'Room decoration';
UPDATE Service SET ImagePath = N'/uploads/services/15f7b2027e4c4db38c41ee1a0d9ca3aa.jpg' WHERE Name = N'Airport transfer';
UPDATE Service SET ImagePath = N'/uploads/services/782c2d3cabad473cb7f60a97bbdf8512.jpg' WHERE Name = N'Island tour';
DELETE FROM Banner;
INSERT INTO Banner (ImageFile, Title, Subtitle, IsShown, SortOrder, UploadedAt) VALUES (N'36348e9350cf4d41b1cd81e3fee76cde.jpg', N'Arrive in style', N'Private airport transfers straight to our door', 1, 1, SYSUTCDATETIME());
GO

PRINT 'VIER_DB is ready. Press F5 in Visual Studio.';
