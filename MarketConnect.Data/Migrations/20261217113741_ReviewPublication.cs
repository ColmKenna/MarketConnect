using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261217113741_ReviewPublication : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_SharingReviews_RecipientId_SubmittedAt",
            table: "SharingReviews");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "EditedAt",
            table: "SharingReviews",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "PublishedAt",
            table: "SharingReviews",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ReviewReminderAt",
            table: "Exchanges",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ReviewsReleasedAt",
            table: "Exchanges",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_SharingReviews_RecipientId_PublishedAt_Id",
            table: "SharingReviews",
            columns: new[] { "RecipientId", "PublishedAt", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_Exchanges_State_ReviewsReleasedAt_EndedAt",
            table: "Exchanges",
            columns: new[] { "State", "ReviewsReleasedAt", "EndedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_SharingReviews_RecipientId_PublishedAt_Id",
            table: "SharingReviews");

        migrationBuilder.DropIndex(
            name: "IX_Exchanges_State_ReviewsReleasedAt_EndedAt",
            table: "Exchanges");

        migrationBuilder.DropColumn(
            name: "EditedAt",
            table: "SharingReviews");

        migrationBuilder.DropColumn(
            name: "PublishedAt",
            table: "SharingReviews");

        migrationBuilder.DropColumn(
            name: "ReviewReminderAt",
            table: "Exchanges");

        migrationBuilder.DropColumn(
            name: "ReviewsReleasedAt",
            table: "Exchanges");

        migrationBuilder.CreateIndex(
            name: "IX_SharingReviews_RecipientId_SubmittedAt",
            table: "SharingReviews",
            columns: new[] { "RecipientId", "SubmittedAt" });
    }
}
