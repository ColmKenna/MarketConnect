using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketConnect.Data.Migrations;

/// <inheritdoc />
public partial class _20261216185842_Exchanges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ExchangeMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExchangeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AuthorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExchangeMessages", x => x.Id);
                table.ForeignKey(
                    name: "FK_ExchangeMessages_Profiles_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "Exchanges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SeekerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SharerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                State = table.Column<int>(type: "int", nullable: false),
                OpenedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AgreedProposalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                AgreedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                EndedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                EndedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                EndReason = table.Column<int>(type: "int", nullable: true),
                EndDetail = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                CloseCause = table.Column<int>(type: "int", nullable: true),
                Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Exchanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_Exchanges_ListingRequests_RequestId",
                    column: x => x.RequestId,
                    principalTable: "ListingRequests",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_Exchanges_Listings_ListingId",
                    column: x => x.ListingId,
                    principalTable: "Listings",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_Exchanges_Profiles_SeekerId",
                    column: x => x.SeekerId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_Exchanges_Profiles_SharerId",
                    column: x => x.SharerId,
                    principalTable: "Profiles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "TermsProposals",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExchangeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProposedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                HandoverOn = table.Column<DateOnly>(type: "date", nullable: false),
                ReturnBy = table.Column<DateOnly>(type: "date", nullable: true),
                Quantity = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: true),
                InReturn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                IsChange = table.Column<bool>(type: "bit", nullable: false),
                State = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RespondedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TermsProposals", x => x.Id);
                table.ForeignKey(
                    name: "FK_TermsProposals_Exchanges_ExchangeId",
                    column: x => x.ExchangeId,
                    principalTable: "Exchanges",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_TermsProposals_Profiles_ProposedById",
                    column: x => x.ProposedById,
                    principalTable: "Profiles",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_ExchangeMessages_AuthorId",
            table: "ExchangeMessages",
            column: "AuthorId");

        migrationBuilder.CreateIndex(
            name: "IX_ExchangeMessages_ExchangeId_SentAt",
            table: "ExchangeMessages",
            columns: new[] { "ExchangeId", "SentAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Exchanges_AgreedProposalId",
            table: "Exchanges",
            column: "AgreedProposalId");

        migrationBuilder.CreateIndex(
            name: "IX_Exchanges_ListingId",
            table: "Exchanges",
            column: "ListingId",
            unique: true,
            filter: "[State] IN (0, 1)");

        migrationBuilder.CreateIndex(
            name: "IX_Exchanges_RequestId",
            table: "Exchanges",
            column: "RequestId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Exchanges_SeekerId_State",
            table: "Exchanges",
            columns: new[] { "SeekerId", "State" });

        migrationBuilder.CreateIndex(
            name: "IX_Exchanges_SharerId_State",
            table: "Exchanges",
            columns: new[] { "SharerId", "State" });

        migrationBuilder.CreateIndex(
            name: "IX_TermsProposals_ExchangeId",
            table: "TermsProposals",
            column: "ExchangeId",
            unique: true,
            filter: "[State] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_TermsProposals_ExchangeId_CreatedAt",
            table: "TermsProposals",
            columns: new[] { "ExchangeId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_TermsProposals_ProposedById",
            table: "TermsProposals",
            column: "ProposedById");

        migrationBuilder.AddForeignKey(
            name: "FK_ExchangeMessages_Exchanges_ExchangeId",
            table: "ExchangeMessages",
            column: "ExchangeId",
            principalTable: "Exchanges",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_Exchanges_TermsProposals_AgreedProposalId",
            table: "Exchanges",
            column: "AgreedProposalId",
            principalTable: "TermsProposals",
            principalColumn: "Id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_TermsProposals_Exchanges_ExchangeId",
            table: "TermsProposals");

        migrationBuilder.DropTable(
            name: "ExchangeMessages");

        migrationBuilder.DropTable(
            name: "Exchanges");

        migrationBuilder.DropTable(
            name: "TermsProposals");
    }
}
