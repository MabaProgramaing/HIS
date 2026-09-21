using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGovernedDecisionSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RelatedAllergyId",
                schema: "pharmacy",
                table: "PrescriberClarifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DegradedReason",
                schema: "pharmacy",
                table: "PharmacyVerifications",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KnowledgeSourceVersion",
                schema: "pharmacy",
                table: "PharmacyVerifications",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CdsRules",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Severity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    IsInterruptive = table.Column<bool>(type: "boolean", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_CdsRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CdsRules_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VerificationRuleEvaluations",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyVerificationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CdsRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RuleSource = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RuleVersion = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CdsRuleVersion = table.Column<int>(type: "integer", nullable: true),
                    Severity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    WasInterruptive = table.Column<bool>(type: "boolean", nullable: false),
                    WasOverridden = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_VerificationRuleEvaluations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VerificationRuleEvaluations_CdsRules_CdsRuleId",
                        column: x => x.CdsRuleId,
                        principalSchema: "pharmacy",
                        principalTable: "CdsRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VerificationRuleEvaluations_PharmacyVerifications_PharmacyV~",
                        column: x => x.PharmacyVerificationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyVerifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PrescriberClarifications_RelatedAllergyId",
                schema: "pharmacy",
                table: "PrescriberClarifications",
                column: "RelatedAllergyId");

            migrationBuilder.CreateIndex(
                name: "IX_CdsRules_FacilityId_Kind_Version",
                schema: "pharmacy",
                table: "CdsRules",
                columns: new[] { "FacilityId", "Kind", "Version" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CdsRules_Kind_IsActive",
                schema: "pharmacy",
                table: "CdsRules",
                columns: new[] { "Kind", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_VerificationRuleEvaluations_CdsRuleId",
                schema: "pharmacy",
                table: "VerificationRuleEvaluations",
                column: "CdsRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_VerificationRuleEvaluations_Kind_WasOverridden",
                schema: "pharmacy",
                table: "VerificationRuleEvaluations",
                columns: new[] { "Kind", "WasOverridden" });

            migrationBuilder.CreateIndex(
                name: "IX_VerificationRuleEvaluations_PharmacyVerificationId",
                schema: "pharmacy",
                table: "VerificationRuleEvaluations",
                column: "PharmacyVerificationId");

            migrationBuilder.AddForeignKey(
                name: "FK_PrescriberClarifications_Allergies_RelatedAllergyId",
                schema: "pharmacy",
                table: "PrescriberClarifications",
                column: "RelatedAllergyId",
                principalSchema: "emr",
                principalTable: "Allergies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PrescriberClarifications_Allergies_RelatedAllergyId",
                schema: "pharmacy",
                table: "PrescriberClarifications");

            migrationBuilder.DropTable(
                name: "VerificationRuleEvaluations",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CdsRules",
                schema: "pharmacy");

            migrationBuilder.DropIndex(
                name: "IX_PrescriberClarifications_RelatedAllergyId",
                schema: "pharmacy",
                table: "PrescriberClarifications");

            migrationBuilder.DropColumn(
                name: "RelatedAllergyId",
                schema: "pharmacy",
                table: "PrescriberClarifications");

            migrationBuilder.DropColumn(
                name: "DegradedReason",
                schema: "pharmacy",
                table: "PharmacyVerifications");

            migrationBuilder.DropColumn(
                name: "KnowledgeSourceVersion",
                schema: "pharmacy",
                table: "PharmacyVerifications");
        }
    }
}
