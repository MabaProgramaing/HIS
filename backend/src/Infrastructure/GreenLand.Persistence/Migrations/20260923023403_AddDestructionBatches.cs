using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDestructionBatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CertificateAttachmentId",
                schema: "pharmacy",
                table: "ControlledDestructions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DestructionBatches",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Method = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedOn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorisedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AuthorisedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    WitnessUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DestroyedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DestroyedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CertificateAttachmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    CertificateReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_DestructionBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DestructionBatches_AppUsers_AuthorisedByUserId",
                        column: x => x.AuthorisedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatches_AppUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatches_AppUsers_DestroyedByUserId",
                        column: x => x.DestroyedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatches_AppUsers_WitnessUserId",
                        column: x => x.WitnessUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatches_PharmacyAttachments_CertificateAttachmen~",
                        column: x => x.CertificateAttachmentId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyAttachments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatches_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DestructionBatchLines",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DestructionBatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    InventoryTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                    DisposalRequestId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_DestructionBatchLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DestructionBatchLines_ClinicalCatalogItems_ReasonItemId",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatchLines_DestructionBatches_DestructionBatchId",
                        column: x => x.DestructionBatchId,
                        principalSchema: "pharmacy",
                        principalTable: "DestructionBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DestructionBatchLines_DisposalRequests_DisposalRequestId",
                        column: x => x.DisposalRequestId,
                        principalSchema: "inventory",
                        principalTable: "DisposalRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatchLines_InventoryTransactions_InventoryTransa~",
                        column: x => x.InventoryTransactionId,
                        principalSchema: "inventory",
                        principalTable: "InventoryTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatchLines_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatchLines_MedicationProducts_MedicationProductId",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatchLines_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DestructionBatchLines_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatches_AuthorisedByUserId",
                schema: "pharmacy",
                table: "DestructionBatches",
                column: "AuthorisedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatches_CertificateAttachmentId",
                schema: "pharmacy",
                table: "DestructionBatches",
                column: "CertificateAttachmentId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatches_CreatedByUserId",
                schema: "pharmacy",
                table: "DestructionBatches",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatches_DestroyedAt",
                schema: "pharmacy",
                table: "DestructionBatches",
                column: "DestroyedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatches_DestroyedByUserId",
                schema: "pharmacy",
                table: "DestructionBatches",
                column: "DestroyedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatches_Number",
                schema: "pharmacy",
                table: "DestructionBatches",
                column: "Number",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatches_PharmacyLocationId_Status",
                schema: "pharmacy",
                table: "DestructionBatches",
                columns: new[] { "PharmacyLocationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatches_WitnessUserId",
                schema: "pharmacy",
                table: "DestructionBatches",
                column: "WitnessUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatchLines_DestructionBatchId_MedicationProductId",
                schema: "pharmacy",
                table: "DestructionBatchLines",
                columns: new[] { "DestructionBatchId", "MedicationProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatchLines_DisposalRequestId",
                schema: "pharmacy",
                table: "DestructionBatchLines",
                column: "DisposalRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatchLines_InventoryItemId",
                schema: "pharmacy",
                table: "DestructionBatchLines",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatchLines_InventoryTransactionId",
                schema: "pharmacy",
                table: "DestructionBatchLines",
                column: "InventoryTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatchLines_MedicationProductId",
                schema: "pharmacy",
                table: "DestructionBatchLines",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatchLines_Reason",
                schema: "pharmacy",
                table: "DestructionBatchLines",
                column: "Reason");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatchLines_ReasonItemId",
                schema: "pharmacy",
                table: "DestructionBatchLines",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatchLines_StockLotId",
                schema: "pharmacy",
                table: "DestructionBatchLines",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_DestructionBatchLines_WarehouseId",
                schema: "pharmacy",
                table: "DestructionBatchLines",
                column: "WarehouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DestructionBatchLines",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "DestructionBatches",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "CertificateAttachmentId",
                schema: "pharmacy",
                table: "ControlledDestructions");
        }
    }
}
