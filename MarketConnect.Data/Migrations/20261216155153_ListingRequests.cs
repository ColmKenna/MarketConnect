using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261216155153_ListingRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ListingRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SeekerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SharerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Purpose = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                Until = table.Column<DateOnly>(type: "date", nullable: true),
                WindowDays = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                NudgedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Extensions = table.Column<int>(type: "int", nullable: false),
                State = table.Column<int>(type: "int", nullable: false),
                CloseCause = table.Column<int>(type: "int", nullable: true),
                ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ListingVersion = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ListingRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_ListingRequests_Listings_ListingId",
                    column: x => x.ListingId,
                    principalTable: "Listings",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ListingRequests_Profiles_SeekerId",
                    column: x => x.SeekerId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ListingRequests_Profiles_SharerId",
                    column: x => x.SharerId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_ListingRequests_ListingId_SeekerId",
            table: "ListingRequests",
            columns: new[] { "ListingId", "SeekerId" },
            unique: true,
            filter: "[State] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_ListingRequests_SeekerId_State",
            table: "ListingRequests",
            columns: new[] { "SeekerId", "State" });

        migrationBuilder.CreateIndex(
            name: "IX_ListingRequests_SharerId_State",
            table: "ListingRequests",
            columns: new[] { "SharerId", "State" });

        migrationBuilder.CreateIndex(
            name: "IX_ListingRequests_State_ExpiresAt",
            table: "ListingRequests",
            columns: new[] { "State", "ExpiresAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ListingRequests");
    }
}
