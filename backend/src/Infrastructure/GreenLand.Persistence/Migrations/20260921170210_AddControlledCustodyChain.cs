using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddControlledCustodyChain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReturnedByUserId",
                schema: "pharmacy",
                table: "PharmacyReturns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CounterpartyUserId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ControlledAccessRecords",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    FromDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ToDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RowCount = table.Column<int>(type: "integer", nullable: false),
                    Format = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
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
                    table.PrimaryKey("PK_ControlledAccessRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControlledAccessRecords_AppUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledAccessRecords_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledAccessRecords_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ControlledAuthorizations",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    ControlledCategoryItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_ControlledAuthorizations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControlledAuthorizations_ClinicalCatalogItems_ControlledCat~",
                        column: x => x.ControlledCategoryItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledAuthorizations_PharmacyLocations_PharmacyLocation~",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ControlledAuthorizations_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "shared",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ControlledDestructions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    CollectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CollectedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CollectionWitnessUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CollectionRegisterEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    HeldAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    HeldByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DestructionStoreReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DestroyedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DestroyedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DestructionWitnessUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    MethodItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    CertificateReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    InventoryTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                    DestructionRegisterEntryId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_ControlledDestructions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControlledDestructions_AppUsers_CollectedByUserId",
                        column: x => x.CollectedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDestructions_ClinicalCatalogItems_MethodItemId",
                        column: x => x.MethodItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDestructions_MedicationConcepts_MedicationConcept~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDestructions_MedicationProducts_MedicationProduct~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledDestructions_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDrugRegisterEntries_CounterpartyUserId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "CounterpartyUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledAccessRecords_Kind_AccessedAt",
                schema: "pharmacy",
                table: "ControlledAccessRecords",
                columns: new[] { "Kind", "AccessedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ControlledAccessRecords_PatientId",
                schema: "pharmacy",
                table: "ControlledAccessRecords",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledAccessRecords_PharmacyLocationId",
                schema: "pharmacy",
                table: "ControlledAccessRecords",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledAccessRecords_UserId",
                schema: "pharmacy",
                table: "ControlledAccessRecords",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledAuthorizations_ControlledCategoryItemId",
                schema: "pharmacy",
                table: "ControlledAuthorizations",
                column: "ControlledCategoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledAuthorizations_PharmacyLocationId",
                schema: "pharmacy",
                table: "ControlledAuthorizations",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledAuthorizations_RoleId_PharmacyLocationId_Controll~",
                schema: "pharmacy",
                table: "ControlledAuthorizations",
                columns: new[] { "RoleId", "PharmacyLocationId", "ControlledCategoryItemId" },
                unique: true,
                filter: "\"IsDeleted\" = false AND \"IsActive\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDestructions_CollectedAt",
                schema: "pharmacy",
                table: "ControlledDestructions",
                column: "CollectedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDestructions_CollectedByUserId",
                schema: "pharmacy",
                table: "ControlledDestructions",
                column: "CollectedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDestructions_MedicationConceptId",
                schema: "pharmacy",
                table: "ControlledDestructions",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDestructions_MedicationProductId",
                schema: "pharmacy",
                table: "ControlledDestructions",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDestructions_MethodItemId",
                schema: "pharmacy",
                table: "ControlledDestructions",
                column: "MethodItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledDestructions_PharmacyLocationId_Status",
                schema: "pharmacy",
                table: "ControlledDestructions",
                columns: new[] { "PharmacyLocationId", "Status" });

            migrationBuilder.AddForeignKey(
                name: "FK_ControlledDrugRegisterEntries_AppUsers_CounterpartyUserId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries",
                column: "CounterpartyUserId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ControlledDrugRegisterEntries_AppUsers_CounterpartyUserId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries");

            migrationBuilder.DropTable(
                name: "ControlledAccessRecords",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "ControlledAuthorizations",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "ControlledDestructions",
                schema: "pharmacy");

            migrationBuilder.DropIndex(
                name: "IX_ControlledDrugRegisterEntries_CounterpartyUserId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries");

            migrationBuilder.DropColumn(
                name: "ReturnedByUserId",
                schema: "pharmacy",
                table: "PharmacyReturns");

            migrationBuilder.DropColumn(
                name: "CounterpartyUserId",
                schema: "pharmacy",
                table: "ControlledDrugRegisterEntries");
        }
    }
}
