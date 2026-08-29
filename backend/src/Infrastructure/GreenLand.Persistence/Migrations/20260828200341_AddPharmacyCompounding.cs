using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyCompounding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CompoundingFormulas",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CompoundingType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ProducedMedicationConceptId = table.Column<Guid>(type: "uuid", nullable: true),
                    YieldUnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_CompoundingFormulas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompoundingFormulas_MedicationConcepts_ProducedMedicationCo~",
                        column: x => x.ProducedMedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingFormulas_UnitsOfMeasure_YieldUnitOfMeasureId",
                        column: x => x.YieldUnitOfMeasureId,
                        principalSchema: "inventory",
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompoundingFormulaVersions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundingFormulaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Procedure = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    ExpectedYield = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    YieldTolerancePercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    Packaging = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    StorageConditionItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    BeyondUseHours = table.Column<int>(type: "integer", nullable: true),
                    StabilityReference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    EquipmentNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PublishedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RetiredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_CompoundingFormulaVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompoundingFormulaVersions_AppUsers_PublishedByUserId",
                        column: x => x.PublishedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingFormulaVersions_ClinicalCatalogItems_StorageCond~",
                        column: x => x.StorageConditionItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingFormulaVersions_CompoundingFormulas_CompoundingF~",
                        column: x => x.CompoundingFormulaId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundingFormulas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompoundingFormulaIngredients",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundingFormulaVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    UnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsBaseSolution = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_CompoundingFormulaIngredients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompoundingFormulaIngredients_CompoundingFormulaVersions_Co~",
                        column: x => x.CompoundingFormulaVersionId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundingFormulaVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CompoundingFormulaIngredients_MedicationConcepts_Medication~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingFormulaIngredients_UnitsOfMeasure_UnitOfMeasureId",
                        column: x => x.UnitOfMeasureId,
                        principalSchema: "inventory",
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompoundingOrders",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CompoundingFormulaVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RequiredBy = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_CompoundingOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompoundingOrders_AppUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingOrders_CompoundingFormulaVersions_CompoundingFor~",
                        column: x => x.CompoundingFormulaVersionId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundingFormulaVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingOrders_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingOrders_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingOrders_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingOrders_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompoundedPreparations",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CompoundingOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundingFormulaVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    PreparedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PreparedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ActualYield = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    YieldVariance = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CheckedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    BeyondUseDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    WorkAreaReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RejectionReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    RejectionNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_CompoundedPreparations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompoundedPreparations_AppUsers_CheckedByUserId",
                        column: x => x.CheckedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundedPreparations_AppUsers_PreparedByUserId",
                        column: x => x.PreparedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundedPreparations_ClinicalCatalogItems_RejectionReason~",
                        column: x => x.RejectionReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundedPreparations_CompoundingFormulaVersions_Compoundi~",
                        column: x => x.CompoundingFormulaVersionId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundingFormulaVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundedPreparations_CompoundingOrders_CompoundingOrderId",
                        column: x => x.CompoundingOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundingOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundedPreparations_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundedPreparations_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompoundingIngredientUses",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundedPreparationId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    PlannedQuantity = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    InventoryTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                    StockSourceKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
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
                    table.PrimaryKey("PK_CompoundingIngredientUses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompoundingIngredientUses_CompoundedPreparations_Compounded~",
                        column: x => x.CompoundedPreparationId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundedPreparations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingIngredientUses_InventoryTransactions_InventoryTr~",
                        column: x => x.InventoryTransactionId,
                        principalSchema: "inventory",
                        principalTable: "InventoryTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingIngredientUses_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingIngredientUses_MedicationConcepts_MedicationConc~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingIngredientUses_MedicationProducts_MedicationProd~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundingIngredientUses_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_BatchNumber",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "BatchNumber",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_CheckedByUserId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "CheckedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_CompoundingFormulaVersionId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "CompoundingFormulaVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_CompoundingOrderId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "CompoundingOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_PatientId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_PharmacyLocationId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_PreparedByUserId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "PreparedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_RejectionReasonItemId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                column: "RejectionReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundedPreparations_Status_PharmacyLocationId",
                schema: "pharmacy",
                table: "CompoundedPreparations",
                columns: new[] { "Status", "PharmacyLocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulaIngredients_CompoundingFormulaVersionId",
                schema: "pharmacy",
                table: "CompoundingFormulaIngredients",
                column: "CompoundingFormulaVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulaIngredients_MedicationConceptId",
                schema: "pharmacy",
                table: "CompoundingFormulaIngredients",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulaIngredients_UnitOfMeasureId",
                schema: "pharmacy",
                table: "CompoundingFormulaIngredients",
                column: "UnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulas_Code",
                schema: "pharmacy",
                table: "CompoundingFormulas",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulas_CompoundingType_IsActive",
                schema: "pharmacy",
                table: "CompoundingFormulas",
                columns: new[] { "CompoundingType", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulas_ProducedMedicationConceptId",
                schema: "pharmacy",
                table: "CompoundingFormulas",
                column: "ProducedMedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulas_YieldUnitOfMeasureId",
                schema: "pharmacy",
                table: "CompoundingFormulas",
                column: "YieldUnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulaVersions_CompoundingFormulaId_Version",
                schema: "pharmacy",
                table: "CompoundingFormulaVersions",
                columns: new[] { "CompoundingFormulaId", "Version" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulaVersions_PublishedByUserId",
                schema: "pharmacy",
                table: "CompoundingFormulaVersions",
                column: "PublishedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulaVersions_Status",
                schema: "pharmacy",
                table: "CompoundingFormulaVersions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingFormulaVersions_StorageConditionItemId",
                schema: "pharmacy",
                table: "CompoundingFormulaVersions",
                column: "StorageConditionItemId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingIngredientUses_CompoundedPreparationId",
                schema: "pharmacy",
                table: "CompoundingIngredientUses",
                column: "CompoundedPreparationId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingIngredientUses_InventoryItemId",
                schema: "pharmacy",
                table: "CompoundingIngredientUses",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingIngredientUses_InventoryTransactionId",
                schema: "pharmacy",
                table: "CompoundingIngredientUses",
                column: "InventoryTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingIngredientUses_MedicationConceptId",
                schema: "pharmacy",
                table: "CompoundingIngredientUses",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingIngredientUses_MedicationProductId",
                schema: "pharmacy",
                table: "CompoundingIngredientUses",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingIngredientUses_StockLotId",
                schema: "pharmacy",
                table: "CompoundingIngredientUses",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingIngredientUses_StockSourceKey",
                schema: "pharmacy",
                table: "CompoundingIngredientUses",
                column: "StockSourceKey",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingOrders_CompoundingFormulaVersionId",
                schema: "pharmacy",
                table: "CompoundingOrders",
                column: "CompoundingFormulaVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingOrders_EncounterId",
                schema: "pharmacy",
                table: "CompoundingOrders",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingOrders_Number",
                schema: "pharmacy",
                table: "CompoundingOrders",
                column: "Number",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingOrders_PatientId",
                schema: "pharmacy",
                table: "CompoundingOrders",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingOrders_PharmacyLocationId",
                schema: "pharmacy",
                table: "CompoundingOrders",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingOrders_PharmacyOrderId",
                schema: "pharmacy",
                table: "CompoundingOrders",
                column: "PharmacyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingOrders_RequestedByUserId",
                schema: "pharmacy",
                table: "CompoundingOrders",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundingOrders_Status_PharmacyLocationId",
                schema: "pharmacy",
                table: "CompoundingOrders",
                columns: new[] { "Status", "PharmacyLocationId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompoundingFormulaIngredients",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CompoundingIngredientUses",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CompoundedPreparations",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CompoundingOrders",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CompoundingFormulaVersions",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CompoundingFormulas",
                schema: "pharmacy");
        }
    }
}
