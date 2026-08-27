using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAdtAndClinicalDomains : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FollowUps",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    SpecialtyItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Specialty = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RecommendedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ResponsibleProviderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Instructions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AppointmentReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_FollowUps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FollowUps_AppUsers_ResponsibleProviderId",
                        column: x => x.ResponsibleProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FollowUps_ClinicalCatalogItems_SpecialtyItemId",
                        column: x => x.SpecialtyItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FollowUps_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FollowUps_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Immunizations",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    VaccineItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    VaccineName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    DoseNumber = table.Column<int>(type: "integer", nullable: true),
                    Dose = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RouteItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Route = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Site = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AdministeredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Manufacturer = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    BatchNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    NextDoseDueOn = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_Immunizations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Immunizations_AppUsers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Immunizations_ClinicalCatalogItems_RouteItemId",
                        column: x => x.RouteItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Immunizations_ClinicalCatalogItems_VaccineItemId",
                        column: x => x.VaccineItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Immunizations_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicationAdministrations",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Dose = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Route = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ScheduledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AdministeredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AdministeredBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    NotGivenReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    NotGivenReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_MedicationAdministrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationAdministrations_ClinicalCatalogItems_NotGivenReas~",
                        column: x => x.NotGivenReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationAdministrations_MedicationOrders_MedicationOrderId",
                        column: x => x.MedicationOrderId,
                        principalSchema: "emr",
                        principalTable: "MedicationOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationAdministrations_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PatientConsents",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConsentTypeItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConsentTypeName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    GivenBy = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    GuardianName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ConsentedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    WitnessName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SignatureReference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    WithdrawnAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PatientConsents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientConsents_AppUsers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientConsents_ClinicalCatalogItems_ConsentTypeItemId",
                        column: x => x.ConsentTypeItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientConsents_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientConsents_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PatientDevices",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeviceTypeItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    DeviceTypeName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Manufacturer = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Model = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SerialNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ImplantedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    ImplantLocation = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    AnatomicalStructureId = table.Column<Guid>(type: "uuid", nullable: true),
                    SurgeonId = table.Column<Guid>(type: "uuid", nullable: true),
                    RemovedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    RemovalReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_PatientDevices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientDevices_AnatomicalStructures_AnatomicalStructureId",
                        column: x => x.AnatomicalStructureId,
                        principalSchema: "emr",
                        principalTable: "AnatomicalStructures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientDevices_AppUsers_SurgeonId",
                        column: x => x.SurgeonId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientDevices_ClinicalCatalogItems_DeviceTypeItemId",
                        column: x => x.DeviceTypeItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientDevices_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProcedureRecords",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    ClinicalOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProcedureDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProcedureName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    IndicationDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    Indication = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PerformedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Assistants = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Findings = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Complications = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Outcome = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    MaterialsUsed = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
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
                    table.PrimaryKey("PK_ProcedureRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProcedureRecords_AppUsers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcedureRecords_ClinicalOrders_ClinicalOrderId",
                        column: x => x.ClinicalOrderId,
                        principalSchema: "emr",
                        principalTable: "ClinicalOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcedureRecords_DiagnosisDefinitions_IndicationDiagnosisId",
                        column: x => x.IndicationDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "DiagnosisDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcedureRecords_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcedureRecords_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcedureRecords_ProcedureDefinitions_ProcedureDefinitionId",
                        column: x => x.ProcedureDefinitionId,
                        principalSchema: "emr",
                        principalTable: "ProcedureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TriageAssessments",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    AcuityLevel = table.Column<int>(type: "integer", nullable: false),
                    PresentingComplaintItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    PresentingComplaint = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PainScore = table.Column<int>(type: "integer", nullable: true),
                    ConsciousnessLevelItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConsciousnessLevel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ImmediateRisks = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    IsolationRequired = table.Column<bool>(type: "boolean", nullable: false),
                    IsolationReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    VitalSignsId = table.Column<Guid>(type: "uuid", nullable: true),
                    TriagedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    TriagedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_TriageAssessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TriageAssessments_AppUsers_TriagedBy",
                        column: x => x.TriagedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TriageAssessments_ClinicalCatalogItems_ConsciousnessLevelIt~",
                        column: x => x.ConsciousnessLevelItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TriageAssessments_ClinicalCatalogItems_PresentingComplaintI~",
                        column: x => x.PresentingComplaintItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TriageAssessments_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TriageAssessments_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TriageAssessments_VitalSigns_VitalSignsId",
                        column: x => x.VitalSignsId,
                        principalSchema: "emr",
                        principalTable: "VitalSigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Wards",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_Wards", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Rooms",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WardId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_Rooms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Rooms_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "emr",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Beds",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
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
                    table.PrimaryKey("PK_Beds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Beds_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalSchema: "emr",
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Admissions",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    AdmissionType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Source = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    AdmittingProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ResponsibleProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmittingDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    AdmittingDiagnosisText = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    WardId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    BedId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PlannedDischargeAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DischargedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DischargeDisposition = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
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
                    table.PrimaryKey("PK_Admissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Admissions_AppUsers_AdmittingProviderId",
                        column: x => x.AdmittingProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_AppUsers_ResponsibleProviderId",
                        column: x => x.ResponsibleProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Beds_BedId",
                        column: x => x.BedId,
                        principalSchema: "emr",
                        principalTable: "Beds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_DiagnosisDefinitions_AdmittingDiagnosisId",
                        column: x => x.AdmittingDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "DiagnosisDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalSchema: "emr",
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Admissions_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "emr",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AdmissionTransfers",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    TransferType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    FromWardId = table.Column<Guid>(type: "uuid", nullable: true),
                    FromRoomId = table.Column<Guid>(type: "uuid", nullable: true),
                    FromBedId = table.Column<Guid>(type: "uuid", nullable: true),
                    ToWardId = table.Column<Guid>(type: "uuid", nullable: true),
                    ToRoomId = table.Column<Guid>(type: "uuid", nullable: true),
                    ToBedId = table.Column<Guid>(type: "uuid", nullable: true),
                    FromProviderId = table.Column<Guid>(type: "uuid", nullable: true),
                    ToProviderId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TransferredBy = table.Column<Guid>(type: "uuid", nullable: false),
                    TransferredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_AdmissionTransfers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdmissionTransfers_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalSchema: "emr",
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionTransfers_ClinicalCatalogItems_ReasonItemId",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionTransfers_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DischargeSummaries",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    AdmissionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AdmissionDiagnosisText = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FinalDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    FinalDiagnosisText = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RelevantHistory = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    KeyFindings = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ProceduresSummary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    SurgerySummary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    LaboratorySummary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    RadiologySummary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    HospitalCourse = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    ConditionAtDischarge = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DischargeMedications = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    FollowUpInstructions = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Diet = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Activity = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    WarningSigns = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PreparedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    PreparedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FinalizedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    FinalizedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_DischargeSummaries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DischargeSummaries_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalSchema: "emr",
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DischargeSummaries_AppUsers_FinalizedBy",
                        column: x => x.FinalizedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DischargeSummaries_AppUsers_PreparedBy",
                        column: x => x.PreparedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DischargeSummaries_DiagnosisDefinitions_FinalDiagnosisId",
                        column: x => x.FinalDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "DiagnosisDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DischargeSummaries_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DischargeSummaries_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_AdmittingDiagnosisId",
                schema: "emr",
                table: "Admissions",
                column: "AdmittingDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_AdmittingProviderId",
                schema: "emr",
                table: "Admissions",
                column: "AdmittingProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_BedId",
                schema: "emr",
                table: "Admissions",
                column: "BedId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_EncounterId",
                schema: "emr",
                table: "Admissions",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_IsDeleted",
                schema: "emr",
                table: "Admissions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_PatientId_Status",
                schema: "emr",
                table: "Admissions",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ResponsibleProviderId",
                schema: "emr",
                table: "Admissions",
                column: "ResponsibleProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_RoomId",
                schema: "emr",
                table: "Admissions",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_WardId",
                schema: "emr",
                table: "Admissions",
                column: "WardId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionTransfers_AdmissionId",
                schema: "emr",
                table: "AdmissionTransfers",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionTransfers_IsDeleted",
                schema: "emr",
                table: "AdmissionTransfers",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionTransfers_PatientId",
                schema: "emr",
                table: "AdmissionTransfers",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionTransfers_ReasonItemId",
                schema: "emr",
                table: "AdmissionTransfers",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Beds_IsDeleted",
                schema: "emr",
                table: "Beds",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Beds_RoomId_Code",
                schema: "emr",
                table: "Beds",
                columns: new[] { "RoomId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DischargeSummaries_AdmissionId",
                schema: "emr",
                table: "DischargeSummaries",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_DischargeSummaries_EncounterId",
                schema: "emr",
                table: "DischargeSummaries",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_DischargeSummaries_FinalDiagnosisId",
                schema: "emr",
                table: "DischargeSummaries",
                column: "FinalDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_DischargeSummaries_FinalizedBy",
                schema: "emr",
                table: "DischargeSummaries",
                column: "FinalizedBy");

            migrationBuilder.CreateIndex(
                name: "IX_DischargeSummaries_IsDeleted",
                schema: "emr",
                table: "DischargeSummaries",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DischargeSummaries_PatientId",
                schema: "emr",
                table: "DischargeSummaries",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_DischargeSummaries_PreparedBy",
                schema: "emr",
                table: "DischargeSummaries",
                column: "PreparedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FollowUps_EncounterId",
                schema: "emr",
                table: "FollowUps",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_FollowUps_IsDeleted",
                schema: "emr",
                table: "FollowUps",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_FollowUps_PatientId_Status",
                schema: "emr",
                table: "FollowUps",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_FollowUps_ResponsibleProviderId",
                schema: "emr",
                table: "FollowUps",
                column: "ResponsibleProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_FollowUps_SpecialtyItemId",
                schema: "emr",
                table: "FollowUps",
                column: "SpecialtyItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Immunizations_IsDeleted",
                schema: "emr",
                table: "Immunizations",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Immunizations_PatientId",
                schema: "emr",
                table: "Immunizations",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_Immunizations_ProviderId",
                schema: "emr",
                table: "Immunizations",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_Immunizations_RouteItemId",
                schema: "emr",
                table: "Immunizations",
                column: "RouteItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Immunizations_VaccineItemId",
                schema: "emr",
                table: "Immunizations",
                column: "VaccineItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationAdministrations_IsDeleted",
                schema: "emr",
                table: "MedicationAdministrations",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationAdministrations_MedicationOrderId",
                schema: "emr",
                table: "MedicationAdministrations",
                column: "MedicationOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationAdministrations_NotGivenReasonItemId",
                schema: "emr",
                table: "MedicationAdministrations",
                column: "NotGivenReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationAdministrations_PatientId_Status",
                schema: "emr",
                table: "MedicationAdministrations",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientConsents_ConsentTypeItemId",
                schema: "emr",
                table: "PatientConsents",
                column: "ConsentTypeItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientConsents_EncounterId",
                schema: "emr",
                table: "PatientConsents",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientConsents_IsDeleted",
                schema: "emr",
                table: "PatientConsents",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientConsents_PatientId_Status",
                schema: "emr",
                table: "PatientConsents",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientConsents_ProviderId",
                schema: "emr",
                table: "PatientConsents",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientDevices_AnatomicalStructureId",
                schema: "emr",
                table: "PatientDevices",
                column: "AnatomicalStructureId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientDevices_DeviceTypeItemId",
                schema: "emr",
                table: "PatientDevices",
                column: "DeviceTypeItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientDevices_IsDeleted",
                schema: "emr",
                table: "PatientDevices",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientDevices_PatientId",
                schema: "emr",
                table: "PatientDevices",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientDevices_SurgeonId",
                schema: "emr",
                table: "PatientDevices",
                column: "SurgeonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureRecords_ClinicalOrderId",
                schema: "emr",
                table: "ProcedureRecords",
                column: "ClinicalOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureRecords_EncounterId",
                schema: "emr",
                table: "ProcedureRecords",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureRecords_IndicationDiagnosisId",
                schema: "emr",
                table: "ProcedureRecords",
                column: "IndicationDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureRecords_IsDeleted",
                schema: "emr",
                table: "ProcedureRecords",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureRecords_PatientId",
                schema: "emr",
                table: "ProcedureRecords",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureRecords_ProcedureDefinitionId",
                schema: "emr",
                table: "ProcedureRecords",
                column: "ProcedureDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureRecords_ProviderId",
                schema: "emr",
                table: "ProcedureRecords",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_IsDeleted",
                schema: "emr",
                table: "Rooms",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_WardId_Code",
                schema: "emr",
                table: "Rooms",
                columns: new[] { "WardId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TriageAssessments_ConsciousnessLevelItemId",
                schema: "emr",
                table: "TriageAssessments",
                column: "ConsciousnessLevelItemId");

            migrationBuilder.CreateIndex(
                name: "IX_TriageAssessments_EncounterId",
                schema: "emr",
                table: "TriageAssessments",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_TriageAssessments_IsDeleted",
                schema: "emr",
                table: "TriageAssessments",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_TriageAssessments_PatientId_EncounterId",
                schema: "emr",
                table: "TriageAssessments",
                columns: new[] { "PatientId", "EncounterId" });

            migrationBuilder.CreateIndex(
                name: "IX_TriageAssessments_PresentingComplaintItemId",
                schema: "emr",
                table: "TriageAssessments",
                column: "PresentingComplaintItemId");

            migrationBuilder.CreateIndex(
                name: "IX_TriageAssessments_TriagedBy",
                schema: "emr",
                table: "TriageAssessments",
                column: "TriagedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TriageAssessments_VitalSignsId",
                schema: "emr",
                table: "TriageAssessments",
                column: "VitalSignsId");

            migrationBuilder.CreateIndex(
                name: "IX_Wards_Code",
                schema: "emr",
                table: "Wards",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Wards_IsDeleted",
                schema: "emr",
                table: "Wards",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdmissionTransfers",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "DischargeSummaries",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "FollowUps",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Immunizations",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "MedicationAdministrations",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "PatientConsents",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "PatientDevices",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "ProcedureRecords",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "TriageAssessments",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Admissions",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Beds",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Rooms",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Wards",
                schema: "emr");
        }
    }
}
