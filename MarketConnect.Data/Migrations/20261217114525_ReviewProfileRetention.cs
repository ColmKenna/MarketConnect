using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261217114525_ReviewProfileRetention : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_SharingReviews_Profiles_AuthorId",
            table: "SharingReviews");

        migrationBuilder.DropForeignKey(
            name: "FK_SharingReviews_Profiles_RecipientId",
            table: "SharingReviews");

        migrationBuilder.DropIndex(
            name: "IX_SharingReviews_AuthorId",
            table: "SharingReviews");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_SharingReviews_AuthorId",
            table: "SharingReviews",
            column: "AuthorId");

        migrationBuilder.AddForeignKey(
            name: "FK_SharingReviews_Profiles_AuthorId",
            table: "SharingReviews",
            column: "AuthorId",
            principalTable: "Profiles",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_SharingReviews_Profiles_RecipientId",
            table: "SharingReviews",
            column: "RecipientId",
            principalTable: "Profiles",
            principalColumn: "Id");
    }
}
