using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyReplenishmentRecommendations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SupplyingWarehouseId",
                schema: "pharmacy",
                table: "PharmacyLocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubstitutionAcceptability",
                schema: "pharmacy",
                table: "MedicationProducts",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SupplyPriority",
                schema: "pharmacy",
                table: "MedicationProducts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "DoseFormItemId",
                schema: "inventory",
                table: "DepartmentRequisitionLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                schema: "inventory",
                table: "DepartmentRequisitionLines",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "RequiredManufacturerId",
                schema: "inventory",
                table: "DepartmentRequisitionLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresColdChain",
                schema: "inventory",
                table: "DepartmentRequisitionLines",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "StorageConditionItemId",
                schema: "inventory",
                table: "DepartmentRequisitionLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubstitutionAcceptability",
                schema: "inventory",
                table: "DepartmentRequisitionLines",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "PharmacyReplenishmentRecommendations",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecommendationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    QuantityOnHand = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ReservedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ReorderPoint = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ParQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    SafetyStock = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    AverageDailyDispensed = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CoverDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    LeadTimeDays = table.Column<int>(type: "integer", nullable: true),
                    RawSuggestedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    SuggestedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitsPerPackage = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    RequiredManufacturerId = table.Column<Guid>(type: "uuid", nullable: true),
                    DoseFormItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    StorageConditionItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequiresColdChain = table.Column<bool>(type: "boolean", nullable: false),
                    SubstitutionAcceptability = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    MedicationShortageId = table.Column<Guid>(type: "uuid", nullable: true),
                    DepartmentRequisitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    DepartmentRequisitionNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_PharmacyReplenishmentRecommendations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyReplenishmentRecommendations_DepartmentRequisitions~",
                        column: x => x.DepartmentRequisitionId,
                        principalSchema: "inventory",
                        principalTable: "DepartmentRequisitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PharmacyReplenishmentRecommendations_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReplenishmentRecommendations_Manufacturers_Required~",
                        column: x => x.RequiredManufacturerId,
                        principalSchema: "inventory",
                        principalTable: "Manufacturers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReplenishmentRecommendations_MedicationProducts_Med~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PharmacyReplenishmentRecommendations_MedicationShortages_Me~",
                        column: x => x.MedicationShortageId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationShortages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PharmacyReplenishmentRecommendations_PharmacyLocations_Phar~",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReplenishmentRecommendations_DepartmentRequisitionId",
                schema: "pharmacy",
                table: "PharmacyReplenishmentRecommendations",
                column: "DepartmentRequisitionId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReplenishmentRecommendations_InventoryItemId",
                schema: "pharmacy",
                table: "PharmacyReplenishmentRecommendations",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReplenishmentRecommendations_MedicationProductId",
                schema: "pharmacy",
                table: "PharmacyReplenishmentRecommendations",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReplenishmentRecommendations_MedicationShortageId",
                schema: "pharmacy",
                table: "PharmacyReplenishmentRecommendations",
                column: "MedicationShortageId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReplenishmentRecommendations_PharmacyLocationId_Med~",
                schema: "pharmacy",
                table: "PharmacyReplenishmentRecommendations",
                columns: new[] { "PharmacyLocationId", "MedicationProductId", "RecommendationDate" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReplenishmentRecommendations_RecommendationDate_Pri~",
                schema: "pharmacy",
                table: "PharmacyReplenishmentRecommendations",
                columns: new[] { "RecommendationDate", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReplenishmentRecommendations_RequiredManufacturerId",
                schema: "pharmacy",
                table: "PharmacyReplenishmentRecommendations",
                column: "RequiredManufacturerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PharmacyReplenishmentRecommendations",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "SupplyingWarehouseId",
                schema: "pharmacy",
                table: "PharmacyLocations");

            migrationBuilder.DropColumn(
                name: "SubstitutionAcceptability",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.DropColumn(
                name: "SupplyPriority",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.DropColumn(
                name: "DoseFormItemId",
                schema: "inventory",
                table: "DepartmentRequisitionLines");

            migrationBuilder.DropColumn(
                name: "Priority",
                schema: "inventory",
                table: "DepartmentRequisitionLines");

            migrationBuilder.DropColumn(
                name: "RequiredManufacturerId",
                schema: "inventory",
                table: "DepartmentRequisitionLines");

            migrationBuilder.DropColumn(
                name: "RequiresColdChain",
                schema: "inventory",
                table: "DepartmentRequisitionLines");

            migrationBuilder.DropColumn(
                name: "StorageConditionItemId",
                schema: "inventory",
                table: "DepartmentRequisitionLines");

            migrationBuilder.DropColumn(
                name: "SubstitutionAcceptability",
                schema: "inventory",
                table: "DepartmentRequisitionLines");
        }
    }
}
