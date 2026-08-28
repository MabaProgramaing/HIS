using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyDispensingPipeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PharmacyOrders",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationDisplay = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    DoseDisplay = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DoseValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    DoseUnitItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Route = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    FrequencyDisplay = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    OrderVersion = table.Column<int>(type: "integer", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RequestedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    DispensedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Instructions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_PharmacyOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyOrders_ClinicalCatalogItems_DoseUnitItemId",
                        column: x => x.DoseUnitItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyOrders_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyOrders_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyOrders_MedicationOrders_MedicationOrderId",
                        column: x => x.MedicationOrderId,
                        principalSchema: "emr",
                        principalTable: "MedicationOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyOrders_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyOrders_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Dispenses",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DispensedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CheckedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    FinalizedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    StockCommitError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ReversalOfDispenseId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_Dispenses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Dispenses_AppUsers_CheckedByUserId",
                        column: x => x.CheckedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dispenses_AppUsers_DispensedByUserId",
                        column: x => x.DispensedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dispenses_Dispenses_ReversalOfDispenseId",
                        column: x => x.ReversalOfDispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dispenses_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dispenses_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dispenses_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dispenses_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyVerifications",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderVersion = table.Column<int>(type: "integer", nullable: false),
                    PharmacistUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Outcome = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    DecisionSupportDegraded = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_PharmacyVerifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyVerifications_AppUsers_PharmacistUserId",
                        column: x => x.PharmacistUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyVerifications_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PrescriberClarifications",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderVersion = table.Column<int>(type: "integer", nullable: false),
                    IssueType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Question = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    RaisedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RaisedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PrescriberUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Response = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RespondedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    RespondedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PrescriberClarifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrescriberClarifications_AppUsers_PrescriberUserId",
                        column: x => x.PrescriberUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrescriberClarifications_AppUsers_RaisedByUserId",
                        column: x => x.RaisedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrescriberClarifications_AppUsers_RespondedByUserId",
                        column: x => x.RespondedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrescriberClarifications_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DispenseLines",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    InventoryTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                    StockSourceKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsLotOverride = table.Column<bool>(type: "boolean", nullable: false),
                    LotOverrideReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_DispenseLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DispenseLines_ClinicalCatalogItems_LotOverrideReasonItemId",
                        column: x => x.LotOverrideReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseLines_Dispenses_DispenseId",
                        column: x => x.DispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DispenseLines_InventoryTransactions_InventoryTransactionId",
                        column: x => x.InventoryTransactionId,
                        principalSchema: "inventory",
                        principalTable: "InventoryTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseLines_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseLines_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseLines_MedicationProducts_MedicationProductId",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseLines_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VerificationIssues",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyVerificationId = table.Column<Guid>(type: "uuid", nullable: false),
                    IssueType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Severity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Detail = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RelatedMedicationConceptId = table.Column<Guid>(type: "uuid", nullable: true),
                    RuleSource = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RuleVersion = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsOverridden = table.Column<bool>(type: "boolean", nullable: false),
                    OverrideReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    OverrideNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    OverriddenByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    OverriddenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_VerificationIssues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VerificationIssues_AppUsers_OverriddenByUserId",
                        column: x => x.OverriddenByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VerificationIssues_ClinicalCatalogItems_OverrideReasonItemId",
                        column: x => x.OverrideReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VerificationIssues_MedicationConcepts_RelatedMedicationConc~",
                        column: x => x.RelatedMedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VerificationIssues_PharmacyVerifications_PharmacyVerificati~",
                        column: x => x.PharmacyVerificationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyVerifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_DispenseId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "DispenseId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_InventoryItemId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_InventoryTransactionId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "InventoryTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_LotOverrideReasonItemId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "LotOverrideReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_MedicationConceptId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_MedicationProductId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_StockLotId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_StockSourceKey",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "StockSourceKey",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_CheckedByUserId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "CheckedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_DispensedByUserId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "DispensedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_EncounterId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_Number",
                schema: "pharmacy",
                table: "Dispenses",
                column: "Number",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_PatientId_Status",
                schema: "pharmacy",
                table: "Dispenses",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_PharmacyLocationId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_PharmacyOrderId_Status",
                schema: "pharmacy",
                table: "Dispenses",
                columns: new[] { "PharmacyOrderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_ReversalOfDispenseId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "ReversalOfDispenseId");

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_Status",
                schema: "pharmacy",
                table: "Dispenses",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_DoseUnitItemId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "DoseUnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_EncounterId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_MedicationConceptId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_MedicationOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "MedicationOrderId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_PatientId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_PharmacyLocationId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_Status_Priority",
                schema: "pharmacy",
                table: "PharmacyOrders",
                columns: new[] { "Status", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyVerifications_PharmacistUserId",
                schema: "pharmacy",
                table: "PharmacyVerifications",
                column: "PharmacistUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyVerifications_PharmacyOrderId_OrderVersion",
                schema: "pharmacy",
                table: "PharmacyVerifications",
                columns: new[] { "PharmacyOrderId", "OrderVersion" });

            migrationBuilder.CreateIndex(
                name: "IX_PrescriberClarifications_PharmacyOrderId_Status",
                schema: "pharmacy",
                table: "PrescriberClarifications",
                columns: new[] { "PharmacyOrderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PrescriberClarifications_PrescriberUserId",
                schema: "pharmacy",
                table: "PrescriberClarifications",
                column: "PrescriberUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PrescriberClarifications_RaisedByUserId",
                schema: "pharmacy",
                table: "PrescriberClarifications",
                column: "RaisedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PrescriberClarifications_RespondedByUserId",
                schema: "pharmacy",
                table: "PrescriberClarifications",
                column: "RespondedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PrescriberClarifications_Status_RaisedAt",
                schema: "pharmacy",
                table: "PrescriberClarifications",
                columns: new[] { "Status", "RaisedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_VerificationIssues_OverriddenByUserId",
                schema: "pharmacy",
                table: "VerificationIssues",
                column: "OverriddenByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_VerificationIssues_OverrideReasonItemId",
                schema: "pharmacy",
                table: "VerificationIssues",
                column: "OverrideReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_VerificationIssues_PharmacyVerificationId",
                schema: "pharmacy",
                table: "VerificationIssues",
                column: "PharmacyVerificationId");

            migrationBuilder.CreateIndex(
                name: "IX_VerificationIssues_RelatedMedicationConceptId",
                schema: "pharmacy",
                table: "VerificationIssues",
                column: "RelatedMedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_VerificationIssues_Severity_IsOverridden",
                schema: "pharmacy",
                table: "VerificationIssues",
                columns: new[] { "Severity", "IsOverridden" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DispenseLines",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PrescriberClarifications",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "VerificationIssues",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "Dispenses",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyVerifications",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyOrders",
                schema: "pharmacy");
        }
    }
}
