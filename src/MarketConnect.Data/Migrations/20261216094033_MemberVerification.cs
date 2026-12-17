using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261216094033_MemberVerification : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM Profiles WHERE IsVerified = 1)
                THROW 51000, 'Reconcile legacy verified profiles before applying M4.', 1;
            """);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "AddressApproved",
            table: "Profiles",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "IdentityApproved",
            table: "Profiles",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "PreviousAddress",
            table: "Profiles",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "ResidenceLocked",
            table: "Profiles",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "ResidentialLocalityId",
            table: "Profiles",
            type: "int",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ActivityEntry",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Kind = table.Column<int>(type: "int", nullable: false),
                Event = table.Column<int>(type: "int", nullable: false),
                At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Seen = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ActivityEntry", x => x.Id);
                table.ForeignKey(
                    name: "FK_ActivityEntry_Profiles_OwnerId",
                    column: x => x.OwnerId,
                    principalTable: "Profiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReviewAudit",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Actor = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Action = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Kind = table.Column<int>(type: "int", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewAudit", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ReviewerGrant",
            columns: table => new
            {
                StaffId = table.Column<string>(type: "nvarchar(450)", nullable: false, collation: "Latin1_General_100_BIN2")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewerGrant", x => x.StaffId);
            });

        migrationBuilder.CreateTable(
            name: "VerificationCase",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
                Received = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Repeat = table.Column<bool>(type: "bit", nullable: false),
                State = table.Column<int>(type: "int", nullable: false),
                Reviewer = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Claim = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Until = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Closed = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Note = table.Column<string>(type: "nvarchar(max)", nullable: true),
                Alerted = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VerificationCase", x => x.Id);
                table.ForeignKey(
                    name: "FK_VerificationCase_Profiles_OwnerId",
                    column: x => x.OwnerId,
                    principalTable: "Profiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EvidencePage",
            columns: table => new
            {
                CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                Image = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EvidencePage", x => new { x.CaseId, x.Position });
                table.ForeignKey(
                    name: "FK_EvidencePage_VerificationCase_CaseId",
                    column: x => x.CaseId,
                    principalTable: "VerificationCase",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ActivityEntry_CaseId_Event",
            table: "ActivityEntry",
            columns: new[] { "CaseId", "Event" },
            unique: true,
            filter: "[CaseId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ActivityEntry_OwnerId_Id",
            table: "ActivityEntry",
            columns: new[] { "OwnerId", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_VerificationCase_OwnerId_Kind",
            table: "VerificationCase",
            columns: new[] { "OwnerId", "Kind" },
            unique: true,
            filter: "[State] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_VerificationCase_State_Received",
            table: "VerificationCase",
            columns: new[] { "State", "Received" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Up refuses legacy verified profiles, so clear the flag M4 approvals set before
        // their dates are dropped; otherwise re-applying M4 would fail its own guard.
        migrationBuilder.Sql(
            "UPDATE Profiles SET IsVerified = 0 WHERE IdentityApproved IS NOT NULL OR AddressApproved IS NOT NULL;");

        migrationBuilder.DropTable(
            name: "ActivityEntry");

        migrationBuilder.DropTable(
            name: "EvidencePage");

        migrationBuilder.DropTable(
            name: "ReviewAudit");

        migrationBuilder.DropTable(
            name: "ReviewerGrant");

        migrationBuilder.DropTable(
            name: "VerificationCase");

        migrationBuilder.DropColumn(
            name: "AddressApproved",
            table: "Profiles");

        migrationBuilder.DropColumn(
            name: "IdentityApproved",
            table: "Profiles");

        migrationBuilder.DropColumn(
            name: "PreviousAddress",
            table: "Profiles");

        migrationBuilder.DropColumn(
            name: "ResidenceLocked",
            table: "Profiles");

        migrationBuilder.DropColumn(
            name: "ResidentialLocalityId",
            table: "Profiles");
    }
}
