using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261215161232_DiscoverListings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "LocalityId",
            table: "Profiles",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "LocationPromptDismissed",
            table: "Profiles",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "Listings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
                Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                PickupId = table.Column<int>(type: "int", nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: true),
                Unit = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                SpoilBy = table.Column<DateOnly>(type: "date", nullable: true),
                Paused = table.Column<bool>(type: "bit", nullable: false),
                Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Listings", x => x.Id);
                table.ForeignKey(
                    name: "FK_Listings_Profiles_OwnerId",
                    column: x => x.OwnerId,
                    principalTable: "Profiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ListingPhotos",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Expires = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Position = table.Column<int>(type: "int", nullable: false),
                Jpeg = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ListingPhotos", x => x.Id);
                table.ForeignKey(
                    name: "FK_ListingPhotos_Listings_ListingId",
                    column: x => x.ListingId,
                    principalTable: "Listings",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ListingPhotos_Profiles_OwnerId",
                    column: x => x.OwnerId,
                    principalTable: "Profiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ListingPhotos_Expires",
            table: "ListingPhotos",
            column: "Expires");

        migrationBuilder.CreateIndex(
            name: "IX_ListingPhotos_ListingId",
            table: "ListingPhotos",
            column: "ListingId");

        migrationBuilder.CreateIndex(
            name: "IX_ListingPhotos_OwnerId",
            table: "ListingPhotos",
            column: "OwnerId");

        migrationBuilder.CreateIndex(
            name: "IX_Listings_OwnerId",
            table: "Listings",
            column: "OwnerId");

        migrationBuilder.CreateIndex(
            name: "IX_Listings_PickupId_Paused_SpoilBy",
            table: "Listings",
            columns: new[] { "PickupId", "Paused", "SpoilBy" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ListingPhotos");

        migrationBuilder.DropTable(
            name: "Listings");

        migrationBuilder.DropColumn(
            name: "LocalityId",
            table: "Profiles");

        migrationBuilder.DropColumn(
            name: "LocationPromptDismissed",
            table: "Profiles");
    }
}
