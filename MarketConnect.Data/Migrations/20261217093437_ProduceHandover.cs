using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261217093437_ProduceHandover : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "FirstConfirmedAt",
            table: "Exchanges",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "FirstConfirmedById",
            table: "Exchanges",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "HandoverReminderAt",
            table: "Exchanges",
            type: "datetimeoffset",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "FirstConfirmedAt",
            table: "Exchanges");

        migrationBuilder.DropColumn(
            name: "FirstConfirmedById",
            table: "Exchanges");

        migrationBuilder.DropColumn(
            name: "HandoverReminderAt",
            table: "Exchanges");
    }
}
