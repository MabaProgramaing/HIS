using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLandedCost : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LandedCostPerUnit",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "LandedCostAllocations",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AllocationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    PostedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_LandedCostAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LandedCostAllocations_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalSchema: "billing",
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LandedCostCharges",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LandedCostAllocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ChargeType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Treatment = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AllocationBasis = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Payee = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxRate = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    IsTaxRecoverable = table.Column<bool>(type: "boolean", nullable: false),
                    ExpenseAccountId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_LandedCostCharges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LandedCostCharges_Accounts_ExpenseAccountId",
                        column: x => x.ExpenseAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostCharges_BillingSuppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "billing",
                        principalTable: "BillingSuppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostCharges_LandedCostAllocations_LandedCostAllocatio~",
                        column: x => x.LandedCostAllocationId,
                        principalSchema: "billing",
                        principalTable: "LandedCostAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostCharges_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalSchema: "billing",
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LandedCostReceiptLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LandedCostAllocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitCost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    WeightKg = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    VolumeCubicMetres = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    CustomFactor = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AllocatedAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CapitalizedAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_LandedCostReceiptLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_GoodsReceiptLines_GoodsReceiptLineId",
                        column: x => x.GoodsReceiptLineId,
                        principalSchema: "inventory",
                        principalTable: "GoodsReceiptLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_GoodsReceipts_GoodsReceiptId",
                        column: x => x.GoodsReceiptId,
                        principalSchema: "inventory",
                        principalTable: "GoodsReceipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_LandedCostAllocations_LandedCostAllo~",
                        column: x => x.LandedCostAllocationId,
                        principalSchema: "billing",
                        principalTable: "LandedCostAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCostLayers_GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers",
                column: "GoodsReceiptLineId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostAllocations_JournalEntryId",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostAllocations_Number",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostAllocations_Status_AllocationDate",
                schema: "billing",
                table: "LandedCostAllocations",
                columns: new[] { "Status", "AllocationDate" });

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostCharges_ExpenseAccountId",
                schema: "billing",
                table: "LandedCostCharges",
                column: "ExpenseAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostCharges_LandedCostAllocationId_LineNumber",
                schema: "billing",
                table: "LandedCostCharges",
                columns: new[] { "LandedCostAllocationId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostCharges_SupplierId",
                schema: "billing",
                table: "LandedCostCharges",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostCharges_TaxCodeId",
                schema: "billing",
                table: "LandedCostCharges",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_GoodsReceiptId",
                schema: "billing",
                table: "LandedCostReceiptLines",
                column: "GoodsReceiptId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_GoodsReceiptLineId",
                schema: "billing",
                table: "LandedCostReceiptLines",
                column: "GoodsReceiptLineId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_ItemId",
                schema: "billing",
                table: "LandedCostReceiptLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_LandedCostAllocationId_GoodsReceiptL~",
                schema: "billing",
                table: "LandedCostReceiptLines",
                columns: new[] { "LandedCostAllocationId", "GoodsReceiptLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_WarehouseId",
                schema: "billing",
                table: "LandedCostReceiptLines",
                column: "WarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryCostLayers_GoodsReceiptLines_GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers",
                column: "GoodsReceiptLineId",
                principalSchema: "inventory",
                principalTable: "GoodsReceiptLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InventoryCostLayers_GoodsReceiptLines_GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers");

            migrationBuilder.DropTable(
                name: "LandedCostCharges",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "LandedCostReceiptLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "LandedCostAllocations",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_InventoryCostLayers_GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers");

            migrationBuilder.DropColumn(
                name: "GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers");

            migrationBuilder.DropColumn(
                name: "LandedCostPerUnit",
                schema: "inventory",
                table: "GoodsReceiptLines");
        }
    }
}
