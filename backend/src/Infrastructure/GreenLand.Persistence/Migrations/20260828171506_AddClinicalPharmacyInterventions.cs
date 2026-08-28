using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClinicalPharmacyInterventions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClinicalPharmacyInterventions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: true),
                    InterventionType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Severity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Recommendation = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    PharmacistUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RaisedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PrescriberUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Outcome = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PrescriberResponse = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RespondedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RespondedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_ClinicalPharmacyInterventions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicalPharmacyInterventions_AppUsers_PharmacistUserId",
                        column: x => x.PharmacistUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalPharmacyInterventions_AppUsers_PrescriberUserId",
                        column: x => x.PrescriberUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalPharmacyInterventions_AppUsers_RespondedByUserId",
                        column: x => x.RespondedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalPharmacyInterventions_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalPharmacyInterventions_MedicationConcepts_Medication~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalPharmacyInterventions_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalPharmacyInterventions_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalPharmacyInterventions_EncounterId",
                schema: "pharmacy",
                table: "ClinicalPharmacyInterventions",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalPharmacyInterventions_InterventionType_Outcome",
                schema: "pharmacy",
                table: "ClinicalPharmacyInterventions",
                columns: new[] { "InterventionType", "Outcome" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalPharmacyInterventions_MedicationConceptId",
                schema: "pharmacy",
                table: "ClinicalPharmacyInterventions",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalPharmacyInterventions_Outcome_RaisedAt",
                schema: "pharmacy",
                table: "ClinicalPharmacyInterventions",
                columns: new[] { "Outcome", "RaisedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalPharmacyInterventions_PatientId",
                schema: "pharmacy",
                table: "ClinicalPharmacyInterventions",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalPharmacyInterventions_PharmacistUserId",
                schema: "pharmacy",
                table: "ClinicalPharmacyInterventions",
                column: "PharmacistUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalPharmacyInterventions_PharmacyOrderId",
                schema: "pharmacy",
                table: "ClinicalPharmacyInterventions",
                column: "PharmacyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalPharmacyInterventions_PrescriberUserId",
                schema: "pharmacy",
                table: "ClinicalPharmacyInterventions",
                column: "PrescriberUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalPharmacyInterventions_RespondedByUserId",
                schema: "pharmacy",
                table: "ClinicalPharmacyInterventions",
                column: "RespondedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClinicalPharmacyInterventions",
                schema: "pharmacy");
        }
    }
}
