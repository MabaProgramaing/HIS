using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDistributionAndPicking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DepartmentRequisitions",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RequestingWarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplyingWarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    NeededByDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PatientReferenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProcedureReferenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    CostCenterReference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    DestinationLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    IssuedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReceivedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Notes = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    ClosureExplanation = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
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
                    table.PrimaryKey("PK_DepartmentRequisitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DepartmentRequisitions_WarehouseLocations_DestinationLocati~",
                        column: x => x.DestinationLocationId,
                        principalSchema: "inventory",
                        principalTable: "WarehouseLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DepartmentRequisitions_Warehouses_RequestingWarehouseId",
                        column: x => x.RequestingWarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DepartmentRequisitions_Warehouses_SupplyingWarehouseId",
                        column: x => x.SupplyingWarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DepartmentRequisitionLines",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DepartmentRequisitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    IssuedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnfulfilledQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnfulfilledReason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    Note = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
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
                    table.PrimaryKey("PK_DepartmentRequisitionLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DepartmentRequisitionLines_DepartmentRequisitions_Departmen~",
                        column: x => x.DepartmentRequisitionId,
                        principalSchema: "inventory",
                        principalTable: "DepartmentRequisitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DepartmentRequisitionLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PickLists",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DepartmentRequisitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplyingWarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AssignedPickerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Notes = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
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
                    table.PrimaryKey("PK_PickLists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PickLists_DepartmentRequisitions_DepartmentRequisitionId",
                        column: x => x.DepartmentRequisitionId,
                        principalSchema: "inventory",
                        principalTable: "DepartmentRequisitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickLists_Warehouses_SupplyingWarehouseId",
                        column: x => x.SupplyingWarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockTransfers",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SourceWarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    DestinationWarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DepartmentRequisitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DispatchedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DispatchedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReceivedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Notes = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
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
                    table.PrimaryKey("PK_StockTransfers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockTransfers_DepartmentRequisitions_DepartmentRequisition~",
                        column: x => x.DepartmentRequisitionId,
                        principalSchema: "inventory",
                        principalTable: "DepartmentRequisitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransfers_Warehouses_DestinationWarehouseId",
                        column: x => x.DestinationWarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransfers_Warehouses_SourceWarehouseId",
                        column: x => x.SourceWarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PickLines",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PickListId = table.Column<Guid>(type: "uuid", nullable: false),
                    DepartmentRequisitionLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    PickedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    SuggestedStockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    SuggestedLotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    SuggestedExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SuggestedLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    PickedStockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    PickedLotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    PickedExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PickedLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    OverrideReason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    UnavailableReason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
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
                    table.PrimaryKey("PK_PickLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PickLines_DepartmentRequisitionLines_DepartmentRequisitionL~",
                        column: x => x.DepartmentRequisitionLineId,
                        principalSchema: "inventory",
                        principalTable: "DepartmentRequisitionLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickLines_PickLists_PickListId",
                        column: x => x.PickListId,
                        principalSchema: "inventory",
                        principalTable: "PickLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PickLines_StockLots_PickedStockLotId",
                        column: x => x.PickedStockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickLines_StockLots_SuggestedStockLotId",
                        column: x => x.SuggestedStockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickLines_WarehouseLocations_PickedLocationId",
                        column: x => x.PickedLocationId,
                        principalSchema: "inventory",
                        principalTable: "WarehouseLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickLines_WarehouseLocations_SuggestedLocationId",
                        column: x => x.SuggestedLocationId,
                        principalSchema: "inventory",
                        principalTable: "WarehouseLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockTransferLines",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StockTransferId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DispatchedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ReceivedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SourceLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    DestinationLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    DiscrepancyResolution = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DiscrepancyNote = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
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
                    table.PrimaryKey("PK_StockTransferLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockTransferLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransferLines_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransferLines_StockTransfers_StockTransferId",
                        column: x => x.StockTransferId,
                        principalSchema: "inventory",
                        principalTable: "StockTransfers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StockTransferLines_WarehouseLocations_DestinationLocationId",
                        column: x => x.DestinationLocationId,
                        principalSchema: "inventory",
                        principalTable: "WarehouseLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransferLines_WarehouseLocations_SourceLocationId",
                        column: x => x.SourceLocationId,
                        principalSchema: "inventory",
                        principalTable: "WarehouseLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentRequisitionLines_DepartmentRequisitionId",
                schema: "inventory",
                table: "DepartmentRequisitionLines",
                column: "DepartmentRequisitionId");

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentRequisitionLines_ItemId",
                schema: "inventory",
                table: "DepartmentRequisitionLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentRequisitions_DestinationLocationId",
                schema: "inventory",
                table: "DepartmentRequisitions",
                column: "DestinationLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentRequisitions_Number",
                schema: "inventory",
                table: "DepartmentRequisitions",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentRequisitions_RequestingWarehouseId",
                schema: "inventory",
                table: "DepartmentRequisitions",
                column: "RequestingWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentRequisitions_Status",
                schema: "inventory",
                table: "DepartmentRequisitions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_DepartmentRequisitions_SupplyingWarehouseId",
                schema: "inventory",
                table: "DepartmentRequisitions",
                column: "SupplyingWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_PickLines_DepartmentRequisitionLineId",
                schema: "inventory",
                table: "PickLines",
                column: "DepartmentRequisitionLineId");

            migrationBuilder.CreateIndex(
                name: "IX_PickLines_ItemId",
                schema: "inventory",
                table: "PickLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PickLines_PickedLocationId",
                schema: "inventory",
                table: "PickLines",
                column: "PickedLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_PickLines_PickedStockLotId",
                schema: "inventory",
                table: "PickLines",
                column: "PickedStockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_PickLines_PickListId",
                schema: "inventory",
                table: "PickLines",
                column: "PickListId");

            migrationBuilder.CreateIndex(
                name: "IX_PickLines_SuggestedLocationId",
                schema: "inventory",
                table: "PickLines",
                column: "SuggestedLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_PickLines_SuggestedStockLotId",
                schema: "inventory",
                table: "PickLines",
                column: "SuggestedStockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_PickLists_DepartmentRequisitionId",
                schema: "inventory",
                table: "PickLists",
                column: "DepartmentRequisitionId");

            migrationBuilder.CreateIndex(
                name: "IX_PickLists_Number",
                schema: "inventory",
                table: "PickLists",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PickLists_Status",
                schema: "inventory",
                table: "PickLists",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PickLists_SupplyingWarehouseId",
                schema: "inventory",
                table: "PickLists",
                column: "SupplyingWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_DestinationLocationId",
                schema: "inventory",
                table: "StockTransferLines",
                column: "DestinationLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_ItemId",
                schema: "inventory",
                table: "StockTransferLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_SourceLocationId",
                schema: "inventory",
                table: "StockTransferLines",
                column: "SourceLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_StockLotId",
                schema: "inventory",
                table: "StockTransferLines",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_StockTransferId",
                schema: "inventory",
                table: "StockTransferLines",
                column: "StockTransferId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_DepartmentRequisitionId",
                schema: "inventory",
                table: "StockTransfers",
                column: "DepartmentRequisitionId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_DestinationWarehouseId",
                schema: "inventory",
                table: "StockTransfers",
                column: "DestinationWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_Number",
                schema: "inventory",
                table: "StockTransfers",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_SourceWarehouseId",
                schema: "inventory",
                table: "StockTransfers",
                column: "SourceWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_Status",
                schema: "inventory",
                table: "StockTransfers",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PickLines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "StockTransferLines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "DepartmentRequisitionLines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "PickLists",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "StockTransfers",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "DepartmentRequisitions",
                schema: "inventory");
        }
    }
}
