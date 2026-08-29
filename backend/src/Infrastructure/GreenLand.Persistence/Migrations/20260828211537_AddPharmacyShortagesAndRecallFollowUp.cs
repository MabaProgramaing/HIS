using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyShortagesAndRecallFollowUp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SubstitutedForMedicationConceptId",
                schema: "pharmacy",
                table: "DispenseLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubstitutionApprovedByUserId",
                schema: "pharmacy",
                table: "DispenseLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubstitutionReasonItemId",
                schema: "pharmacy",
                table: "DispenseLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubstitutionType",
                schema: "pharmacy",
                table: "DispenseLines",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MedicationShortages",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    Severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ExpectedResolutionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Source = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Guidance = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DeclaredByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeclaredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ResolvedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_MedicationShortages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationShortages_AppUsers_DeclaredByUserId",
                        column: x => x.DeclaredByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationShortages_AppUsers_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationShortages_ClinicalCatalogItems_ReasonItemId",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationShortages_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationShortages_MedicationProducts_MedicationProductId",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationShortages_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecallFollowUps",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductRecallId = table.Column<Guid>(type: "uuid", nullable: false),
                    StockLotId = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompoundedPreparationId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    PatientContactReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    EvidenceReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ResolvedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_RecallFollowUps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecallFollowUps_AppUsers_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecallFollowUps_CompoundedPreparations_CompoundedPreparatio~",
                        column: x => x.CompoundedPreparationId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundedPreparations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecallFollowUps_DispenseLines_DispenseLineId",
                        column: x => x.DispenseLineId,
                        principalSchema: "pharmacy",
                        principalTable: "DispenseLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecallFollowUps_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecallFollowUps_ProductRecalls_ProductRecallId",
                        column: x => x.ProductRecallId,
                        principalSchema: "inventory",
                        principalTable: "ProductRecalls",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecallFollowUps_StockLots_StockLotId",
                        column: x => x.StockLotId,
                        principalSchema: "inventory",
                        principalTable: "StockLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_SubstitutedForMedicationConceptId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "SubstitutedForMedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_SubstitutionApprovedByUserId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "SubstitutionApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseLines_SubstitutionReasonItemId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "SubstitutionReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationShortages_DeclaredByUserId",
                schema: "pharmacy",
                table: "MedicationShortages",
                column: "DeclaredByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationShortages_MedicationConceptId_EndDate",
                schema: "pharmacy",
                table: "MedicationShortages",
                columns: new[] { "MedicationConceptId", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MedicationShortages_MedicationProductId",
                schema: "pharmacy",
                table: "MedicationShortages",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationShortages_PharmacyLocationId",
                schema: "pharmacy",
                table: "MedicationShortages",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationShortages_ReasonItemId",
                schema: "pharmacy",
                table: "MedicationShortages",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationShortages_ResolvedByUserId",
                schema: "pharmacy",
                table: "MedicationShortages",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_CompoundedPreparationId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "CompoundedPreparationId");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_DispenseLineId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "DispenseLineId");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_PatientId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_ProductRecallId_CompoundedPreparationId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                columns: new[] { "ProductRecallId", "CompoundedPreparationId" },
                unique: true,
                filter: "\"CompoundedPreparationId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_ProductRecallId_DispenseLineId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                columns: new[] { "ProductRecallId", "DispenseLineId" },
                unique: true,
                filter: "\"DispenseLineId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_ProductRecallId_Status",
                schema: "pharmacy",
                table: "RecallFollowUps",
                columns: new[] { "ProductRecallId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_ResolvedByUserId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RecallFollowUps_StockLotId",
                schema: "pharmacy",
                table: "RecallFollowUps",
                column: "StockLotId");

            migrationBuilder.AddForeignKey(
                name: "FK_DispenseLines_AppUsers_SubstitutionApprovedByUserId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "SubstitutionApprovedByUserId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DispenseLines_ClinicalCatalogItems_SubstitutionReasonItemId",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "SubstitutionReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DispenseLines_MedicationConcepts_SubstitutedForMedicationCo~",
                schema: "pharmacy",
                table: "DispenseLines",
                column: "SubstitutedForMedicationConceptId",
                principalSchema: "pharmacy",
                principalTable: "MedicationConcepts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DispenseLines_AppUsers_SubstitutionApprovedByUserId",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropForeignKey(
                name: "FK_DispenseLines_ClinicalCatalogItems_SubstitutionReasonItemId",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropForeignKey(
                name: "FK_DispenseLines_MedicationConcepts_SubstitutedForMedicationCo~",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropTable(
                name: "MedicationShortages",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "RecallFollowUps",
                schema: "pharmacy");

            migrationBuilder.DropIndex(
                name: "IX_DispenseLines_SubstitutedForMedicationConceptId",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropIndex(
                name: "IX_DispenseLines_SubstitutionApprovedByUserId",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropIndex(
                name: "IX_DispenseLines_SubstitutionReasonItemId",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropColumn(
                name: "SubstitutedForMedicationConceptId",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropColumn(
                name: "SubstitutionApprovedByUserId",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropColumn(
                name: "SubstitutionReasonItemId",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropColumn(
                name: "SubstitutionType",
                schema: "pharmacy",
                table: "DispenseLines");
        }
    }
}
