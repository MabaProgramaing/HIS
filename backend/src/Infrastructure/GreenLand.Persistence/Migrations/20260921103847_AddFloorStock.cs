using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFloorStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FloorStockLists",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WardId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DestinationWarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    DestinationLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResponsibleNurseManagerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Method = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ConsumptionWindowDays = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_FloorStockLists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FloorStockLists_AppUsers_ResponsibleNurseManagerUserId",
                        column: x => x.ResponsibleNurseManagerUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockLists_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockLists_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "emr",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockLists_WarehouseLocations_DestinationLocationId",
                        column: x => x.DestinationLocationId,
                        principalSchema: "inventory",
                        principalTable: "WarehouseLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockLists_Warehouses_DestinationWarehouseId",
                        column: x => x.DestinationWarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FloorStockListLines",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FloorStockListId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    MaxQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_FloorStockListLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FloorStockListLines_FloorStockLists_FloorStockListId",
                        column: x => x.FloorStockListId,
                        principalSchema: "pharmacy",
                        principalTable: "FloorStockLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FloorStockListLines_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockListLines_MedicationProducts_MedicationProductId",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FloorStockReplenishments",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FloorStockListId = table.Column<Guid>(type: "uuid", nullable: false),
                    WardId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockTransferId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockTransferNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Method = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RequiresWitness = table.Column<bool>(type: "boolean", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReceivedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    WitnessUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_FloorStockReplenishments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishments_AppUsers_ReceivedByUserId",
                        column: x => x.ReceivedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishments_AppUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishments_AppUsers_WitnessUserId",
                        column: x => x.WitnessUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishments_FloorStockLists_FloorStockListId",
                        column: x => x.FloorStockListId,
                        principalSchema: "pharmacy",
                        principalTable: "FloorStockLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishments_PharmacyLocations_PharmacyLocation~",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishments_StockTransfers_StockTransferId",
                        column: x => x.StockTransferId,
                        principalSchema: "inventory",
                        principalTable: "StockTransfers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishments_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "emr",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FloorStockReplenishmentLines",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FloorStockReplenishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    OnHandQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ParQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    MaxQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ConsumedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    RequestedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_FloorStockReplenishmentLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishmentLines_FloorStockReplenishments_Floor~",
                        column: x => x.FloorStockReplenishmentId,
                        principalSchema: "pharmacy",
                        principalTable: "FloorStockReplenishments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishmentLines_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishmentLines_MedicationProducts_MedicationP~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FloorStockReplenishmentLines_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockListLines_FloorStockListId_MedicationProductId",
                schema: "pharmacy",
                table: "FloorStockListLines",
                columns: new[] { "FloorStockListId", "MedicationProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockListLines_InventoryItemId",
                schema: "pharmacy",
                table: "FloorStockListLines",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockListLines_MedicationProductId",
                schema: "pharmacy",
                table: "FloorStockListLines",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockLists_DestinationLocationId",
                schema: "pharmacy",
                table: "FloorStockLists",
                column: "DestinationLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockLists_DestinationWarehouseId",
                schema: "pharmacy",
                table: "FloorStockLists",
                column: "DestinationWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockLists_PharmacyLocationId",
                schema: "pharmacy",
                table: "FloorStockLists",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockLists_ResponsibleNurseManagerUserId",
                schema: "pharmacy",
                table: "FloorStockLists",
                column: "ResponsibleNurseManagerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockLists_WardId",
                schema: "pharmacy",
                table: "FloorStockLists",
                column: "WardId",
                unique: true,
                filter: "\"IsDeleted\" = false AND \"IsActive\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishmentLines_FloorStockReplenishmentId",
                schema: "pharmacy",
                table: "FloorStockReplenishmentLines",
                column: "FloorStockReplenishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishmentLines_InventoryItemId",
                schema: "pharmacy",
                table: "FloorStockReplenishmentLines",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishmentLines_MedicationProductId",
                schema: "pharmacy",
                table: "FloorStockReplenishmentLines",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishmentLines_StockLotId",
                schema: "pharmacy",
                table: "FloorStockReplenishmentLines",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishments_FloorStockListId",
                schema: "pharmacy",
                table: "FloorStockReplenishments",
                column: "FloorStockListId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishments_PharmacyLocationId",
                schema: "pharmacy",
                table: "FloorStockReplenishments",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishments_ReceivedByUserId",
                schema: "pharmacy",
                table: "FloorStockReplenishments",
                column: "ReceivedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishments_RequestedByUserId",
                schema: "pharmacy",
                table: "FloorStockReplenishments",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishments_StockTransferId",
                schema: "pharmacy",
                table: "FloorStockReplenishments",
                column: "StockTransferId");

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishments_WardId_Status",
                schema: "pharmacy",
                table: "FloorStockReplenishments",
                columns: new[] { "WardId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_FloorStockReplenishments_WitnessUserId",
                schema: "pharmacy",
                table: "FloorStockReplenishments",
                column: "WitnessUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FloorStockListLines",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "FloorStockReplenishmentLines",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "FloorStockReplenishments",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "FloorStockLists",
                schema: "pharmacy");
        }
    }
}
