using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyReservationPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ReservedStockQuantity",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StockReservationId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ReservesAllVerifiedOrders",
                schema: "pharmacy",
                table: "PharmacyLocations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "PharmacyReservationPolicies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReserveControlled = table.Column<bool>(type: "boolean", nullable: false),
                    ReserveHighAlert = table.Column<bool>(type: "boolean", nullable: false),
                    ReserveHighCost = table.Column<bool>(type: "boolean", nullable: false),
                    HighCostUnitThreshold = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    ReserveAllByDefault = table.Column<bool>(type: "boolean", nullable: false),
                    ReservationTtlHours = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_PharmacyReservationPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyReservationPolicies_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_StockReservationId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "StockReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReservationPolicies_FacilityId",
                schema: "pharmacy",
                table: "PharmacyReservationPolicies",
                column: "FacilityId",
                unique: true,
                filter: "\"IsDeleted\" = false AND \"FacilityId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PharmacyReservationPolicies",
                schema: "pharmacy");

            migrationBuilder.DropIndex(
                name: "IX_PharmacyOrders_StockReservationId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "ReservedStockQuantity",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "StockReservationId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "ReservesAllVerifiedOrders",
                schema: "pharmacy",
                table: "PharmacyLocations");
        }
    }
}
