using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddConsignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ConsignmentAgreementId",
                schema: "inventory",
                table: "StockLots",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ConsignmentAgreements",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Model = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ExternalReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    SettlementDays = table.Column<int>(type: "integer", nullable: true),
                    Notes = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    ActivatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TerminatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TerminationReason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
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
                    table.PrimaryKey("PK_ConsignmentAgreements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConsignmentAgreements_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "inventory",
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConsignmentAgreements_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConsignmentAgreementLines",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConsignmentAgreementId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TargetQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    ReorderPoint = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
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
                    table.PrimaryKey("PK_ConsignmentAgreementLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConsignmentAgreementLines_ConsignmentAgreements_Consignment~",
                        column: x => x.ConsignmentAgreementId,
                        principalSchema: "inventory",
                        principalTable: "ConsignmentAgreements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConsignmentAgreementLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConsignmentConsumptions",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConsignmentAgreementId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    SourceTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ConsumedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SupplierInvoiceReference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    SettledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DisputeReason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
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
                    table.PrimaryKey("PK_ConsignmentConsumptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConsignmentConsumptions_ConsignmentAgreements_ConsignmentAg~",
                        column: x => x.ConsignmentAgreementId,
                        principalSchema: "inventory",
                        principalTable: "ConsignmentAgreements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConsignmentConsumptions_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConsignmentConsumptions_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConsignmentConsumptions_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockLots_ConsignmentAgreementId",
                schema: "inventory",
                table: "StockLots",
                column: "ConsignmentAgreementId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentAgreementLines_ConsignmentAgreementId_ItemId",
                schema: "inventory",
                table: "ConsignmentAgreementLines",
                columns: new[] { "ConsignmentAgreementId", "ItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentAgreementLines_ItemId",
                schema: "inventory",
                table: "ConsignmentAgreementLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentAgreements_Number",
                schema: "inventory",
                table: "ConsignmentAgreements",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentAgreements_Status",
                schema: "inventory",
                table: "ConsignmentAgreements",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentAgreements_SupplierId_WarehouseId",
                schema: "inventory",
                table: "ConsignmentAgreements",
                columns: new[] { "SupplierId", "WarehouseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentAgreements_WarehouseId",
                schema: "inventory",
                table: "ConsignmentAgreements",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentConsumptions_ConsignmentAgreementId",
                schema: "inventory",
                table: "ConsignmentConsumptions",
                column: "ConsignmentAgreementId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentConsumptions_ItemId",
                schema: "inventory",
                table: "ConsignmentConsumptions",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentConsumptions_Status",
                schema: "inventory",
                table: "ConsignmentConsumptions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentConsumptions_StockLotId",
                schema: "inventory",
                table: "ConsignmentConsumptions",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsignmentConsumptions_WarehouseId",
                schema: "inventory",
                table: "ConsignmentConsumptions",
                column: "WarehouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConsignmentAgreementLines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "ConsignmentConsumptions",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "ConsignmentAgreements",
                schema: "inventory");

            migrationBuilder.DropIndex(
                name: "IX_StockLots_ConsignmentAgreementId",
                schema: "inventory",
                table: "StockLots");

            migrationBuilder.DropColumn(
                name: "ConsignmentAgreementId",
                schema: "inventory",
                table: "StockLots");
        }
    }
}
