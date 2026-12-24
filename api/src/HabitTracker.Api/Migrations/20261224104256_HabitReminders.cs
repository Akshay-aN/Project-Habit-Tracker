using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HabitTracker.Api.Migrations;

/// <inheritdoc />
public partial class HabitReminders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "LastReminderDate",
            table: "Habits",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<TimeOnly>(
            name: "ReminderTime",
            table: "Habits",
            type: "time",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LastReminderDate",
            table: "Habits");

        migrationBuilder.DropColumn(
            name: "ReminderTime",
            table: "Habits");
    }
}
