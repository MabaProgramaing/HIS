using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrdersAndResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClinicalOrders",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OrderingProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClinicalIndication = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Instructions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CancellationReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RelatedDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_ClinicalOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicalOrders_AppUsers_OrderingProviderId",
                        column: x => x.OrderingProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalOrders_Diagnoses_RelatedDiagnosisId",
                        column: x => x.RelatedDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "Diagnoses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalOrders_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalOrders_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ImagingStudies",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    ClinicalOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Modality = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    BodyPart = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Laterality = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PerformedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    OrderingProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Indication = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RadiologistId = table.Column<Guid>(type: "uuid", nullable: true),
                    Report = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Impression = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Findings = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RelatedDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExternalImageReference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsExternal = table.Column<bool>(type: "boolean", nullable: false),
                    SourceFacility = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("PK_ImagingStudies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ImagingStudies_AppUsers_OrderingProviderId",
                        column: x => x.OrderingProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImagingStudies_AppUsers_RadiologistId",
                        column: x => x.RadiologistId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImagingStudies_ClinicalOrders_ClinicalOrderId",
                        column: x => x.ClinicalOrderId,
                        principalSchema: "emr",
                        principalTable: "ClinicalOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImagingStudies_Diagnoses_RelatedDiagnosisId",
                        column: x => x.RelatedDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "Diagnoses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImagingStudies_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImagingStudies_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LaboratoryResults",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClinicalOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Domain = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    TestName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Panel = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    SpecimenInfo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CollectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResultedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    NumericResult = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    TextResult = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    ReferenceRange = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AbnormalFlag = table.Column<bool>(type: "boolean", nullable: false),
                    CriticalFlag = table.Column<bool>(type: "boolean", nullable: false),
                    Interpretation = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PerformingLaboratory = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    VerifiedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Comments = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CorrectsResultId = table.Column<Guid>(type: "uuid", nullable: true),
                    CriticalAcknowledgedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CriticalAcknowledgedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_LaboratoryResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LaboratoryResults_AppUsers_CriticalAcknowledgedBy",
                        column: x => x.CriticalAcknowledgedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LaboratoryResults_AppUsers_VerifiedBy",
                        column: x => x.VerifiedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LaboratoryResults_ClinicalOrders_ClinicalOrderId",
                        column: x => x.ClinicalOrderId,
                        principalSchema: "emr",
                        principalTable: "ClinicalOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LaboratoryResults_LaboratoryResults_CorrectsResultId",
                        column: x => x.CorrectsResultId,
                        principalSchema: "emr",
                        principalTable: "LaboratoryResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LaboratoryResults_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PathologyReports",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClinicalOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    SpecimenDescription = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CollectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    GrossDescription = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    MicroscopicDescription = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Diagnosis = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    FinalInterpretation = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PathologistId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ReportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PathologyReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PathologyReports_AppUsers_PathologistId",
                        column: x => x.PathologistId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PathologyReports_ClinicalOrders_ClinicalOrderId",
                        column: x => x.ClinicalOrderId,
                        principalSchema: "emr",
                        principalTable: "ClinicalOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PathologyReports_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PathologyReportAmendments",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PathologyReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    AmendedText = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    AmendedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    AmendedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_PathologyReportAmendments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PathologyReportAmendments_AppUsers_AmendedBy",
                        column: x => x.AmendedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PathologyReportAmendments_PathologyReports_PathologyReportId",
                        column: x => x.PathologyReportId,
                        principalSchema: "emr",
                        principalTable: "PathologyReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalOrders_EncounterId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalOrders_IsDeleted",
                schema: "emr",
                table: "ClinicalOrders",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalOrders_OrderingProviderId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "OrderingProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalOrders_PatientId_Status",
                schema: "emr",
                table: "ClinicalOrders",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalOrders_RelatedDiagnosisId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "RelatedDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_ImagingStudies_ClinicalOrderId",
                schema: "emr",
                table: "ImagingStudies",
                column: "ClinicalOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ImagingStudies_EncounterId",
                schema: "emr",
                table: "ImagingStudies",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_ImagingStudies_IsDeleted",
                schema: "emr",
                table: "ImagingStudies",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ImagingStudies_OrderingProviderId",
                schema: "emr",
                table: "ImagingStudies",
                column: "OrderingProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_ImagingStudies_PatientId_Status",
                schema: "emr",
                table: "ImagingStudies",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ImagingStudies_RadiologistId",
                schema: "emr",
                table: "ImagingStudies",
                column: "RadiologistId");

            migrationBuilder.CreateIndex(
                name: "IX_ImagingStudies_RelatedDiagnosisId",
                schema: "emr",
                table: "ImagingStudies",
                column: "RelatedDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_LaboratoryResults_ClinicalOrderId",
                schema: "emr",
                table: "LaboratoryResults",
                column: "ClinicalOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_LaboratoryResults_CorrectsResultId",
                schema: "emr",
                table: "LaboratoryResults",
                column: "CorrectsResultId");

            migrationBuilder.CreateIndex(
                name: "IX_LaboratoryResults_CriticalAcknowledgedBy",
                schema: "emr",
                table: "LaboratoryResults",
                column: "CriticalAcknowledgedBy");

            migrationBuilder.CreateIndex(
                name: "IX_LaboratoryResults_IsDeleted",
                schema: "emr",
                table: "LaboratoryResults",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_LaboratoryResults_PatientId_Status",
                schema: "emr",
                table: "LaboratoryResults",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_LaboratoryResults_VerifiedBy",
                schema: "emr",
                table: "LaboratoryResults",
                column: "VerifiedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PathologyReportAmendments_AmendedBy",
                schema: "emr",
                table: "PathologyReportAmendments",
                column: "AmendedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PathologyReportAmendments_IsDeleted",
                schema: "emr",
                table: "PathologyReportAmendments",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PathologyReportAmendments_PathologyReportId",
                schema: "emr",
                table: "PathologyReportAmendments",
                column: "PathologyReportId");

            migrationBuilder.CreateIndex(
                name: "IX_PathologyReports_ClinicalOrderId",
                schema: "emr",
                table: "PathologyReports",
                column: "ClinicalOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PathologyReports_IsDeleted",
                schema: "emr",
                table: "PathologyReports",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PathologyReports_PathologistId",
                schema: "emr",
                table: "PathologyReports",
                column: "PathologistId");

            migrationBuilder.CreateIndex(
                name: "IX_PathologyReports_PatientId_Status",
                schema: "emr",
                table: "PathologyReports",
                columns: new[] { "PatientId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImagingStudies",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "LaboratoryResults",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "PathologyReportAmendments",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "PathologyReports",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "ClinicalOrders",
                schema: "emr");
        }
    }
}
