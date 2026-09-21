using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDoseSafetyCalculations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MaxDosePerKgPerDay",
                schema: "emr",
                table: "MedicationDoseRules",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxSingleDosePerBsa",
                schema: "emr",
                table: "MedicationDoseRules",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DoseCalculations",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyVerificationId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CalculatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AgeYears = table.Column<int>(type: "integer", nullable: true),
                    BiologicalSex = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    WeightKg = table.Column<decimal>(type: "numeric(8,3)", precision: 8, scale: 3, nullable: true),
                    HeightCm = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    SerumCreatinineMgDl = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    BodySurfaceAreaM2 = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    InputsFresh = table.Column<bool>(type: "boolean", nullable: false),
                    RenalMethod = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    RenalMethodVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    RenalFunctionMlMin = table.Column<decimal>(type: "numeric(8,1)", precision: 8, scale: 1, nullable: true),
                    DosePerKg = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MaxDosePerKg = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    DosePerKgPerDay = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MaxDosePerKgPerDay = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MaxSingleDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    DosePerBsa = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MaxDosePerBsa = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    PaediatricOutcome = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ConcentrationMgPerMl = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    TotalVolumeMl = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: true),
                    RateMlPerHour = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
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
                    table.PrimaryKey("PK_DoseCalculations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DoseCalculations_AppUsers_CalculatedByUserId",
                        column: x => x.CalculatedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DoseCalculations_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DoseCalculations_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DoseCalculations_PharmacyVerifications_PharmacyVerification~",
                        column: x => x.PharmacyVerificationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyVerifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PatientParameterFreshnessPolicies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    RiskClass = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    WeightMaxAgeDays = table.Column<int>(type: "integer", nullable: false),
                    CreatinineMaxAgeDays = table.Column<int>(type: "integer", nullable: false),
                    HepaticMaxAgeDays = table.Column<int>(type: "integer", nullable: false),
                    AllowStaleOverride = table.Column<bool>(type: "boolean", nullable: false),
                    RenalMethod = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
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
                    table.PrimaryKey("PK_PatientParameterFreshnessPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientParameterFreshnessPolicies_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DoseCalculations_CalculatedByUserId",
                schema: "pharmacy",
                table: "DoseCalculations",
                column: "CalculatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DoseCalculations_PatientId_CalculatedAt",
                schema: "pharmacy",
                table: "DoseCalculations",
                columns: new[] { "PatientId", "CalculatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DoseCalculations_PharmacyOrderId",
                schema: "pharmacy",
                table: "DoseCalculations",
                column: "PharmacyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_DoseCalculations_PharmacyVerificationId",
                schema: "pharmacy",
                table: "DoseCalculations",
                column: "PharmacyVerificationId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientParameterFreshnessPolicies_FacilityId_RiskClass",
                schema: "pharmacy",
                table: "PatientParameterFreshnessPolicies",
                columns: new[] { "FacilityId", "RiskClass" },
                unique: true,
                filter: "\"IsDeleted\" = false AND \"IsActive\" = true");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DoseCalculations",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PatientParameterFreshnessPolicies",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "MaxDosePerKgPerDay",
                schema: "emr",
                table: "MedicationDoseRules");

            migrationBuilder.DropColumn(
                name: "MaxSingleDosePerBsa",
                schema: "emr",
                table: "MedicationDoseRules");
        }
    }
}
