using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261218010326_ListingsSearchFilteredCoveringIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Listings_PickupId_Paused_ModerationStatus_SuspensionHidden_SpoilBy",
            table: "Listings");

        migrationBuilder.CreateIndex(
            name: "IX_Listings_PickupId_SpoilBy",
            table: "Listings",
            columns: new[] { "PickupId", "SpoilBy" },
            filter: "[CollectedAt] IS NULL AND [DeletedAt] IS NULL AND [Paused] = 0 AND [ModerationStatus] = 0 AND [SuspensionHidden] = 0")
            .Annotation("SqlServer:Include", new[] { "OwnerId", "Kind", "Version", "CollectedAt", "DeletedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Listings_PickupId_SpoilBy",
            table: "Listings");

        migrationBuilder.CreateIndex(
            name: "IX_Listings_PickupId_Paused_ModerationStatus_SuspensionHidden_SpoilBy",
            table: "Listings",
            columns: new[] { "PickupId", "Paused", "ModerationStatus", "SuspensionHidden", "SpoilBy" });
    }
}
