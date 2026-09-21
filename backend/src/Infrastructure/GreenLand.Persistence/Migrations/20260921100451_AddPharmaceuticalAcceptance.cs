using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmaceuticalAcceptance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PharmaceuticalAcceptancePolicies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    Scope = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RequireColdChainEvidence = table.Column<bool>(type: "boolean", nullable: false),
                    RequireCertificateOfAnalysis = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_PharmaceuticalAcceptancePolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptancePolicies_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PharmaceuticalAcceptances",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceivedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ExpectedManufacturerId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReceivedManufacturerId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequiresColdChainEvidence = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresCertificateOfAnalysis = table.Column<bool>(type: "boolean", nullable: false),
                    Outcome = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ManufacturerApproved = table.Column<bool>(type: "boolean", nullable: false),
                    ColdChainEvidenceSeen = table.Column<bool>(type: "boolean", nullable: false),
                    CertificateOfAnalysisSeen = table.Column<bool>(type: "boolean", nullable: false),
                    LotAndExpiryLegible = table.Column<bool>(type: "boolean", nullable: false),
                    RejectionReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Comments = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    QuarantineTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_PharmaceuticalAcceptances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_AppUsers_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_ClinicalCatalogItems_RejectionRea~",
                        column: x => x.RejectionReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_GoodsReceiptLines_GoodsReceiptLin~",
                        column: x => x.GoodsReceiptLineId,
                        principalSchema: "inventory",
                        principalTable: "GoodsReceiptLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_GoodsReceipts_GoodsReceiptId",
                        column: x => x.GoodsReceiptId,
                        principalSchema: "inventory",
                        principalTable: "GoodsReceipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_Manufacturers_ExpectedManufacture~",
                        column: x => x.ExpectedManufacturerId,
                        principalSchema: "inventory",
                        principalTable: "Manufacturers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_Manufacturers_ReceivedManufacture~",
                        column: x => x.ReceivedManufacturerId,
                        principalSchema: "inventory",
                        principalTable: "Manufacturers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_MedicationConcepts_MedicationConc~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_MedicationProducts_MedicationProd~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmaceuticalAcceptances_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptancePolicies_FacilityId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptancePolicies",
                column: "FacilityId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_DecidedByUserId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_ExpectedManufacturerId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "ExpectedManufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_GoodsReceiptId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "GoodsReceiptId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_GoodsReceiptLineId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "GoodsReceiptLineId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_InventoryItemId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_MedicationConceptId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_MedicationProductId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_Outcome_WarehouseId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                columns: new[] { "Outcome", "WarehouseId" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_ReceivedManufacturerId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "ReceivedManufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_RejectionReasonItemId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "RejectionReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_StockLotId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmaceuticalAcceptances_WarehouseId",
                schema: "pharmacy",
                table: "PharmaceuticalAcceptances",
                column: "WarehouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PharmaceuticalAcceptancePolicies",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmaceuticalAcceptances",
                schema: "pharmacy");
        }
    }
}
