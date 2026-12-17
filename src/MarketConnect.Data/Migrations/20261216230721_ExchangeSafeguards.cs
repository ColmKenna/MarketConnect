using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261216230721_ExchangeSafeguards : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ModerationCases_SubjectKind_SubjectId",
            table: "ModerationCases");

        migrationBuilder.AddColumn<string>(
            name: "ListingUnit",
            table: "Exchanges",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE e SET ListingUnit = l.Unit
            FROM Exchanges AS e
            JOIN Listings AS l ON l.Id = e.ListingId
            WHERE l.Unit IS NOT NULL
            """);

        migrationBuilder.CreateIndex(
            name: "IX_ModerationCases_SubjectKind_SubjectId_SubjectOwnerId",
            table: "ModerationCases",
            columns: new[] { "SubjectKind", "SubjectId", "SubjectOwnerId" },
            unique: true,
            filter: "[State] IN (0, 1, 7)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ModerationCases_SubjectKind_SubjectId_SubjectOwnerId",
            table: "ModerationCases");

        migrationBuilder.DropColumn(
            name: "ListingUnit",
            table: "Exchanges");

        migrationBuilder.CreateIndex(
            name: "IX_ModerationCases_SubjectKind_SubjectId",
            table: "ModerationCases",
            columns: new[] { "SubjectKind", "SubjectId" },
            unique: true,
            filter: "[State] IN (0, 1, 7)");
    }
}
