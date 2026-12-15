using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261214235034_CreateSharingProfiles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Profiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Issuer = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false, collation: "Latin1_General_100_BIN2"),
                Subject = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false, collation: "Latin1_General_100_BIN2"),
                ProfileName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                IsPrivate = table.Column<bool>(type: "bit", nullable: false),
                IsVerified = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Profiles", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Profiles_Issuer_Subject",
            table: "Profiles",
            columns: new[] { "Issuer", "Subject" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Profiles");
    }
}
