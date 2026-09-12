using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAdvanceShippingNotices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AdvanceShippingNoticeId",
                schema: "inventory",
                table: "GoodsReceipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AdvanceShippingNotices",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PurchaseOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ExpectedArrivalDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CarrierReference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    SupplierReference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AnnouncedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    GoodsReceiptId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_AdvanceShippingNotices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdvanceShippingNotices_GoodsReceipts_GoodsReceiptId",
                        column: x => x.GoodsReceiptId,
                        principalSchema: "inventory",
                        principalTable: "GoodsReceipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvanceShippingNotices_PurchaseOrders_PurchaseOrderId",
                        column: x => x.PurchaseOrderId,
                        principalSchema: "inventory",
                        principalTable: "PurchaseOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvanceShippingNotices_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "inventory",
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvanceShippingNotices_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AdvanceShippingNoticeLines",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AdvanceShippingNoticeId = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseOrderLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnnouncedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Sscc = table.Column<string>(type: "character varying(18)", maxLength: 18, nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdvanceShippingNoticeLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdvanceShippingNoticeLines_AdvanceShippingNotices_AdvanceSh~",
                        column: x => x.AdvanceShippingNoticeId,
                        principalSchema: "inventory",
                        principalTable: "AdvanceShippingNotices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AdvanceShippingNoticeLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvanceShippingNoticeLines_PurchaseOrderLines_PurchaseOrder~",
                        column: x => x.PurchaseOrderLineId,
                        principalSchema: "inventory",
                        principalTable: "PurchaseOrderLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_AdvanceShippingNoticeId",
                schema: "inventory",
                table: "GoodsReceipts",
                column: "AdvanceShippingNoticeId",
                filter: "\"AdvanceShippingNoticeId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceShippingNoticeLines_AdvanceShippingNoticeId",
                schema: "inventory",
                table: "AdvanceShippingNoticeLines",
                column: "AdvanceShippingNoticeId");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceShippingNoticeLines_ItemId",
                schema: "inventory",
                table: "AdvanceShippingNoticeLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceShippingNoticeLines_PurchaseOrderLineId",
                schema: "inventory",
                table: "AdvanceShippingNoticeLines",
                column: "PurchaseOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceShippingNoticeLines_Sscc",
                schema: "inventory",
                table: "AdvanceShippingNoticeLines",
                column: "Sscc",
                filter: "\"Sscc\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceShippingNotices_GoodsReceiptId",
                schema: "inventory",
                table: "AdvanceShippingNotices",
                column: "GoodsReceiptId");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceShippingNotices_Number",
                schema: "inventory",
                table: "AdvanceShippingNotices",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceShippingNotices_PurchaseOrderId",
                schema: "inventory",
                table: "AdvanceShippingNotices",
                column: "PurchaseOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceShippingNotices_SupplierId",
                schema: "inventory",
                table: "AdvanceShippingNotices",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceShippingNotices_WarehouseId_Status_ExpectedArrivalDa~",
                schema: "inventory",
                table: "AdvanceShippingNotices",
                columns: new[] { "WarehouseId", "Status", "ExpectedArrivalDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdvanceShippingNoticeLines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "AdvanceShippingNotices",
                schema: "inventory");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceipts_AdvanceShippingNoticeId",
                schema: "inventory",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "AdvanceShippingNoticeId",
                schema: "inventory",
                table: "GoodsReceipts");
        }
    }
}
