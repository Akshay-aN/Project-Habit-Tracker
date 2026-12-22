using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HabitTracker.Api.Migrations;

/// <inheritdoc />
public partial class WeekdaySchedulesArchiveTimeZone : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Goal",
            table: "Habits");

        migrationBuilder.AddColumn<string>(
            name: "TimeZone",
            table: "Settings",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ArchivedAt",
            table: "Habits",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CreatedAt",
            table: "Habits",
            type: "datetimeoffset",
            nullable: false,
            // Existing habits get the migration time.
            defaultValueSql: "SYSDATETIMEOFFSET()");

        migrationBuilder.AddColumn<byte>(
            name: "Days",
            table: "Habits",
            type: "tinyint",
            nullable: false,
            // Existing habits had a monthly goal instead of weekdays: make them every-day habits.
            defaultValue: (byte)127);

        migrationBuilder.CreateIndex(
            name: "IX_Habits_UserId_ArchivedAt",
            table: "Habits",
            columns: new[] { "UserId", "ArchivedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Habits_UserId_ArchivedAt",
            table: "Habits");

        migrationBuilder.DropColumn(
            name: "TimeZone",
            table: "Settings");

        migrationBuilder.DropColumn(
            name: "ArchivedAt",
            table: "Habits");

        migrationBuilder.DropColumn(
            name: "CreatedAt",
            table: "Habits");

        migrationBuilder.DropColumn(
            name: "Days",
            table: "Habits");

        migrationBuilder.AddColumn<int>(
            name: "Goal",
            table: "Habits",
            type: "int",
            nullable: false,
            defaultValue: 31);
    }
}
