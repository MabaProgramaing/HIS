using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCaseSupply : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CaseSupplies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SurgeryCaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OpenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    OpenedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReconciledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReconciledByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CountedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    WitnessUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClosedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_CaseSupplies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CaseSupplies_AppUsers_ClosedByUserId",
                        column: x => x.ClosedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplies_AppUsers_CountedByUserId",
                        column: x => x.CountedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplies_AppUsers_OpenedByUserId",
                        column: x => x.OpenedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplies_AppUsers_ReconciledByUserId",
                        column: x => x.ReconciledByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplies_AppUsers_WitnessUserId",
                        column: x => x.WitnessUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplies_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplies_SurgeryCases_SurgeryCaseId",
                        column: x => x.SurgeryCaseId,
                        principalSchema: "emr",
                        principalTable: "SurgeryCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CaseSupplyLines",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseSupplyId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    IsControlled = table.Column<bool>(type: "boolean", nullable: false),
                    IssuedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UsedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    WastedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ReturnedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    VarianceReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    VarianceReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    ControlledRegisterEntryId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_CaseSupplyLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CaseSupplyLines_CaseSupplies_CaseSupplyId",
                        column: x => x.CaseSupplyId,
                        principalSchema: "pharmacy",
                        principalTable: "CaseSupplies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CaseSupplyLines_ClinicalCatalogItems_VarianceReasonItemId",
                        column: x => x.VarianceReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplyLines_ControlledDrugRegisterEntries_ControlledReg~",
                        column: x => x.ControlledRegisterEntryId,
                        principalSchema: "pharmacy",
                        principalTable: "ControlledDrugRegisterEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplyLines_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplyLines_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplyLines_MedicationProducts_MedicationProductId",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseSupplyLines_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplies_ClosedByUserId",
                schema: "pharmacy",
                table: "CaseSupplies",
                column: "ClosedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplies_CountedByUserId",
                schema: "pharmacy",
                table: "CaseSupplies",
                column: "CountedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplies_OpenedByUserId",
                schema: "pharmacy",
                table: "CaseSupplies",
                column: "OpenedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplies_PharmacyLocationId",
                schema: "pharmacy",
                table: "CaseSupplies",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplies_ReconciledByUserId",
                schema: "pharmacy",
                table: "CaseSupplies",
                column: "ReconciledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplies_Status",
                schema: "pharmacy",
                table: "CaseSupplies",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplies_SurgeryCaseId",
                schema: "pharmacy",
                table: "CaseSupplies",
                column: "SurgeryCaseId",
                unique: true,
                filter: "\"IsDeleted\" = false AND \"Status\" <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplies_WitnessUserId",
                schema: "pharmacy",
                table: "CaseSupplies",
                column: "WitnessUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplyLines_CaseSupplyId_MedicationProductId_StockLotId",
                schema: "pharmacy",
                table: "CaseSupplyLines",
                columns: new[] { "CaseSupplyId", "MedicationProductId", "StockLotId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplyLines_ControlledRegisterEntryId",
                schema: "pharmacy",
                table: "CaseSupplyLines",
                column: "ControlledRegisterEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplyLines_InventoryItemId",
                schema: "pharmacy",
                table: "CaseSupplyLines",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplyLines_IsControlled",
                schema: "pharmacy",
                table: "CaseSupplyLines",
                column: "IsControlled");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplyLines_MedicationConceptId",
                schema: "pharmacy",
                table: "CaseSupplyLines",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplyLines_MedicationProductId",
                schema: "pharmacy",
                table: "CaseSupplyLines",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplyLines_StockLotId",
                schema: "pharmacy",
                table: "CaseSupplyLines",
                column: "StockLotId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseSupplyLines_VarianceReasonItemId",
                schema: "pharmacy",
                table: "CaseSupplyLines",
                column: "VarianceReasonItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CaseSupplyLines",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CaseSupplies",
                schema: "pharmacy");
        }
    }
}
