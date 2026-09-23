using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCdsDemotionProposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CdsDemotionProposals",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CdsRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    CdsRuleVersion = table.Column<int>(type: "integer", nullable: true),
                    ObservedSeverity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ObservedInterruptive = table.Column<bool>(type: "boolean", nullable: false),
                    FromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ToDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FireCount = table.Column<int>(type: "integer", nullable: false),
                    OverriddenCount = table.Column<int>(type: "integer", nullable: false),
                    OverrideRate = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                    TopReasonShare = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    TopReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProposedSeverity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ProposedInterruptive = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ProposedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ResultingCdsRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CdsDemotionProposals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CdsDemotionProposals_AppUsers_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CdsDemotionProposals_AppUsers_ProposedByUserId",
                        column: x => x.ProposedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CdsDemotionProposals_CdsRules_CdsRuleId",
                        column: x => x.CdsRuleId,
                        principalSchema: "pharmacy",
                        principalTable: "CdsRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CdsDemotionProposals_CdsRules_ResultingCdsRuleId",
                        column: x => x.ResultingCdsRuleId,
                        principalSchema: "pharmacy",
                        principalTable: "CdsRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CdsDemotionProposals_ClinicalCatalogItems_TopReasonItemId",
                        column: x => x.TopReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CdsDemotionProposals_CdsRuleId",
                schema: "pharmacy",
                table: "CdsDemotionProposals",
                column: "CdsRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_CdsDemotionProposals_DecidedByUserId",
                schema: "pharmacy",
                table: "CdsDemotionProposals",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CdsDemotionProposals_Kind",
                schema: "pharmacy",
                table: "CdsDemotionProposals",
                column: "Kind",
                unique: true,
                filter: "\"IsDeleted\" = false AND \"Status\" = 'Proposed'");

            migrationBuilder.CreateIndex(
                name: "IX_CdsDemotionProposals_ProposedByUserId",
                schema: "pharmacy",
                table: "CdsDemotionProposals",
                column: "ProposedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CdsDemotionProposals_ResultingCdsRuleId",
                schema: "pharmacy",
                table: "CdsDemotionProposals",
                column: "ResultingCdsRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_CdsDemotionProposals_Status",
                schema: "pharmacy",
                table: "CdsDemotionProposals",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CdsDemotionProposals_TopReasonItemId",
                schema: "pharmacy",
                table: "CdsDemotionProposals",
                column: "TopReasonItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CdsDemotionProposals",
                schema: "pharmacy");
        }
    }
}
