using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EquipmentTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EquipmentUnits",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetTag = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SerialNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    OrgUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: true),
                    CustodianUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    WarrantyExpiresOn = table.Column<DateOnly>(type: "date", nullable: true),
                    CommissionedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    DecommissionedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourceDocumentLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    FixedAssetId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_EquipmentUnits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipmentUnits_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentUnits_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "inventory",
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentAssignments",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EquipmentUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrgUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: true),
                    CustodianUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AssignedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReleasedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_EquipmentAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipmentAssignments_EquipmentUnits_EquipmentUnitId",
                        column: x => x.EquipmentUnitId,
                        principalSchema: "inventory",
                        principalTable: "EquipmentUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_CustodianUserId",
                schema: "inventory",
                table: "EquipmentAssignments",
                column: "CustodianUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_EquipmentUnitId_AssignedAt",
                schema: "inventory",
                table: "EquipmentAssignments",
                columns: new[] { "EquipmentUnitId", "AssignedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAssignments_OneOpenPerUnit",
                schema: "inventory",
                table: "EquipmentAssignments",
                column: "EquipmentUnitId",
                unique: true,
                filter: "\"ReleasedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_AssetTag",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "AssetTag",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_CustodianUserId",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "CustodianUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_FixedAssetId",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "FixedAssetId",
                filter: "\"FixedAssetId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_ItemId",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_ItemId_SerialNumber",
                schema: "inventory",
                table: "EquipmentUnits",
                columns: new[] { "ItemId", "SerialNumber" },
                unique: true,
                filter: "\"SerialNumber\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_OrgUnitId",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "OrgUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_RoomId",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_SourceDocumentLineId",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "SourceDocumentLineId",
                unique: true,
                filter: "\"SourceDocumentLineId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_Status",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_SupplierId",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUnits_WarrantyExpiresOn",
                schema: "inventory",
                table: "EquipmentUnits",
                column: "WarrantyExpiresOn",
                filter: "\"Status\" NOT IN ('Retired', 'Scrapped')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EquipmentAssignments",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "EquipmentUnits",
                schema: "inventory");
        }
    }
}
