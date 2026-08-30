using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDecisionSupportKnowledgeBase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TherapeuticClass",
                schema: "emr",
                table: "MedicationDefinitions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TherapeuticClassItemId",
                schema: "emr",
                table: "MedicationDefinitions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AllergyCrossReactivityRules",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AllergenItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    AllergenLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    MedicationDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    TherapeuticClassItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_AllergyCrossReactivityRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AllergyCrossReactivityRules_ClinicalCatalogItems_AllergenIt~",
                        column: x => x.AllergenItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AllergyCrossReactivityRules_ClinicalCatalogItems_Therapeuti~",
                        column: x => x.TherapeuticClassItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AllergyCrossReactivityRules_MedicationDefinitions_Medicatio~",
                        column: x => x.MedicationDefinitionId,
                        principalSchema: "emr",
                        principalTable: "MedicationDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DrugInteractionRules",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LeftMedicationDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    LeftTherapeuticClassItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    LeftLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RightMedicationDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    RightTherapeuticClassItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    RightLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Effect = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Management = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_DrugInteractionRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DrugInteractionRules_ClinicalCatalogItems_LeftTherapeuticCl~",
                        column: x => x.LeftTherapeuticClassItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DrugInteractionRules_ClinicalCatalogItems_RightTherapeuticC~",
                        column: x => x.RightTherapeuticClassItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DrugInteractionRules_MedicationDefinitions_LeftMedicationDe~",
                        column: x => x.LeftMedicationDefinitionId,
                        principalSchema: "emr",
                        principalTable: "MedicationDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DrugInteractionRules_MedicationDefinitions_RightMedicationD~",
                        column: x => x.RightMedicationDefinitionId,
                        principalSchema: "emr",
                        principalTable: "MedicationDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicationDoseRules",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationLabel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Route = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    MinAgeYears = table.Column<int>(type: "integer", nullable: true),
                    MaxAgeYears = table.Column<int>(type: "integer", nullable: true),
                    MinSingleDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MaxSingleDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MaxSingleDosePerKg = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    DoseUnitItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoseUnitLabel = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_MedicationDoseRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationDoseRules_ClinicalCatalogItems_DoseUnitItemId",
                        column: x => x.DoseUnitItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationDoseRules_MedicationDefinitions_MedicationDefinit~",
                        column: x => x.MedicationDefinitionId,
                        principalSchema: "emr",
                        principalTable: "MedicationDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AllergyCrossReactivityRules_AllergenItemId_IsActive",
                schema: "emr",
                table: "AllergyCrossReactivityRules",
                columns: new[] { "AllergenItemId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_AllergyCrossReactivityRules_IsDeleted",
                schema: "emr",
                table: "AllergyCrossReactivityRules",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AllergyCrossReactivityRules_MedicationDefinitionId",
                schema: "emr",
                table: "AllergyCrossReactivityRules",
                column: "MedicationDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_AllergyCrossReactivityRules_TherapeuticClassItemId",
                schema: "emr",
                table: "AllergyCrossReactivityRules",
                column: "TherapeuticClassItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DrugInteractionRules_IsActive",
                schema: "emr",
                table: "DrugInteractionRules",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_DrugInteractionRules_IsDeleted",
                schema: "emr",
                table: "DrugInteractionRules",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DrugInteractionRules_LeftMedicationDefinitionId",
                schema: "emr",
                table: "DrugInteractionRules",
                column: "LeftMedicationDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_DrugInteractionRules_LeftTherapeuticClassItemId",
                schema: "emr",
                table: "DrugInteractionRules",
                column: "LeftTherapeuticClassItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DrugInteractionRules_RightMedicationDefinitionId",
                schema: "emr",
                table: "DrugInteractionRules",
                column: "RightMedicationDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_DrugInteractionRules_RightTherapeuticClassItemId",
                schema: "emr",
                table: "DrugInteractionRules",
                column: "RightTherapeuticClassItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationDoseRules_DoseUnitItemId",
                schema: "emr",
                table: "MedicationDoseRules",
                column: "DoseUnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationDoseRules_IsDeleted",
                schema: "emr",
                table: "MedicationDoseRules",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationDoseRules_MedicationDefinitionId_IsActive",
                schema: "emr",
                table: "MedicationDoseRules",
                columns: new[] { "MedicationDefinitionId", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AllergyCrossReactivityRules",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "DrugInteractionRules",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "MedicationDoseRules",
                schema: "emr");

            migrationBuilder.DropColumn(
                name: "TherapeuticClass",
                schema: "emr",
                table: "MedicationDefinitions");

            migrationBuilder.DropColumn(
                name: "TherapeuticClassItemId",
                schema: "emr",
                table: "MedicationDefinitions");
        }
    }
}
