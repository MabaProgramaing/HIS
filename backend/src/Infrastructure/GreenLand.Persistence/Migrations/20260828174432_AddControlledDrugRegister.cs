using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddControlledDrugRegister : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ControlledDrugReconciliations",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    PeriodStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PeriodEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    OpeningBalance = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ExpectedClosingBalance = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CountedClosingBalance = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    CountedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    WitnessUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_ControlledDrugReconciliations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControlledDrugReconciliations_AppUsers_CountedByUserId",
                        column: x => x.CountedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugReconciliations_AppUsers_WitnessUserId",
                        column: x => x.WitnessUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugReconciliations_MedicationConcepts_Medication~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugReconciliations_MedicationProducts_Medication~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugReconciliations_PharmacyLocations_PharmacyLoc~",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugReconciliations_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ControlledDrugRegisterEntries",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    EntryType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PerformedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    WitnessUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    DispenseLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyReturnLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    InventoryTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReversesEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_ControlledDrugRegisterEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_AppUsers_PerformedByUserId",
                        column: x => x.PerformedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_AppUsers_WitnessUserId",
                        column: x => x.WitnessUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_ClinicalCatalogItems_ReasonIt~",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_ControlledDrugRegisterEntries~",
                        column: x => x.ReversesEntryId,
                        principalSchema: "pharmacy",
                        principalTable: "ControlledDrugRegisterEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_DispenseLines_DispenseLineId",
                        column: x => x.DispenseLineId,
                        principalSchema: "pharmacy",
                        principalTable: "DispenseLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_InventoryTransactions_Invento~",
                        column: x => x.InventoryTransactionId,
                        principalSchema: "inventory",
                        principalTable: "InventoryTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_MedicationConcepts_Medication~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_MedicationProducts_Medication~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_PharmacyLocations_PharmacyLoc~",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_PharmacyReturnLines_PharmacyR~",
                        column: x => x.PharmacyReturnLineId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyReturnLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugRegisterEntries_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ControlledDrugDiscrepancies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ControlledDrugReconciliationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    Variance = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    RaisedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RaisedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolutionReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Findings = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    EvidenceReference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ResolvedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EscalatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_ControlledDrugDiscrepancies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControlledDrugDiscrepancies_AppUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugDiscrepancies_AppUsers_RaisedByUserId",
                        column: x => x.RaisedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugDiscrepancies_AppUsers_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugDiscrepancies_ClinicalCatalogItems_Resolution~",
                        column: x => x.ResolutionReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugDiscrepancies_ControlledDrugReconciliations_C~",
                        column: x => x.ControlledDrugReconciliationId,
                        principalSchema: "pharmacy",
                        principalTable: "ControlledDrugReconciliations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugDiscrepancies_MedicationConcepts_MedicationCo~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDrugDiscrepancies_PharmacyLocations_PharmacyLocat~",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugDiscrepancies_ControlledDrugReconciliationId",
                schema: "pharmacy",
                table: "ControlledDrugDiscrepancies",
                column: "ControlledDrugReconciliationId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugDiscrepancies_MedicationConceptId",
                schema: "pharmacy",
                table: "ControlledDrugDiscrepancies",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugDiscrepancies_Number",
                schema: "pharmacy",
                table: "ControlledDrugDiscrepancies",
                column: "Number",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugDiscrepancies_OwnerUserId",
                schema: "pharmacy",
                table: "ControlledDrugDiscrepancies",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugDiscrepancies_PharmacyLocationId",
                schema: "pharmacy",
                table: "ControlledDrugDiscrepancies",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugDiscrepancies_RaisedByUserId",
                schema: "pharmacy",
                table: "ControlledDrugDiscrepancies",
                column: "RaisedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugDiscrepancies_ResolutionReasonItemId",
                schema: "pharmacy",
                table: "ControlledDrugDiscrepancies",
                column: "ResolutionReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugDiscrepancies_ResolvedByUserId",
                schema: "pharmacy",
                table: "ControlledDrugDiscrepancies",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugDiscrepancies_Status_RaisedAt",
                schema: "pharmacy",
                table: "ControlledDrugDiscrepancies",
                columns: new[] { "Status", "RaisedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugReconciliations_CountedByUserId",
                schema: "pharmacy",
                table: "ControlledDrugReconciliations",
                column: "CountedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugReconciliations_MedicationConceptId",
                schema: "pharmacy",
                table: "ControlledDrugReconciliations",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugReconciliations_MedicationProductId",
                schema: "pharmacy",
                table: "ControlledDrugReconciliations",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugReconciliations_Number",
                schema: "pharmacy",
                table: "ControlledDrugReconciliations",
                column: "Number",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugReconciliations_PharmacyLocationId_Medication~",
                schema: "pharmacy",
                table: "ControlledDrugReconciliations",
                columns: new[] { "PharmacyLocationId", "MedicationProductId", "PeriodEnd" });

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugReconciliations_Status",
                schema: "pharmacy",
                table: "ControlledDrugReconciliations",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugReconciliations_StockLotId",
                schema: "pharmacy",
                table: "ControlledDrugReconciliations",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugReconciliations_WitnessUserId",
                schema: "pharmacy",
                table: "ControlledDrugReconciliations",
                column: "WitnessUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_DispenseLineId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "DispenseLineId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_InventoryTransactionId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "InventoryTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_MedicationConceptId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_MedicationProductId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_PatientId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_PerformedByUserId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "PerformedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_PharmacyLocationId_Medication~",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                columns: new[] { "PharmacyLocationId", "MedicationProductId", "StockLotId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_PharmacyOrderId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "PharmacyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_PharmacyReturnLineId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "PharmacyReturnLineId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_ReasonItemId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_ReversesEntryId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "ReversesEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_StockLotId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_WitnessUserId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "WitnessUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ControlledDrugDiscrepancies",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "ControlledDrugRegisterEntries",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "ControlledDrugReconciliations",
                schema: "pharmacy");
        }
    }
}
