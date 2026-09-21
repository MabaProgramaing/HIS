using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyColdChain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxTransitMinutes",
                schema: "pharmacy",
                table: "MedicationConcepts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresControlledAmbient",
                schema: "pharmacy",
                table: "MedicationConcepts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresLightProtection",
                schema: "pharmacy",
                table: "MedicationConcepts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ColdChainHandoffs",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Packaging = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    MinutesOutOfStorage = table.Column<int>(type: "integer", nullable: false),
                    MaxTransitMinutes = table.Column<int>(type: "integer", nullable: true),
                    CounselingProvided = table.Column<bool>(type: "boolean", nullable: false),
                    HandedOverByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    HandedOverAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_ColdChainHandoffs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ColdChainHandoffs_AppUsers_HandedOverByUserId",
                        column: x => x.HandedOverByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ColdChainHandoffs_Dispenses_DispenseId",
                        column: x => x.DispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ColdChainHandoffs_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ColdChainHandoffs_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ColdChainReviews",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TemperatureExcursionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExcursionNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    LocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExcursionStartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExcursionEndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PeakTemperatureCelsius = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    MinAllowedCelsius = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    MaxAllowedCelsius = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    Decision = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DispensesDuringExcursion = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_ColdChainReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ColdChainReviews_AppUsers_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ColdChainReviews_TemperatureExcursions_TemperatureExcursion~",
                        column: x => x.TemperatureExcursionId,
                        principalSchema: "inventory",
                        principalTable: "TemperatureExcursions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ColdChainReviews_WarehouseLocations_LocationId",
                        column: x => x.LocationId,
                        principalSchema: "inventory",
                        principalTable: "WarehouseLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ColdChainReviews_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ColdChainReviewLots",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ColdChainReviewId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    QuantityAtRisk = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DispensesDuringExcursion = table.Column<int>(type: "integer", nullable: false),
                    QuarantineTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_ColdChainReviewLots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ColdChainReviewLots_ColdChainReviews_ColdChainReviewId",
                        column: x => x.ColdChainReviewId,
                        principalSchema: "pharmacy",
                        principalTable: "ColdChainReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ColdChainReviewLots_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ColdChainReviewLots_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ColdChainReviewLots_MedicationProducts_MedicationProductId",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ColdChainReviewLots_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainHandoffs_DispenseId",
                schema: "pharmacy",
                table: "ColdChainHandoffs",
                column: "DispenseId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainHandoffs_HandedOverByUserId",
                schema: "pharmacy",
                table: "ColdChainHandoffs",
                column: "HandedOverByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainHandoffs_PatientId",
                schema: "pharmacy",
                table: "ColdChainHandoffs",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainHandoffs_PharmacyLocationId",
                schema: "pharmacy",
                table: "ColdChainHandoffs",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviewLots_ColdChainReviewId",
                schema: "pharmacy",
                table: "ColdChainReviewLots",
                column: "ColdChainReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviewLots_InventoryItemId",
                schema: "pharmacy",
                table: "ColdChainReviewLots",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviewLots_MedicationConceptId",
                schema: "pharmacy",
                table: "ColdChainReviewLots",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviewLots_MedicationProductId",
                schema: "pharmacy",
                table: "ColdChainReviewLots",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviewLots_StockLotId",
                schema: "pharmacy",
                table: "ColdChainReviewLots",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviews_DecidedByUserId",
                schema: "pharmacy",
                table: "ColdChainReviews",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviews_Decision",
                schema: "pharmacy",
                table: "ColdChainReviews",
                column: "Decision");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviews_LocationId",
                schema: "pharmacy",
                table: "ColdChainReviews",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviews_TemperatureExcursionId",
                schema: "pharmacy",
                table: "ColdChainReviews",
                column: "TemperatureExcursionId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ColdChainReviews_WarehouseId",
                schema: "pharmacy",
                table: "ColdChainReviews",
                column: "WarehouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ColdChainHandoffs",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "ColdChainReviewLots",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "ColdChainReviews",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "MaxTransitMinutes",
                schema: "pharmacy",
                table: "MedicationConcepts");

            migrationBuilder.DropColumn(
                name: "RequiresControlledAmbient",
                schema: "pharmacy",
                table: "MedicationConcepts");

            migrationBuilder.DropColumn(
                name: "RequiresLightProtection",
                schema: "pharmacy",
                table: "MedicationConcepts");
        }
    }
}
