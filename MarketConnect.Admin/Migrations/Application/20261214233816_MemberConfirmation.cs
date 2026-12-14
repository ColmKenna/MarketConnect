using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Admin.Migrations.Application;

/// <inheritdoc />
public partial class _20261214233816_MemberConfirmation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ConfirmationToken",
            table: "RegistrationMail",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ConfirmationGeneration",
            table: "AspNetUsers",
            type: "uniqueidentifier",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ConfirmationToken",
            table: "RegistrationMail");

        migrationBuilder.DropColumn(
            name: "ConfirmationGeneration",
            table: "AspNetUsers");
    }
}
