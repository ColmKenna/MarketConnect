using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261217110613_PrivateReviews : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SharingReviews",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExchangeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AuthorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AuthorRole = table.Column<int>(type: "int", nullable: false),
                Overall = table.Column<int>(type: "int", nullable: false),
                Communication = table.Column<int>(type: "int", nullable: true),
                Punctuality = table.Column<int>(type: "int", nullable: true),
                Respect = table.Column<int>(type: "int", nullable: true),
                Accuracy = table.Column<int>(type: "int", nullable: true),
                Quality = table.Column<int>(type: "int", nullable: true),
                Feedback = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SharingReviews", x => x.Id);
                table.ForeignKey(
                    name: "FK_SharingReviews_Exchanges_ExchangeId",
                    column: x => x.ExchangeId,
                    principalTable: "Exchanges",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_SharingReviews_Profiles_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_SharingReviews_Profiles_RecipientId",
                    column: x => x.RecipientId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_SharingReviews_AuthorId",
            table: "SharingReviews",
            column: "AuthorId");

        migrationBuilder.CreateIndex(
            name: "IX_SharingReviews_ExchangeId_AuthorId",
            table: "SharingReviews",
            columns: new[] { "ExchangeId", "AuthorId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SharingReviews_RecipientId_SubmittedAt",
            table: "SharingReviews",
            columns: new[] { "RecipientId", "SubmittedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SharingReviews");
    }
}
