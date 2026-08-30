using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyOncologyNutrition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AdministerAt",
                schema: "pharmacy",
                table: "CompoundingOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InfusionDurationMinutes",
                schema: "pharmacy",
                table: "CompoundingOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InfusionRateMlPerHour",
                schema: "pharmacy",
                table: "CompoundingOrders",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalVolumeMl",
                schema: "pharmacy",
                table: "CompoundingOrders",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OsmolarityMOsmPerL",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalKilocalories",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalVolumeMl",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NutritionComponentProfiles",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NutritionComponentItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    KilocaloriesPerUnit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    MilliosmolesPerUnit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    MillilitresPerUnit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    Reference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_NutritionComponentProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NutritionComponentProfiles_ClinicalCatalogItems_NutritionCo~",
                        column: x => x.NutritionComponentItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NutritionComponentProfiles_ClinicalCatalogItems_UnitItemId",
                        column: x => x.UnitItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NutritionOrderComponents",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundingOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    NutritionComponentItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    UnitItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_NutritionOrderComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NutritionOrderComponents_ClinicalCatalogItems_NutritionComp~",
                        column: x => x.NutritionComponentItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NutritionOrderComponents_ClinicalCatalogItems_UnitItemId",
                        column: x => x.UnitItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NutritionOrderComponents_CompoundingOrders_CompoundingOrder~",
                        column: x => x.CompoundingOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundingOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NutritionOrderComponents_MedicationProducts_MedicationProdu~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PreparationClinicalContexts",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundingOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    HeightCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    WeightKg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    MeasuredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SourceVitalSignsId = table.Column<Guid>(type: "uuid", nullable: true),
                    BodySurfaceAreaM2 = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: true),
                    BsaFormulaItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    VerifiedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PreparationClinicalContexts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PreparationClinicalContexts_AppUsers_VerifiedByUserId",
                        column: x => x.VerifiedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationClinicalContexts_ClinicalCatalogItems_BsaFormula~",
                        column: x => x.BsaFormulaItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationClinicalContexts_CompoundingOrders_CompoundingOr~",
                        column: x => x.CompoundingOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundingOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationClinicalContexts_VitalSigns_SourceVitalSignsId",
                        column: x => x.SourceVitalSignsId,
                        principalSchema: "emr",
                        principalTable: "VitalSigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PreparationSafetyChecks",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundingOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    SafetyCheckItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IsMandatory = table.Column<bool>(type: "boolean", nullable: false),
                    ConfirmedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_PreparationSafetyChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PreparationSafetyChecks_AppUsers_ConfirmedByUserId",
                        column: x => x.ConfirmedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationSafetyChecks_ClinicalCatalogItems_SafetyCheckIte~",
                        column: x => x.SafetyCheckItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationSafetyChecks_CompoundingOrders_CompoundingOrderId",
                        column: x => x.CompoundingOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundingOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PreparationVerificationChecks",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundedPreparationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Dimension = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    CheckedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_PreparationVerificationChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PreparationVerificationChecks_AppUsers_CheckedByUserId",
                        column: x => x.CheckedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationVerificationChecks_CompoundedPreparations_Compou~",
                        column: x => x.CompoundedPreparationId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundedPreparations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PreparationLabValues",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PreparationClinicalContextId = table.Column<Guid>(type: "uuid", nullable: false),
                    LaboratoryResultId = table.Column<Guid>(type: "uuid", nullable: true),
                    LabTestDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    TestName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NumericValue = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    TextValue = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Unit = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsAbnormal = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_PreparationLabValues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PreparationLabValues_LabTestDefinitions_LabTestDefinitionId",
                        column: x => x.LabTestDefinitionId,
                        principalSchema: "emr",
                        principalTable: "LabTestDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationLabValues_LaboratoryResults_LaboratoryResultId",
                        column: x => x.LaboratoryResultId,
                        principalSchema: "emr",
                        principalTable: "LaboratoryResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationLabValues_PreparationClinicalContexts_Preparatio~",
                        column: x => x.PreparationClinicalContextId,
                        principalSchema: "pharmacy",
                        principalTable: "PreparationClinicalContexts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NutritionComponentProfiles_NutritionComponentItemId_UnitIte~",
                schema: "pharmacy",
                table: "NutritionComponentProfiles",
                columns: new[] { "NutritionComponentItemId", "UnitItemId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_NutritionComponentProfiles_UnitItemId",
                schema: "pharmacy",
                table: "NutritionComponentProfiles",
                column: "UnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_NutritionOrderComponents_CompoundingOrderId",
                schema: "pharmacy",
                table: "NutritionOrderComponents",
                column: "CompoundingOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_NutritionOrderComponents_MedicationProductId",
                schema: "pharmacy",
                table: "NutritionOrderComponents",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_NutritionOrderComponents_NutritionComponentItemId",
                schema: "pharmacy",
                table: "NutritionOrderComponents",
                column: "NutritionComponentItemId");

            migrationBuilder.CreateIndex(
                name: "IX_NutritionOrderComponents_UnitItemId",
                schema: "pharmacy",
                table: "NutritionOrderComponents",
                column: "UnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationClinicalContexts_BsaFormulaItemId",
                schema: "pharmacy",
                table: "PreparationClinicalContexts",
                column: "BsaFormulaItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationClinicalContexts_CompoundingOrderId",
                schema: "pharmacy",
                table: "PreparationClinicalContexts",
                column: "CompoundingOrderId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationClinicalContexts_SourceVitalSignsId",
                schema: "pharmacy",
                table: "PreparationClinicalContexts",
                column: "SourceVitalSignsId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationClinicalContexts_VerifiedByUserId",
                schema: "pharmacy",
                table: "PreparationClinicalContexts",
                column: "VerifiedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationLabValues_LaboratoryResultId",
                schema: "pharmacy",
                table: "PreparationLabValues",
                column: "LaboratoryResultId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationLabValues_LabTestDefinitionId",
                schema: "pharmacy",
                table: "PreparationLabValues",
                column: "LabTestDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationLabValues_PreparationClinicalContextId",
                schema: "pharmacy",
                table: "PreparationLabValues",
                column: "PreparationClinicalContextId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationSafetyChecks_CompoundingOrderId_SafetyCheckItemId",
                schema: "pharmacy",
                table: "PreparationSafetyChecks",
                columns: new[] { "CompoundingOrderId", "SafetyCheckItemId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationSafetyChecks_ConfirmedByUserId",
                schema: "pharmacy",
                table: "PreparationSafetyChecks",
                column: "ConfirmedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationSafetyChecks_SafetyCheckItemId",
                schema: "pharmacy",
                table: "PreparationSafetyChecks",
                column: "SafetyCheckItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationVerificationChecks_CheckedByUserId",
                schema: "pharmacy",
                table: "PreparationVerificationChecks",
                column: "CheckedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationVerificationChecks_CompoundedPreparationId_Dimen~",
                schema: "pharmacy",
                table: "PreparationVerificationChecks",
                columns: new[] { "CompoundedPreparationId", "Dimension" },
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NutritionComponentProfiles",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "NutritionOrderComponents",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PreparationLabValues",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PreparationSafetyChecks",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PreparationVerificationChecks",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PreparationClinicalContexts",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "AdministerAt",
                schema: "pharmacy",
                table: "CompoundingOrders");

            migrationBuilder.DropColumn(
                name: "InfusionDurationMinutes",
                schema: "pharmacy",
                table: "CompoundingOrders");

            migrationBuilder.DropColumn(
                name: "InfusionRateMlPerHour",
                schema: "pharmacy",
                table: "CompoundingOrders");

            migrationBuilder.DropColumn(
                name: "TotalVolumeMl",
                schema: "pharmacy",
                table: "CompoundingOrders");

            migrationBuilder.DropColumn(
                name: "OsmolarityMOsmPerL",
                schema: "pharmacy",
                table: "CompoundedPreparations");

            migrationBuilder.DropColumn(
                name: "TotalKilocalories",
                schema: "pharmacy",
                table: "CompoundedPreparations");

            migrationBuilder.DropColumn(
                name: "TotalVolumeMl",
                schema: "pharmacy",
                table: "CompoundedPreparations");
        }
    }
}
