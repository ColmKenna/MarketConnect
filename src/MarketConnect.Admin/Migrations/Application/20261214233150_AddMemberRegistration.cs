using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Admin.Migrations.Application;

/// <inheritdoc />
public partial class _20261214233150_AddMemberRegistration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (
                SELECT 1 FROM [AspNetUsers]
                WHERE [NormalizedEmail] IS NOT NULL
                GROUP BY [NormalizedEmail]
                HAVING COUNT(*) > 1
            )
                THROW 51000, 'Resolve duplicate normalized account emails before enabling registration.', 1;
            """);

        migrationBuilder.DropIndex(
            name: "EmailIndex",
            table: "AspNetUsers");

        migrationBuilder.AddColumn<string>(
            name: "ProfileNameSeed",
            table: "AspNetUsers",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "RegistrationConsentUtc",
            table: "AspNetUsers",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RegistrationNoticeVersion",
            table: "AspNetUsers",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "RegistrationMail",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Recipient = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                NextAttemptUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DeliveredUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RegistrationMail", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail",
            unique: true,
            filter: "[NormalizedEmail] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_RegistrationMail_DeliveredUtc_NextAttemptUtc",
            table: "RegistrationMail",
            columns: new[] { "DeliveredUtc", "NextAttemptUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RegistrationMail");

        migrationBuilder.DropIndex(
            name: "EmailIndex",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "ProfileNameSeed",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "RegistrationConsentUtc",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "RegistrationNoticeVersion",
            table: "AspNetUsers");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");
    }
}
