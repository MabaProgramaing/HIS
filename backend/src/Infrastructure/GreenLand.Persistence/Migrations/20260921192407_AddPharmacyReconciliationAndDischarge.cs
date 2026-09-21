using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyReconciliationAndDischarge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PharmacyDischargePlans",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    DischargeSummaryId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ReadyAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_PharmacyDischargePlans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyDischargePlans_DischargeSummaries_DischargeSummaryId",
                        column: x => x.DischargeSummaryId,
                        principalSchema: "emr",
                        principalTable: "DischargeSummaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyDischargePlans_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyDischargePlans_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyReconciliationReviews",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    TransitionType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    HistorySource = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    HistoryConfidence = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    HistoryObtainedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    HistoryTakenByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PharmacyReconciliationReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyReconciliationReviews_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReconciliationReviews_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyDischargeLines",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyDischargePlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationDisplay = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    QuantityToSupply = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DaysSupply = table.Column<int>(type: "integer", nullable: true),
                    IsSupplied = table.Column<bool>(type: "boolean", nullable: false),
                    SuppliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SuppliedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DispenseId = table.Column<Guid>(type: "uuid", nullable: true),
                    CounselingRecordId = table.Column<Guid>(type: "uuid", nullable: true),
                    LabelPrintedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PharmacyDischargeLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyDischargeLines_CounselingRecords_CounselingRecordId",
                        column: x => x.CounselingRecordId,
                        principalSchema: "pharmacy",
                        principalTable: "CounselingRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyDischargeLines_Dispenses_DispenseId",
                        column: x => x.DispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyDischargeLines_PharmacyDischargePlans_PharmacyDisch~",
                        column: x => x.PharmacyDischargePlanId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyDischargePlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PharmacyDischargeLines_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyReconciliationItems",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyReconciliationReviewId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationReconciliationId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationDisplay = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Action = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PrescriberClarificationId = table.Column<Guid>(type: "uuid", nullable: true),
                    InterventionId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PharmacyReconciliationItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyReconciliationItems_ClinicalPharmacyInterventions_I~",
                        column: x => x.InterventionId,
                        principalSchema: "pharmacy",
                        principalTable: "ClinicalPharmacyInterventions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyReconciliationItems_PharmacyReconciliationReviews_P~",
                        column: x => x.PharmacyReconciliationReviewId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyReconciliationReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PharmacyReconciliationItems_PrescriberClarifications_Prescr~",
                        column: x => x.PrescriberClarificationId,
                        principalSchema: "pharmacy",
                        principalTable: "PrescriberClarifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyDischargeLines_CounselingRecordId",
                schema: "pharmacy",
                table: "PharmacyDischargeLines",
                column: "CounselingRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyDischargeLines_DispenseId",
                schema: "pharmacy",
                table: "PharmacyDischargeLines",
                column: "DispenseId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyDischargeLines_PharmacyDischargePlanId",
                schema: "pharmacy",
                table: "PharmacyDischargeLines",
                column: "PharmacyDischargePlanId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyDischargeLines_PharmacyOrderId",
                schema: "pharmacy",
                table: "PharmacyDischargeLines",
                column: "PharmacyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyDischargePlans_DischargeSummaryId",
                schema: "pharmacy",
                table: "PharmacyDischargePlans",
                column: "DischargeSummaryId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyDischargePlans_EncounterId",
                schema: "pharmacy",
                table: "PharmacyDischargePlans",
                column: "EncounterId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyDischargePlans_PatientId",
                schema: "pharmacy",
                table: "PharmacyDischargePlans",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyDischargePlans_PharmacyLocationId",
                schema: "pharmacy",
                table: "PharmacyDischargePlans",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyDischargePlans_Status",
                schema: "pharmacy",
                table: "PharmacyDischargePlans",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReconciliationItems_InterventionId",
                schema: "pharmacy",
                table: "PharmacyReconciliationItems",
                column: "InterventionId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReconciliationItems_MedicationOrderId",
                schema: "pharmacy",
                table: "PharmacyReconciliationItems",
                column: "MedicationOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReconciliationItems_PharmacyReconciliationReviewId",
                schema: "pharmacy",
                table: "PharmacyReconciliationItems",
                column: "PharmacyReconciliationReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReconciliationItems_PrescriberClarificationId",
                schema: "pharmacy",
                table: "PharmacyReconciliationItems",
                column: "PrescriberClarificationId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReconciliationReviews_EncounterId",
                schema: "pharmacy",
                table: "PharmacyReconciliationReviews",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyReconciliationReviews_PatientId_EncounterId_Transit~",
                schema: "pharmacy",
                table: "PharmacyReconciliationReviews",
                columns: new[] { "PatientId", "EncounterId", "TransitionType", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PharmacyDischargeLines",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyReconciliationItems",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyDischargePlans",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyReconciliationReviews",
                schema: "pharmacy");
        }
    }
}
