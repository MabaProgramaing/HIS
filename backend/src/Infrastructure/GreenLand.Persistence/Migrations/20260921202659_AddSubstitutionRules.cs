using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSubstitutionRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SubstitutionAcknowledgements",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderedConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposedConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    AlternativeType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PrescriberClarificationId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_SubstitutionAcknowledgements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubstitutionAcknowledgements_AppUsers_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubstitutionAcknowledgements_AppUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubstitutionAcknowledgements_ClinicalCatalogItems_ReasonIte~",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubstitutionAcknowledgements_MedicationConcepts_OrderedConc~",
                        column: x => x.OrderedConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubstitutionAcknowledgements_MedicationConcepts_ProposedCon~",
                        column: x => x.ProposedConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubstitutionAcknowledgements_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SubstitutionAcknowledgements_PrescriberClarifications_Presc~",
                        column: x => x.PrescriberClarificationId,
                        principalSchema: "pharmacy",
                        principalTable: "PrescriberClarifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubstitutionRules",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    AlternativeType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Scope = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ScopeEntityId = table.Column<Guid>(type: "uuid", nullable: true),
                    Decision = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    ApprovedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_SubstitutionRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubstitutionRules_AppUsers_ApprovedByUserId",
                        column: x => x.ApprovedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionAcknowledgements_DecidedByUserId",
                schema: "pharmacy",
                table: "SubstitutionAcknowledgements",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionAcknowledgements_OrderedConceptId",
                schema: "pharmacy",
                table: "SubstitutionAcknowledgements",
                column: "OrderedConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionAcknowledgements_PharmacyOrderId_OrderedConcept~",
                schema: "pharmacy",
                table: "SubstitutionAcknowledgements",
                columns: new[] { "PharmacyOrderId", "OrderedConceptId", "ProposedConceptId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionAcknowledgements_PrescriberClarificationId",
                schema: "pharmacy",
                table: "SubstitutionAcknowledgements",
                column: "PrescriberClarificationId");

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionAcknowledgements_ProposedConceptId",
                schema: "pharmacy",
                table: "SubstitutionAcknowledgements",
                column: "ProposedConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionAcknowledgements_ReasonItemId",
                schema: "pharmacy",
                table: "SubstitutionAcknowledgements",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionAcknowledgements_RequestedByUserId",
                schema: "pharmacy",
                table: "SubstitutionAcknowledgements",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionRules_ApprovedByUserId",
                schema: "pharmacy",
                table: "SubstitutionRules",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionRules_FacilityId_IsActive",
                schema: "pharmacy",
                table: "SubstitutionRules",
                columns: new[] { "FacilityId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_SubstitutionRules_Scope_ScopeEntityId_IsActive",
                schema: "pharmacy",
                table: "SubstitutionRules",
                columns: new[] { "Scope", "ScopeEntityId", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubstitutionAcknowledgements",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "SubstitutionRules",
                schema: "pharmacy");
        }
    }
}
