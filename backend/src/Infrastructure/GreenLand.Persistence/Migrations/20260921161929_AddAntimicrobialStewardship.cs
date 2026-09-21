using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAntimicrobialStewardship : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OralEquivalentConceptId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AntimicrobialCourses",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    IndicationItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    CultureLaboratoryResultId = table.Column<Guid>(type: "uuid", nullable: true),
                    PlannedDurationDays = table.Column<int>(type: "integer", nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReviewDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    StopDate = table.Column<DateOnly>(type: "date", nullable: true),
                    StopReason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    IsDeEscalated = table.Column<bool>(type: "boolean", nullable: false),
                    DeEscalatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsSwitchedToOral = table.Column<bool>(type: "boolean", nullable: false),
                    SwitchedToOralAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_AntimicrobialCourses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AntimicrobialCourses_ClinicalCatalogItems_IndicationItemId",
                        column: x => x.IndicationItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AntimicrobialCourses_LaboratoryResults_CultureLaboratoryRes~",
                        column: x => x.CultureLaboratoryResultId,
                        principalSchema: "emr",
                        principalTable: "LaboratoryResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AntimicrobialCourses_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AntimicrobialCourses_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AntimicrobialPolicies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    AuthorizationThreshold = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReviewIntervalDays = table.Column<int>(type: "integer", nullable: false),
                    MaxDurationDays = table.Column<int>(type: "integer", nullable: false),
                    RequireIndication = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_AntimicrobialPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AntimicrobialPolicies_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_OralEquivalentConceptId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "OralEquivalentConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_AntimicrobialCourses_CultureLaboratoryResultId",
                schema: "pharmacy",
                table: "AntimicrobialCourses",
                column: "CultureLaboratoryResultId");

            migrationBuilder.CreateIndex(
                name: "IX_AntimicrobialCourses_IndicationItemId",
                schema: "pharmacy",
                table: "AntimicrobialCourses",
                column: "IndicationItemId");

            migrationBuilder.CreateIndex(
                name: "IX_AntimicrobialCourses_PatientId_StartDate",
                schema: "pharmacy",
                table: "AntimicrobialCourses",
                columns: new[] { "PatientId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_AntimicrobialCourses_PharmacyOrderId",
                schema: "pharmacy",
                table: "AntimicrobialCourses",
                column: "PharmacyOrderId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AntimicrobialCourses_StopDate",
                schema: "pharmacy",
                table: "AntimicrobialCourses",
                column: "StopDate");

            migrationBuilder.CreateIndex(
                name: "IX_AntimicrobialPolicies_FacilityId",
                schema: "pharmacy",
                table: "AntimicrobialPolicies",
                column: "FacilityId",
                unique: true,
                filter: "\"IsDeleted\" = false AND \"IsActive\" = true");

            migrationBuilder.AddForeignKey(
                name: "FK_MedicationConcepts_MedicationConcepts_OralEquivalentConcept~",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "OralEquivalentConceptId",
                principalSchema: "pharmacy",
                principalTable: "MedicationConcepts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MedicationConcepts_MedicationConcepts_OralEquivalentConcept~",
                schema: "pharmacy",
                table: "MedicationConcepts");

            migrationBuilder.DropTable(
                name: "AntimicrobialCourses",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "AntimicrobialPolicies",
                schema: "pharmacy");

            migrationBuilder.DropIndex(
                name: "IX_MedicationConcepts_OralEquivalentConceptId",
                schema: "pharmacy",
                table: "MedicationConcepts");

            migrationBuilder.DropColumn(
                name: "OralEquivalentConceptId",
                schema: "pharmacy",
                table: "MedicationConcepts");
        }
    }
}
