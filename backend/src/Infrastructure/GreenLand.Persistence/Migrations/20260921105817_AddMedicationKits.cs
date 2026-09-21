using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMedicationKits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MedicationKitTemplates",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpiryWarningDays = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_MedicationKitTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationKitTemplates_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicationKits",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    KitTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    WardId = table.Column<Guid>(type: "uuid", nullable: true),
                    LocationNote = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SealNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    SealedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SealedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CycleCount = table.Column<int>(type: "integer", nullable: false),
                    EarliestComponentExpiry = table.Column<DateOnly>(type: "date", nullable: true),
                    SealBrokenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SealBrokenByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProcedureReference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    UseReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReconciledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReconciledByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReconciliationWitnessUserId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_MedicationKits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationKits_AppUsers_ReconciledByUserId",
                        column: x => x.ReconciledByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKits_AppUsers_ReconciliationWitnessUserId",
                        column: x => x.ReconciliationWitnessUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKits_AppUsers_SealBrokenByUserId",
                        column: x => x.SealBrokenByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKits_AppUsers_SealedByUserId",
                        column: x => x.SealedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKits_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKits_MedicationKitTemplates_KitTemplateId",
                        column: x => x.KitTemplateId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationKitTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKits_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKits_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKits_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "emr",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicationKitTemplateLines",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    KitTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    RequiresWitness = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_MedicationKitTemplateLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationKitTemplateLines_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKitTemplateLines_MedicationKitTemplates_KitTempla~",
                        column: x => x.KitTemplateId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationKitTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MedicationKitTemplateLines_MedicationProducts_MedicationPro~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicationKitComponents",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    KitInstanceId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    InventoryTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                    UsedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ReturnedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    RequiresWitness = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_MedicationKitComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationKitComponents_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKitComponents_MedicationKits_KitInstanceId",
                        column: x => x.KitInstanceId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationKits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MedicationKitComponents_MedicationProducts_MedicationProduc~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationKitComponents_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKitComponents_InventoryItemId",
                schema: "pharmacy",
                table: "MedicationKitComponents",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKitComponents_KitInstanceId",
                schema: "pharmacy",
                table: "MedicationKitComponents",
                column: "KitInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKitComponents_MedicationProductId",
                schema: "pharmacy",
                table: "MedicationKitComponents",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKitComponents_StockLotId",
                schema: "pharmacy",
                table: "MedicationKitComponents",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_Code",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_EarliestComponentExpiry",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "EarliestComponentExpiry");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_EncounterId",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_KitTemplateId",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "KitTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_PatientId",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_PharmacyLocationId",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_ReconciledByUserId",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "ReconciledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_ReconciliationWitnessUserId",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "ReconciliationWitnessUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_SealBrokenByUserId",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "SealBrokenByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_SealedByUserId",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "SealedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_Status_WardId",
                schema: "pharmacy",
                table: "MedicationKits",
                columns: new[] { "Status", "WardId" });

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKits_WardId",
                schema: "pharmacy",
                table: "MedicationKits",
                column: "WardId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKitTemplateLines_InventoryItemId",
                schema: "pharmacy",
                table: "MedicationKitTemplateLines",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKitTemplateLines_KitTemplateId_MedicationProductId",
                schema: "pharmacy",
                table: "MedicationKitTemplateLines",
                columns: new[] { "KitTemplateId", "MedicationProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKitTemplateLines_MedicationProductId",
                schema: "pharmacy",
                table: "MedicationKitTemplateLines",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKitTemplates_Code",
                schema: "pharmacy",
                table: "MedicationKitTemplates",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationKitTemplates_PharmacyLocationId",
                schema: "pharmacy",
                table: "MedicationKitTemplates",
                column: "PharmacyLocationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MedicationKitComponents",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationKitTemplateLines",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationKits",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationKitTemplates",
                schema: "pharmacy");
        }
    }
}
