using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDispenseLotAllocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DispenseLineLotAllocations",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: false),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Rank = table.Column<int>(type: "integer", nullable: false),
                    InventoryTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_DispenseLineLotAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DispenseLineLotAllocations_DispenseLines_DispenseLineId",
                        column: x => x.DispenseLineId,
                        principalSchema: "pharmacy",
                        principalTable: "DispenseLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DispenseLineLotAllocations_InventoryTransactions_InventoryT~",
                        column: x => x.InventoryTransactionId,
                        principalSchema: "inventory",
                        principalTable: "InventoryTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseLineLotAllocations_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLineLotAllocations_DispenseLineId",
                schema: "pharmacy",
                table: "DispenseLineLotAllocations",
                column: "DispenseLineId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLineLotAllocations_DispenseLineId_StockLotId",
                schema: "pharmacy",
                table: "DispenseLineLotAllocations",
                columns: new[] { "DispenseLineId", "StockLotId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLineLotAllocations_InventoryTransactionId",
                schema: "pharmacy",
                table: "DispenseLineLotAllocations",
                column: "InventoryTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLineLotAllocations_IsDeleted",
                schema: "pharmacy",
                table: "DispenseLineLotAllocations",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLineLotAllocations_StockLotId",
                schema: "pharmacy",
                table: "DispenseLineLotAllocations",
                column: "StockLotId");

            // BACKFILL, and it is not optional (HIS-106). Every dispense line already in a database
            // carries its lot on its own column and has no allocation row. Recall exposure and
            // cold-chain exposure now read the allocations, so without this a recall run the day
            // after this deploys would trace nothing at all -- every dose ever dispensed would look
            // untraceable, which is the exact opposite of what those features are for.
            //
            // One row per existing line that has a lot, rank 1, carrying the line's own snapshot and
            // its Inventory movement. Quantity is the stock quantity where one was recorded, because
            // that is what an allocation measures; lines from before StockQuantity existed fall back
            // to the dispensing quantity, which is what the ledger issued for them.
            migrationBuilder.Sql("""
                INSERT INTO pharmacy."DispenseLineLotAllocations"
                    ("Id", "DispenseLineId", "StockLotId", "LotNumber", "ExpiryDate", "Quantity",
                     "Rank", "InventoryTransactionId", "CreatedAt", "CreatedBy", "IsDeleted", "RowVersion")
                SELECT gen_random_uuid(), l."Id", l."StockLotId", l."LotNumber", l."ExpiryDate",
                       COALESCE(l."StockQuantity", l."Quantity"), 1, l."InventoryTransactionId",
                       now(), 'migration:HIS-106', FALSE, '\x00'::bytea
                FROM pharmacy."DispenseLines" l
                WHERE l."StockLotId" IS NOT NULL
                  AND NOT EXISTS (
                      SELECT 1 FROM pharmacy."DispenseLineLotAllocations" a
                      WHERE a."DispenseLineId" = l."Id" AND a."StockLotId" = l."StockLotId");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DispenseLineLotAllocations",
                schema: "pharmacy");
        }
    }
}
