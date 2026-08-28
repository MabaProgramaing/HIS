using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderSetsAndSurgery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Amendments",
                schema: "emr",
                table: "DischargeSummaries",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReturnedForChangesReason",
                schema: "emr",
                table: "DischargeSummaries",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                schema: "emr",
                table: "DischargeSummaries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedBy",
                schema: "emr",
                table: "DischargeSummaries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SubmittedForReviewAt",
                schema: "emr",
                table: "DischargeSummaries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubmittedForReviewBy",
                schema: "emr",
                table: "DischargeSummaries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ClinicianOrderFavourites",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClinicianId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    LabTestDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    RadiologyStudyDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProcedureDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    OrderableName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    DefaultPriority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DefaultInstructions = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_ClinicianOrderFavourites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicianOrderFavourites_AppUsers_ClinicianId",
                        column: x => x.ClinicianId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClinicianOrderFavourites_LabTestDefinitions_LabTestDefiniti~",
                        column: x => x.LabTestDefinitionId,
                        principalSchema: "emr",
                        principalTable: "LabTestDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicianOrderFavourites_ProcedureDefinitions_ProcedureDefi~",
                        column: x => x.ProcedureDefinitionId,
                        principalSchema: "emr",
                        principalTable: "ProcedureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicianOrderFavourites_RadiologyStudyDefinitions_Radiolog~",
                        column: x => x.RadiologyStudyDefinitionId,
                        principalSchema: "emr",
                        principalTable: "RadiologyStudyDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderSets",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SpecialtyItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Specialty = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    IndicationDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    Indication = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SupersedesOrderSetId = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RetiredBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RetiredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_OrderSets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderSets_ClinicalCatalogItems_SpecialtyItemId",
                        column: x => x.SpecialtyItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderSets_DiagnosisDefinitions_IndicationDiagnosisId",
                        column: x => x.IndicationDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "DiagnosisDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderSets_OrderSets_SupersedesOrderSetId",
                        column: x => x.SupersedesOrderSetId,
                        principalSchema: "emr",
                        principalTable: "OrderSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SurgeryCases",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    PlannedProcedureDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    PlannedProcedureName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    PreOperativeDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    PreOperativeDiagnosisText = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PrimarySurgeonId = table.Column<Guid>(type: "uuid", nullable: false),
                    Assistants = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Laterality = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AnatomicalSiteItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnatomicalSite = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ScheduledFor = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TheatreLocation = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ConsentId = table.Column<Guid>(type: "uuid", nullable: true),
                    SafetyChecklistCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    PreOperativeAssessment = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    AsaClassificationItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    AsaClassification = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PreOperativeRisks = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PerformedProcedureDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    PerformedProcedureName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    OperativeFindings = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ImplantsUsed = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    MaterialsUsed = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    EstimatedBloodLoss = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IntraOperativeComplications = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PostOperativeDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    PostOperativeDiagnosisText = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RecoveryNotes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    PostOperativeInstructions = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Outcome = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    OperativeReport = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: true),
                    ReportSignedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReportSignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_SurgeryCases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalSchema: "emr",
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_AppUsers_PrimarySurgeonId",
                        column: x => x.PrimarySurgeonId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_ClinicalCatalogItems_AnatomicalSiteItemId",
                        column: x => x.AnatomicalSiteItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_ClinicalCatalogItems_AsaClassificationItemId",
                        column: x => x.AsaClassificationItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_DiagnosisDefinitions_PostOperativeDiagnosisId",
                        column: x => x.PostOperativeDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "DiagnosisDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_DiagnosisDefinitions_PreOperativeDiagnosisId",
                        column: x => x.PreOperativeDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "DiagnosisDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_PatientConsents_ConsentId",
                        column: x => x.ConsentId,
                        principalSchema: "emr",
                        principalTable: "PatientConsents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_ProcedureDefinitions_PerformedProcedureDefinit~",
                        column: x => x.PerformedProcedureDefinitionId,
                        principalSchema: "emr",
                        principalTable: "ProcedureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SurgeryCases_ProcedureDefinitions_PlannedProcedureDefinitio~",
                        column: x => x.PlannedProcedureDefinitionId,
                        principalSchema: "emr",
                        principalTable: "ProcedureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderSetItems",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderSetId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    LabTestDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    RadiologyStudyDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProcedureDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    OrderableName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    DefaultPriority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    DefaultInstructions = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    SelectedByDefault = table.Column<bool>(type: "boolean", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_OrderSetItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderSetItems_LabTestDefinitions_LabTestDefinitionId",
                        column: x => x.LabTestDefinitionId,
                        principalSchema: "emr",
                        principalTable: "LabTestDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderSetItems_OrderSets_OrderSetId",
                        column: x => x.OrderSetId,
                        principalSchema: "emr",
                        principalTable: "OrderSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderSetItems_ProcedureDefinitions_ProcedureDefinitionId",
                        column: x => x.ProcedureDefinitionId,
                        principalSchema: "emr",
                        principalTable: "ProcedureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderSetItems_RadiologyStudyDefinitions_RadiologyStudyDefin~",
                        column: x => x.RadiologyStudyDefinitionId,
                        principalSchema: "emr",
                        principalTable: "RadiologyStudyDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnaesthesiaRecords",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SurgeryCaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnaesthetistId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnaesthesiaType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AsaClassificationItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    AsaClassification = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    AirwayAssessmentItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    AirwayAssessment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RelevantHistory = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    FastingStatus = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AnaesthesiaPlan = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    IdentifiedRisks = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MonitoringUsed = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RecoveryNotes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    AldreteScore = table.Column<int>(type: "integer", nullable: true),
                    PostAnaestheticInstructions = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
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
                    table.PrimaryKey("PK_AnaesthesiaRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnaesthesiaRecords_AppUsers_AnaesthetistId",
                        column: x => x.AnaesthetistId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnaesthesiaRecords_ClinicalCatalogItems_AirwayAssessmentIte~",
                        column: x => x.AirwayAssessmentItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnaesthesiaRecords_ClinicalCatalogItems_AsaClassificationIt~",
                        column: x => x.AsaClassificationItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnaesthesiaRecords_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnaesthesiaRecords_SurgeryCases_SurgeryCaseId",
                        column: x => x.SurgeryCaseId,
                        principalSchema: "emr",
                        principalTable: "SurgeryCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AnaesthesiaEvents",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AnaesthesiaRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    MedicationDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    Dose = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Route = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    HeartRate = table.Column<int>(type: "integer", nullable: true),
                    SystolicBloodPressure = table.Column<int>(type: "integer", nullable: true),
                    DiastolicBloodPressure = table.Column<int>(type: "integer", nullable: true),
                    OxygenSaturation = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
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
                    table.PrimaryKey("PK_AnaesthesiaEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnaesthesiaEvents_AnaesthesiaRecords_AnaesthesiaRecordId",
                        column: x => x.AnaesthesiaRecordId,
                        principalSchema: "emr",
                        principalTable: "AnaesthesiaRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AnaesthesiaEvents_MedicationDefinitions_MedicationDefinitio~",
                        column: x => x.MedicationDefinitionId,
                        principalSchema: "emr",
                        principalTable: "MedicationDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaEvents_AnaesthesiaRecordId_OccurredAt",
                schema: "emr",
                table: "AnaesthesiaEvents",
                columns: new[] { "AnaesthesiaRecordId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaEvents_IsDeleted",
                schema: "emr",
                table: "AnaesthesiaEvents",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaEvents_MedicationDefinitionId",
                schema: "emr",
                table: "AnaesthesiaEvents",
                column: "MedicationDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaRecords_AirwayAssessmentItemId",
                schema: "emr",
                table: "AnaesthesiaRecords",
                column: "AirwayAssessmentItemId");

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaRecords_AnaesthetistId",
                schema: "emr",
                table: "AnaesthesiaRecords",
                column: "AnaesthetistId");

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaRecords_AsaClassificationItemId",
                schema: "emr",
                table: "AnaesthesiaRecords",
                column: "AsaClassificationItemId");

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaRecords_IsDeleted",
                schema: "emr",
                table: "AnaesthesiaRecords",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaRecords_PatientId",
                schema: "emr",
                table: "AnaesthesiaRecords",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaRecords_SurgeryCaseId",
                schema: "emr",
                table: "AnaesthesiaRecords",
                column: "SurgeryCaseId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClinicianOrderFavourites_ClinicianId_OrderType_OrderableName",
                schema: "emr",
                table: "ClinicianOrderFavourites",
                columns: new[] { "ClinicianId", "OrderType", "OrderableName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClinicianOrderFavourites_IsDeleted",
                schema: "emr",
                table: "ClinicianOrderFavourites",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicianOrderFavourites_LabTestDefinitionId",
                schema: "emr",
                table: "ClinicianOrderFavourites",
                column: "LabTestDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicianOrderFavourites_ProcedureDefinitionId",
                schema: "emr",
                table: "ClinicianOrderFavourites",
                column: "ProcedureDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicianOrderFavourites_RadiologyStudyDefinitionId",
                schema: "emr",
                table: "ClinicianOrderFavourites",
                column: "RadiologyStudyDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSetItems_IsDeleted",
                schema: "emr",
                table: "OrderSetItems",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSetItems_LabTestDefinitionId",
                schema: "emr",
                table: "OrderSetItems",
                column: "LabTestDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSetItems_OrderSetId_DisplayOrder",
                schema: "emr",
                table: "OrderSetItems",
                columns: new[] { "OrderSetId", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSetItems_ProcedureDefinitionId",
                schema: "emr",
                table: "OrderSetItems",
                column: "ProcedureDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSetItems_RadiologyStudyDefinitionId",
                schema: "emr",
                table: "OrderSetItems",
                column: "RadiologyStudyDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSets_IndicationDiagnosisId",
                schema: "emr",
                table: "OrderSets",
                column: "IndicationDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSets_IsDeleted",
                schema: "emr",
                table: "OrderSets",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSets_Name_Version",
                schema: "emr",
                table: "OrderSets",
                columns: new[] { "Name", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderSets_SpecialtyItemId",
                schema: "emr",
                table: "OrderSets",
                column: "SpecialtyItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSets_Status",
                schema: "emr",
                table: "OrderSets",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSets_SupersedesOrderSetId",
                schema: "emr",
                table: "OrderSets",
                column: "SupersedesOrderSetId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_AdmissionId",
                schema: "emr",
                table: "SurgeryCases",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_AnatomicalSiteItemId",
                schema: "emr",
                table: "SurgeryCases",
                column: "AnatomicalSiteItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_AsaClassificationItemId",
                schema: "emr",
                table: "SurgeryCases",
                column: "AsaClassificationItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_ConsentId",
                schema: "emr",
                table: "SurgeryCases",
                column: "ConsentId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_EncounterId",
                schema: "emr",
                table: "SurgeryCases",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_IsDeleted",
                schema: "emr",
                table: "SurgeryCases",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_PatientId_ScheduledFor",
                schema: "emr",
                table: "SurgeryCases",
                columns: new[] { "PatientId", "ScheduledFor" });

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_PerformedProcedureDefinitionId",
                schema: "emr",
                table: "SurgeryCases",
                column: "PerformedProcedureDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_PlannedProcedureDefinitionId",
                schema: "emr",
                table: "SurgeryCases",
                column: "PlannedProcedureDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_PostOperativeDiagnosisId",
                schema: "emr",
                table: "SurgeryCases",
                column: "PostOperativeDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_PreOperativeDiagnosisId",
                schema: "emr",
                table: "SurgeryCases",
                column: "PreOperativeDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_PrimarySurgeonId",
                schema: "emr",
                table: "SurgeryCases",
                column: "PrimarySurgeonId");

            migrationBuilder.CreateIndex(
                name: "IX_SurgeryCases_Status",
                schema: "emr",
                table: "SurgeryCases",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnaesthesiaEvents",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "ClinicianOrderFavourites",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "OrderSetItems",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "AnaesthesiaRecords",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "OrderSets",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "SurgeryCases",
                schema: "emr");

            migrationBuilder.DropColumn(
                name: "Amendments",
                schema: "emr",
                table: "DischargeSummaries");

            migrationBuilder.DropColumn(
                name: "ReturnedForChangesReason",
                schema: "emr",
                table: "DischargeSummaries");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                schema: "emr",
                table: "DischargeSummaries");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                schema: "emr",
                table: "DischargeSummaries");

            migrationBuilder.DropColumn(
                name: "SubmittedForReviewAt",
                schema: "emr",
                table: "DischargeSummaries");

            migrationBuilder.DropColumn(
                name: "SubmittedForReviewBy",
                schema: "emr",
                table: "DischargeSummaries");
        }
    }
}
