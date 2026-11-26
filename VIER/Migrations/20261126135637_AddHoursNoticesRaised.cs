using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VIER.Migrations
{
    /// <inheritdoc />
    public partial class AddHoursNoticesRaised : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CancelSeen",
                table: "ServiceOrder",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "OnTheWayAt",
                table: "ServiceOrder",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "ClosesAt",
                table: "Service",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "OpensAt",
                table: "Service",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CancelSeen",
                table: "MaintenanceRequest",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "RaisedAt",
                table: "MaintenanceRequest",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RaisedAt",
                table: "HousekeepingTask",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CancelSeen",
                table: "ServiceOrder");

            migrationBuilder.DropColumn(
                name: "OnTheWayAt",
                table: "ServiceOrder");

            migrationBuilder.DropColumn(
                name: "ClosesAt",
                table: "Service");

            migrationBuilder.DropColumn(
                name: "OpensAt",
                table: "Service");

            migrationBuilder.DropColumn(
                name: "CancelSeen",
                table: "MaintenanceRequest");

            migrationBuilder.DropColumn(
                name: "RaisedAt",
                table: "MaintenanceRequest");

            migrationBuilder.DropColumn(
                name: "RaisedAt",
                table: "HousekeepingTask");
        }
    }
}
