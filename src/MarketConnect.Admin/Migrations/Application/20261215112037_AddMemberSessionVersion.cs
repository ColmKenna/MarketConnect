using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Admin.Migrations.Application;

/// <inheritdoc />
public partial class _20261215112037_AddMemberSessionVersion : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "SessionVersion",
            table: "AspNetUsers",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.Sql(
            "UPDATE [AspNetUsers] SET [SessionVersion] = NEWID() WHERE [RegistrationConsentUtc] IS NOT NULL AND [SessionVersion] IS NULL;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "SessionVersion",
            table: "AspNetUsers");
    }
}
