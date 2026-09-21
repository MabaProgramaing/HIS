using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOutpatientPrescriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OutpatientDispensingPolicies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    RefillTolerancePercent = table.Column<int>(type: "integer", nullable: false),
                    DuplicateWindowDays = table.Column<int>(type: "integer", nullable: false),
                    DefaultValidityDaysValue = table.Column<int>(type: "integer", nullable: false),
                    MaxRefills = table.Column<int>(type: "integer", nullable: false),
                    AllowPharmacistOverride = table.Column<bool>(type: "boolean", nullable: false),
                    AllowExternalPrescriptionEntry = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_OutpatientDispensingPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OutpatientDispensingPolicies_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OutpatientPrescriptions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: true),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidUntil = table.Column<DateOnly>(type: "date", nullable: false),
                    QuantityPerFill = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DaysSupply = table.Column<int>(type: "integer", nullable: true),
                    RefillsAllowed = table.Column<int>(type: "integer", nullable: false),
                    FillsUsed = table.Column<int>(type: "integer", nullable: false),
                    LastFilledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IsExternal = table.Column<bool>(type: "boolean", nullable: false),
                    ExternalPrescriberName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ExternalPrescriberLicence = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ExternalDocumentReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_OutpatientPrescriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OutpatientPrescriptions_MedicationConcepts_MedicationConcep~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutpatientPrescriptions_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutpatientPrescriptions_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OutpatientPrescriptionFills",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OutpatientPrescriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    FillNumber = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DaysSupply = table.Column<int>(type: "integer", nullable: true),
                    FilledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FilledByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OverriddenBlock = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    OverrideReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_OutpatientPrescriptionFills", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OutpatientPrescriptionFills_AppUsers_FilledByUserId",
                        column: x => x.FilledByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutpatientPrescriptionFills_ClinicalCatalogItems_OverrideRe~",
                        column: x => x.OverrideReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutpatientPrescriptionFills_Dispenses_DispenseId",
                        column: x => x.DispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutpatientPrescriptionFills_OutpatientPrescriptions_Outpati~",
                        column: x => x.OutpatientPrescriptionId,
                        principalSchema: "pharmacy",
                        principalTable: "OutpatientPrescriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OutpatientDispensingPolicies_FacilityId",
                schema: "pharmacy",
                table: "OutpatientDispensingPolicies",
                column: "FacilityId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OutpatientPrescriptionFills_DispenseId",
                schema: "pharmacy",
                table: "OutpatientPrescriptionFills",
                column: "DispenseId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OutpatientPrescriptionFills_FilledByUserId",
                schema: "pharmacy",
                table: "OutpatientPrescriptionFills",
                column: "FilledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OutpatientPrescriptionFills_OutpatientPrescriptionId_FillNu~",
                schema: "pharmacy",
                table: "OutpatientPrescriptionFills",
                columns: new[] { "OutpatientPrescriptionId", "FillNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_OutpatientPrescriptionFills_OverrideReasonItemId",
                schema: "pharmacy",
                table: "OutpatientPrescriptionFills",
                column: "OverrideReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OutpatientPrescriptions_MedicationConceptId",
                schema: "pharmacy",
                table: "OutpatientPrescriptions",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_OutpatientPrescriptions_PatientId_MedicationConceptId_Status",
                schema: "pharmacy",
                table: "OutpatientPrescriptions",
                columns: new[] { "PatientId", "MedicationConceptId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OutpatientPrescriptions_PharmacyOrderId",
                schema: "pharmacy",
                table: "OutpatientPrescriptions",
                column: "PharmacyOrderId",
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OutpatientDispensingPolicies",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "OutpatientPrescriptionFills",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "OutpatientPrescriptions",
                schema: "pharmacy");
        }
    }
}
