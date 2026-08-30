using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGoodsReceiptReceivingDepth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ColdChainIntact",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryNoteNumber",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceReference",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PackageCondition",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Intact");

            migrationBuilder.AddColumn<string>(
                name: "PackageConditionNote",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReceivedByUserId",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReceivingLocationId",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RecordedTemperatureCelsius",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "numeric(9,2)",
                precision: 9,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WarehouseId",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "CountryOfOrigin",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpiryDate",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LocationId",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LotNumber",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ManufacturerId",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ManufacturingDate",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceivedIntoStatus",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Available");

            migrationBuilder.AddColumn<Guid>(
                name: "StockLotId",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "uuid",
                nullable: true);

            // Receipts predating this migration have no warehouse of their own: adopt the one from
            // their purchase order, which is where CreateGoodsReceiptCommandHandler posted their
            // ledger entries. Their stock was posted as Available under the old rules, so the
            // "Available" default above is what actually describes those historical lines -- the
            // received-not-available rule applies only to receipts booked from now on.
            migrationBuilder.Sql("""
                UPDATE inventory."GoodsReceipts" AS g
                SET "WarehouseId" = p."WarehouseId"
                FROM inventory."PurchaseOrders" AS p
                WHERE p."Id" = g."PurchaseOrderId";
                """);

            migrationBuilder.CreateTable(
                name: "ReceiptDiscrepancies",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ExpectedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    ActualQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    DamagedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    RecordedTemperatureCelsius = table.Column<decimal>(type: "numeric(9,2)", precision: 9, scale: 2, nullable: true),
                    Description = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    Resolution = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ResolutionNote = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    ResolvedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_ReceiptDiscrepancies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReceiptDiscrepancies_GoodsReceiptLines_GoodsReceiptLineId",
                        column: x => x.GoodsReceiptLineId,
                        principalSchema: "inventory",
                        principalTable: "GoodsReceiptLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReceiptDiscrepancies_GoodsReceipts_GoodsReceiptId",
                        column: x => x.GoodsReceiptId,
                        principalSchema: "inventory",
                        principalTable: "GoodsReceipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_ReceivingLocationId",
                schema: "inventory",
                table: "GoodsReceipts",
                column: "ReceivingLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_Status",
                schema: "inventory",
                table: "GoodsReceipts",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_WarehouseId",
                schema: "inventory",
                table: "GoodsReceipts",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLines_LocationId",
                schema: "inventory",
                table: "GoodsReceiptLines",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLines_ManufacturerId",
                schema: "inventory",
                table: "GoodsReceiptLines",
                column: "ManufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLines_StockLotId",
                schema: "inventory",
                table: "GoodsReceiptLines",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_ReceiptDiscrepancies_GoodsReceiptId",
                schema: "inventory",
                table: "ReceiptDiscrepancies",
                column: "GoodsReceiptId");

            migrationBuilder.CreateIndex(
                name: "IX_ReceiptDiscrepancies_GoodsReceiptLineId",
                schema: "inventory",
                table: "ReceiptDiscrepancies",
                column: "GoodsReceiptLineId");

            migrationBuilder.CreateIndex(
                name: "IX_ReceiptDiscrepancies_Resolution",
                schema: "inventory",
                table: "ReceiptDiscrepancies",
                column: "Resolution");

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceiptLines_Manufacturers_ManufacturerId",
                schema: "inventory",
                table: "GoodsReceiptLines",
                column: "ManufacturerId",
                principalSchema: "inventory",
                principalTable: "Manufacturers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceiptLines_StockLots_StockLotId",
                schema: "inventory",
                table: "GoodsReceiptLines",
                column: "StockLotId",
                principalSchema: "inventory",
                principalTable: "StockLots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceiptLines_WarehouseLocations_LocationId",
                schema: "inventory",
                table: "GoodsReceiptLines",
                column: "LocationId",
                principalSchema: "inventory",
                principalTable: "WarehouseLocations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceipts_WarehouseLocations_ReceivingLocationId",
                schema: "inventory",
                table: "GoodsReceipts",
                column: "ReceivingLocationId",
                principalSchema: "inventory",
                principalTable: "WarehouseLocations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceipts_Warehouses_WarehouseId",
                schema: "inventory",
                table: "GoodsReceipts",
                column: "WarehouseId",
                principalSchema: "inventory",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceiptLines_Manufacturers_ManufacturerId",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceiptLines_StockLots_StockLotId",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceiptLines_WarehouseLocations_LocationId",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceipts_WarehouseLocations_ReceivingLocationId",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceipts_Warehouses_WarehouseId",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropTable(
                name: "ReceiptDiscrepancies",
                schema: "inventory");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceipts_ReceivingLocationId",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceipts_Status",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceipts_WarehouseId",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptLines_LocationId",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptLines_ManufacturerId",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceiptLines_StockLotId",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "ColdChainIntact",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "DeliveryNoteNumber",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "InvoiceReference",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "Notes",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "PackageCondition",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "PackageConditionNote",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "ReceivedByUserId",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "ReceivingLocationId",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "RecordedTemperatureCelsius",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "CountryOfOrigin",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "ExpiryDate",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "LocationId",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "LotNumber",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "ManufacturerId",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "ManufacturingDate",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "ReceivedIntoStatus",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "StockLotId",
                schema: "inventory",
                table: "GoodsReceiptLines");
        }
    }
}
