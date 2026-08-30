using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupplierContracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Standing",
                schema: "inventory",
                table: "Suppliers",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<DateOnly>(
                name: "StandingEffectiveFrom",
                schema: "inventory",
                table: "Suppliers",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StandingReason",
                schema: "inventory",
                table: "Suppliers",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ContractPrice",
                schema: "inventory",
                table: "PurchaseOrderLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasPriceVariance",
                schema: "inventory",
                table: "PurchaseOrderLines",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceVariancePercent",
                schema: "inventory",
                table: "PurchaseOrderLines",
                type: "numeric(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PurchaseOrderId1",
                schema: "inventory",
                table: "PurchaseOrderLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupplierContractId",
                schema: "inventory",
                table: "PurchaseOrderLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SupplierContracts",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ContractNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PaymentTerms = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    DeliveryTerms = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    FacilityWarehouseId = table.Column<Guid>(type: "uuid", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    TerminationReason = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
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
                    table.PrimaryKey("PK_SupplierContracts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierContracts_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "inventory",
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierContracts_Warehouses_FacilityWarehouseId",
                        column: x => x.FacilityWarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierContractLines",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierContractId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContractPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    MinimumOrderQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    SubstituteItemId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_SupplierContractLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierContractLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierContractLines_Items_SubstituteItemId",
                        column: x => x.SubstituteItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierContractLines_SupplierContracts_SupplierContractId",
                        column: x => x.SupplierContractId,
                        principalSchema: "inventory",
                        principalTable: "SupplierContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierContractVolumeBreaks",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierContractLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    MinimumQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_SupplierContractVolumeBreaks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierContractVolumeBreaks_SupplierContractLines_Supplier~",
                        column: x => x.SupplierContractLineId,
                        principalSchema: "inventory",
                        principalTable: "SupplierContractLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderLines_PurchaseOrderId1",
                schema: "inventory",
                table: "PurchaseOrderLines",
                column: "PurchaseOrderId1");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderLines_SupplierContractId",
                schema: "inventory",
                table: "PurchaseOrderLines",
                column: "SupplierContractId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContractLines_ItemId",
                schema: "inventory",
                table: "SupplierContractLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContractLines_SubstituteItemId",
                schema: "inventory",
                table: "SupplierContractLines",
                column: "SubstituteItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContractLines_SupplierContractId_ItemId_EffectiveFr~",
                schema: "inventory",
                table: "SupplierContractLines",
                columns: new[] { "SupplierContractId", "ItemId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContracts_ContractNumber",
                schema: "inventory",
                table: "SupplierContracts",
                column: "ContractNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContracts_FacilityWarehouseId",
                schema: "inventory",
                table: "SupplierContracts",
                column: "FacilityWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContracts_SupplierId_Status",
                schema: "inventory",
                table: "SupplierContracts",
                columns: new[] { "SupplierId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierContractVolumeBreaks_SupplierContractLineId_Minimum~",
                schema: "inventory",
                table: "SupplierContractVolumeBreaks",
                columns: new[] { "SupplierContractLineId", "MinimumQuantity" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrderLines_PurchaseOrders_PurchaseOrderId1",
                schema: "inventory",
                table: "PurchaseOrderLines",
                column: "PurchaseOrderId1",
                principalSchema: "inventory",
                principalTable: "PurchaseOrders",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrderLines_SupplierContracts_SupplierContractId",
                schema: "inventory",
                table: "PurchaseOrderLines",
                column: "SupplierContractId",
                principalSchema: "inventory",
                principalTable: "SupplierContracts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrderLines_PurchaseOrders_PurchaseOrderId1",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrderLines_SupplierContracts_SupplierContractId",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropTable(
                name: "SupplierContractVolumeBreaks",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "SupplierContractLines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "SupplierContracts",
                schema: "inventory");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrderLines_PurchaseOrderId1",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrderLines_SupplierContractId",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropColumn(
                name: "Standing",
                schema: "inventory",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "StandingEffectiveFrom",
                schema: "inventory",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "StandingReason",
                schema: "inventory",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "ContractPrice",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropColumn(
                name: "HasPriceVariance",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropColumn(
                name: "PriceVariancePercent",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropColumn(
                name: "PurchaseOrderId1",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropColumn(
                name: "SupplierContractId",
                schema: "inventory",
                table: "PurchaseOrderLines");
        }
    }
}
