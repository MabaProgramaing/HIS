using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyReturnsAndDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeliveredAt",
                schema: "pharmacy",
                table: "Dispenses",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryNotes",
                schema: "pharmacy",
                table: "Dispenses",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReceivedByUserId",
                schema: "pharmacy",
                table: "Dispenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PharmacyReturns",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DispenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReceivedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    WitnessUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ReturnedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    StockCommitError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_PharmacyReturns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_AppUsers_ReceivedByUserId",
                        column: x => x.ReceivedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_AppUsers_WitnessUserId",
                        column: x => x.WitnessUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_ClinicalCatalogItems_ReasonItemId",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_Dispenses_DispenseId",
                        column: x => x.DispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturns_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyReturnLines",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyReturnId = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    Disposition = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DispositionReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    InventoryTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                    StockSourceKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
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
                    table.PrimaryKey("PK_PharmacyReturnLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyReturnLines_ClinicalCatalogItems_DispositionReasonI~",
                        column: x => x.DispositionReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturnLines_DispenseLines_DispenseLineId",
                        column: x => x.DispenseLineId,
                        principalSchema: "pharmacy",
                        principalTable: "DispenseLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturnLines_InventoryTransactions_InventoryTransact~",
                        column: x => x.InventoryTransactionId,
                        principalSchema: "inventory",
                        principalTable: "InventoryTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturnLines_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturnLines_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturnLines_MedicationProducts_MedicationProductId",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReturnLines_PharmacyReturns_PharmacyReturnId",
                        column: x => x.PharmacyReturnId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PharmacyReturnLines_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturnLines_DispenseLineId",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                column: "DispenseLineId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturnLines_DispositionReasonItemId",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                column: "DispositionReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturnLines_InventoryItemId",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturnLines_InventoryTransactionId",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                column: "InventoryTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturnLines_MedicationConceptId",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturnLines_MedicationProductId",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturnLines_PharmacyReturnId",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                column: "PharmacyReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturnLines_StockLotId",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturnLines_StockSourceKey",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                column: "StockSourceKey",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_DispenseId_Status",
                schema: "pharmacy",
                table: "PharmacyReturns",
                columns: new[] { "DispenseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_EncounterId",
                schema: "pharmacy",
                table: "PharmacyReturns",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_Number",
                schema: "pharmacy",
                table: "PharmacyReturns",
                column: "Number",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_PatientId",
                schema: "pharmacy",
                table: "PharmacyReturns",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_PharmacyLocationId",
                schema: "pharmacy",
                table: "PharmacyReturns",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_PharmacyOrderId",
                schema: "pharmacy",
                table: "PharmacyReturns",
                column: "PharmacyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_ReasonItemId",
                schema: "pharmacy",
                table: "PharmacyReturns",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_ReceivedByUserId",
                schema: "pharmacy",
                table: "PharmacyReturns",
                column: "ReceivedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReturns_WitnessUserId",
                schema: "pharmacy",
                table: "PharmacyReturns",
                column: "WitnessUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PharmacyReturnLines",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyReturns",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "DeliveredAt",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropColumn(
                name: "DeliveryNotes",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropColumn(
                name: "ReceivedByUserId",
                schema: "pharmacy",
                table: "Dispenses");
        }
    }
}
