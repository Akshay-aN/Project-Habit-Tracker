using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HabitTracker.Api.Migrations;

/// <inheritdoc />
public partial class PushReminders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "LastReminderDate",
            table: "Settings",
            type: "date",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PushDevices",
            columns: table => new
            {
                Id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                UserId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Endpoint = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                P256dh = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                Auth = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PushDevices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "VapidKeys",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                PublicKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                PrivateKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VapidKeys", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PushDevices_UserId",
            table: "PushDevices",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PushDevices");

        migrationBuilder.DropTable(
            name: "VapidKeys");

        migrationBuilder.DropColumn(
            name: "LastReminderDate",
            table: "Settings");
    }
}
