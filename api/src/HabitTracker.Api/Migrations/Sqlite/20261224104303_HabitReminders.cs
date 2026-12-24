using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HabitTracker.Api.Migrations.Sqlite;

/// <inheritdoc />
public partial class HabitReminders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "LastReminderDate",
            table: "Habits",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<TimeOnly>(
            name: "ReminderTime",
            table: "Habits",
            type: "TEXT",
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
