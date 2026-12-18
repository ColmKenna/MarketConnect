using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261218004845_AddUnseenActivityFilteredIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_ActivityEntry_OwnerId_Id_Unseen",
            table: "ActivityEntry",
            columns: new[] { "OwnerId", "Id" },
            filter: "[Seen] = 0")
            .Annotation("SqlServer:Include", new[] { "Target", "TargetId", "Summary" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ActivityEntry_OwnerId_Id_Unseen",
            table: "ActivityEntry");
    }
}
