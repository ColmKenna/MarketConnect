using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261217144215_ItemLoans : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Exchanges_ListingId",
            table: "Exchanges");

        migrationBuilder.AddColumn<int>(
            name: "ItemCondition",
            table: "SharingReviews",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "DueOn",
            table: "Exchanges",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DueReminderAt",
            table: "Exchanges",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LoanStartedAt",
            table: "Exchanges",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "OverdueAt",
            table: "Exchanges",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ReturnReportedAt",
            table: "Exchanges",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Exchanges_ListingId",
            table: "Exchanges",
            column: "ListingId",
            unique: true,
            filter: "[State] IN (0, 1, 6)");

        migrationBuilder.CreateIndex(
            name: "IX_Exchanges_State_DueOn",
            table: "Exchanges",
            columns: new[] { "State", "DueOn" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Exchanges_ListingId",
            table: "Exchanges");

        migrationBuilder.DropIndex(
            name: "IX_Exchanges_State_DueOn",
            table: "Exchanges");

        migrationBuilder.DropColumn(
            name: "ItemCondition",
            table: "SharingReviews");

        migrationBuilder.DropColumn(
            name: "DueOn",
            table: "Exchanges");

        migrationBuilder.DropColumn(
            name: "DueReminderAt",
            table: "Exchanges");

        migrationBuilder.DropColumn(
            name: "LoanStartedAt",
            table: "Exchanges");

        migrationBuilder.DropColumn(
            name: "OverdueAt",
            table: "Exchanges");

        migrationBuilder.DropColumn(
            name: "ReturnReportedAt",
            table: "Exchanges");

        migrationBuilder.CreateIndex(
            name: "IX_Exchanges_ListingId",
            table: "Exchanges",
            column: "ListingId",
            unique: true,
            filter: "[State] IN (0, 1)");
    }
}
