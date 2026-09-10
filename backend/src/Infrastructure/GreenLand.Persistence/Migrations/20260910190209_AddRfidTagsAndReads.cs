using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRfidTagsAndReads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RfidTags",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Epc = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Scheme = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DecodedGtin = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: true),
                    DecodedSerial = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    StockSerialId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastSeenWarehouseId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastSeenLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_RfidTags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RfidTags_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfidTags_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RfidTags_StockSerials_StockSerialId",
                        column: x => x.StockSerialId,
                        principalSchema: "inventory",
                        principalTable: "StockSerials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RfidReads",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Epc = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ReaderCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: true),
                    LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SignalStrength = table.Column<int>(type: "integer", nullable: true),
                    RfidTagId = table.Column<Guid>(type: "uuid", nullable: true),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsUnknownTag = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_RfidReads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RfidReads_RfidTags_RfidTagId",
                        column: x => x.RfidTagId,
                        principalSchema: "inventory",
                        principalTable: "RfidTags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RfidReads_Epc_ReadAt",
                schema: "inventory",
                table: "RfidReads",
                columns: new[] { "Epc", "ReadAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RfidReads_ReaderCode_ReadAt",
                schema: "inventory",
                table: "RfidReads",
                columns: new[] { "ReaderCode", "ReadAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RfidReads_RfidTagId",
                schema: "inventory",
                table: "RfidReads",
                column: "RfidTagId");

            migrationBuilder.CreateIndex(
                name: "IX_RfidTags_DecodedGtin",
                schema: "inventory",
                table: "RfidTags",
                column: "DecodedGtin",
                filter: "\"DecodedGtin\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RfidTags_Epc",
                schema: "inventory",
                table: "RfidTags",
                column: "Epc",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RfidTags_ItemId_Status",
                schema: "inventory",
                table: "RfidTags",
                columns: new[] { "ItemId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RfidTags_StockLotId",
                schema: "inventory",
                table: "RfidTags",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_RfidTags_StockSerialId",
                schema: "inventory",
                table: "RfidTags",
                column: "StockSerialId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RfidReads",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "RfidTags",
                schema: "inventory");
        }
    }
}
