using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261216111939_ModerationFoundation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Listings_PickupId_Paused_SpoilBy",
            table: "Listings");

        migrationBuilder.AddColumn<bool>(
            name: "Suspended",
            table: "Profiles",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "SuspendedAt",
            table: "Profiles",
            type: "datetimeoffset",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SuspensionReason",
            table: "Profiles",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ModerationReason",
            table: "Listings",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ModerationStatus",
            table: "Listings",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<bool>(
            name: "SuspensionHidden",
            table: "Listings",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "Summary",
            table: "ActivityEntry",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Target",
            table: "ActivityEntry",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Guid>(
            name: "TargetId",
            table: "ActivityEntry",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ModerationAudits",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Actor = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                TargetProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Detail = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModerationAudits", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ModerationCases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubjectKind = table.Column<int>(type: "int", nullable: false),
                SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubjectOwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                State = table.Column<int>(type: "int", nullable: false),
                Severity = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ClaimedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimToken = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ClaimUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ResolvedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ResolutionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                EscalationNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                RetainUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModerationCases", x => x.Id);
                table.ForeignKey(
                    name: "FK_ModerationCases_Profiles_SubjectOwnerId",
                    column: x => x.SubjectOwnerId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "ModeratorGrants",
            columns: table => new
            {
                StaffId = table.Column<string>(type: "nvarchar(450)", nullable: false, collation: "Latin1_General_100_BIN2")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModeratorGrants", x => x.StaffId);
            });

        migrationBuilder.CreateTable(
            name: "MemberSuspensions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                MemberProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                SuspendedBy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                SuspendedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ReinstatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ReinstatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ReinstatementNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                RetainUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MemberSuspensions", x => x.Id);
                table.ForeignKey(
                    name: "FK_MemberSuspensions_ModerationCases_CaseId",
                    column: x => x.CaseId,
                    principalTable: "ModerationCases",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_MemberSuspensions_Profiles_MemberProfileId",
                    column: x => x.MemberProfileId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "ModerationReports",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ReporterProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Reason = table.Column<int>(type: "int", nullable: false),
                Detail = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModerationReports", x => x.Id);
                table.ForeignKey(
                    name: "FK_ModerationReports_ModerationCases_CaseId",
                    column: x => x.CaseId,
                    principalTable: "ModerationCases",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ModerationReports_Profiles_ReporterProfileId",
                    column: x => x.ReporterProfileId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "ModerationWarnings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                MemberProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                IssuedBy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                IssuedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RetainUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModerationWarnings", x => x.Id);
                table.ForeignKey(
                    name: "FK_ModerationWarnings_ModerationCases_CaseId",
                    column: x => x.CaseId,
                    principalTable: "ModerationCases",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ModerationWarnings_Profiles_MemberProfileId",
                    column: x => x.MemberProfileId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_Listings_PickupId_Paused_ModerationStatus_SuspensionHidden_SpoilBy",
            table: "Listings",
            columns: new[] { "PickupId", "Paused", "ModerationStatus", "SuspensionHidden", "SpoilBy" });

        migrationBuilder.CreateIndex(
            name: "IX_MemberSuspensions_CaseId",
            table: "MemberSuspensions",
            column: "CaseId");

        migrationBuilder.CreateIndex(
            name: "IX_MemberSuspensions_MemberProfileId_ReinstatedAt",
            table: "MemberSuspensions",
            columns: new[] { "MemberProfileId", "ReinstatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ModerationAudits_CaseId_At",
            table: "ModerationAudits",
            columns: new[] { "CaseId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_ModerationAudits_TargetProfileId_At",
            table: "ModerationAudits",
            columns: new[] { "TargetProfileId", "At" });

        migrationBuilder.CreateIndex(
            name: "IX_ModerationCases_State_Severity_CreatedAt",
            table: "ModerationCases",
            columns: new[] { "State", "Severity", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ModerationCases_SubjectKind_SubjectId",
            table: "ModerationCases",
            columns: new[] { "SubjectKind", "SubjectId" },
            unique: true,
            filter: "[State] IN (0, 1, 7)");

        migrationBuilder.CreateIndex(
            name: "IX_ModerationCases_SubjectOwnerId",
            table: "ModerationCases",
            column: "SubjectOwnerId");

        migrationBuilder.CreateIndex(
            name: "IX_ModerationReports_CaseId_SubmittedAt",
            table: "ModerationReports",
            columns: new[] { "CaseId", "SubmittedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ModerationReports_ReporterProfileId",
            table: "ModerationReports",
            column: "ReporterProfileId");

        migrationBuilder.CreateIndex(
            name: "IX_ModerationWarnings_CaseId",
            table: "ModerationWarnings",
            column: "CaseId");

        migrationBuilder.CreateIndex(
            name: "IX_ModerationWarnings_MemberProfileId_IssuedAt",
            table: "ModerationWarnings",
            columns: new[] { "MemberProfileId", "IssuedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MemberSuspensions");

        migrationBuilder.DropTable(
            name: "ModerationAudits");

        migrationBuilder.DropTable(
            name: "ModerationReports");

        migrationBuilder.DropTable(
            name: "ModerationWarnings");

        migrationBuilder.DropTable(
            name: "ModeratorGrants");

        migrationBuilder.DropTable(
            name: "ModerationCases");

        migrationBuilder.DropIndex(
            name: "IX_Listings_PickupId_Paused_ModerationStatus_SuspensionHidden_SpoilBy",
            table: "Listings");

        migrationBuilder.DropColumn(
            name: "Suspended",
            table: "Profiles");

        migrationBuilder.DropColumn(
            name: "SuspendedAt",
            table: "Profiles");

        migrationBuilder.DropColumn(
            name: "SuspensionReason",
            table: "Profiles");

        migrationBuilder.DropColumn(
            name: "ModerationReason",
            table: "Listings");

        migrationBuilder.DropColumn(
            name: "ModerationStatus",
            table: "Listings");

        migrationBuilder.DropColumn(
            name: "SuspensionHidden",
            table: "Listings");

        migrationBuilder.DropColumn(
            name: "Summary",
            table: "ActivityEntry");

        migrationBuilder.DropColumn(
            name: "Target",
            table: "ActivityEntry");

        migrationBuilder.DropColumn(
            name: "TargetId",
            table: "ActivityEntry");

        migrationBuilder.CreateIndex(
            name: "IX_Listings_PickupId_Paused_SpoilBy",
            table: "Listings",
            columns: new[] { "PickupId", "Paused", "SpoilBy" });
    }
}
