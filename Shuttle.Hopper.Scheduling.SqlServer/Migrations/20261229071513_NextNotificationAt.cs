using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shuttle.Hopper.Scheduling.Data.Migrations
{
    /// <inheritdoc />
    public partial class NextNotificationAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The existing values are UTC, and are converted to an offset of `+00:00`.
            migrationBuilder.RenameColumn(
                name: "NextNotification",
                schema: "scheduling",
                table: "Schedule",
                newName: "NextNotificationAt");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "NextNotificationAt",
                schema: "scheduling",
                table: "Schedule",
                type: "datetimeoffset",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<DateTime>(
                name: "NextNotificationAt",
                schema: "scheduling",
                table: "Schedule",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTimeOffset),
                oldType: "datetimeoffset");

            migrationBuilder.RenameColumn(
                name: "NextNotificationAt",
                schema: "scheduling",
                table: "Schedule",
                newName: "NextNotification");
        }
    }
}
