using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClinicalDocumentationAndAllergiesVitalsAssessments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Allergies",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Allergen = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ReactionDescription = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Criticality = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    VerificationStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OnsetDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RecordedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_Allergies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Allergies_AppUsers_RecordedBy",
                        column: x => x.RecordedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Allergies_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnatomicalStructures",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AnatomicalSystem = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AnatomicalRegion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SupportsLaterality = table.Column<bool>(type: "boolean", nullable: false),
                    ParentStructureId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_AnatomicalStructures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnatomicalStructures_AnatomicalStructures_ParentStructureId",
                        column: x => x.ParentStructureId,
                        principalSchema: "emr",
                        principalTable: "AnatomicalStructures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Assessments",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssessmentType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Score = table.Column<decimal>(type: "numeric(9,2)", precision: 9, scale: 2, nullable: true),
                    Interpretation = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Findings = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AssessedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    AssessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_Assessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Assessments_AppUsers_AssessedBy",
                        column: x => x.AssessedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Assessments_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Assessments_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClinicalNoteTemplates",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NoteType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Specialty = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Department = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RequiresCosignature = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_ClinicalNoteTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VitalSigns",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TemperatureCelsius = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    SystolicBloodPressure = table.Column<int>(type: "integer", nullable: true),
                    DiastolicBloodPressure = table.Column<int>(type: "integer", nullable: true),
                    HeartRate = table.Column<int>(type: "integer", nullable: true),
                    RespiratoryRate = table.Column<int>(type: "integer", nullable: true),
                    OxygenSaturation = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    WeightKg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    HeightCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    PainScore = table.Column<int>(type: "integer", nullable: true),
                    BloodGlucose = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    ConsciousnessScore = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RecordedBy = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_VitalSigns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VitalSigns_AppUsers_RecordedBy",
                        column: x => x.RecordedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VitalSigns_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VitalSigns_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnatomicalFindings",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnatomicalStructureId = table.Column<Guid>(type: "uuid", nullable: false),
                    Laterality = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Position = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Surface = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Depth = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    FindingCategory = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FindingType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ClinicianNotes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ClinicalStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    VerificationStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CodeSystem = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CodeDisplay = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CodeSystemVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    SuspectedDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConfirmedDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    OnsetDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ResolutionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Author = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_AnatomicalFindings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnatomicalFindings_AnatomicalStructures_AnatomicalStructure~",
                        column: x => x.AnatomicalStructureId,
                        principalSchema: "emr",
                        principalTable: "AnatomicalStructures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnatomicalFindings_AppUsers_Author",
                        column: x => x.Author,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnatomicalFindings_Diagnoses_ConfirmedDiagnosisId",
                        column: x => x.ConfirmedDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "Diagnoses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnatomicalFindings_Diagnoses_SuspectedDiagnosisId",
                        column: x => x.SuspectedDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "Diagnoses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnatomicalFindings_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnatomicalFindings_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClinicalNoteTemplateVersions",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClinicalNoteTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    FieldDefinitionsJson = table.Column<string>(type: "text", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_ClinicalNoteTemplateVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicalNoteTemplateVersions_ClinicalNoteTemplates_Clinical~",
                        column: x => x.ClinicalNoteTemplateId,
                        principalSchema: "emr",
                        principalTable: "ClinicalNoteTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnatomicalAnnotations",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AnatomicalFindingId = table.Column<Guid>(type: "uuid", nullable: false),
                    BodyMapView = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CoordinateX = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: false),
                    CoordinateY = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: false),
                    RegionId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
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
                    table.PrimaryKey("PK_AnatomicalAnnotations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnatomicalAnnotations_AnatomicalFindings_AnatomicalFindingId",
                        column: x => x.AnatomicalFindingId,
                        principalSchema: "emr",
                        principalTable: "AnatomicalFindings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ClinicalNotes",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    NoteType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TemplateVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    NoteText = table.Column<string>(type: "text", nullable: false),
                    StructuredDataJson = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Author = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthoredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SignedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    SignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CosignedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CosignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EnteredInErrorReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_ClinicalNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicalNotes_AppUsers_Author",
                        column: x => x.Author,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalNotes_AppUsers_CosignedBy",
                        column: x => x.CosignedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalNotes_AppUsers_SignedBy",
                        column: x => x.SignedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalNotes_ClinicalNoteTemplateVersions_TemplateVersionId",
                        column: x => x.TemplateVersionId,
                        principalSchema: "emr",
                        principalTable: "ClinicalNoteTemplateVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalNotes_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalNotes_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClinicalNoteAmendments",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClinicalNoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    AmendmentType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AmendedText = table.Column<string>(type: "text", nullable: false),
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
                    table.PrimaryKey("PK_ClinicalNoteAmendments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicalNoteAmendments_AppUsers_AmendedBy",
                        column: x => x.AmendedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalNoteAmendments_ClinicalNotes_ClinicalNoteId",
                        column: x => x.ClinicalNoteId,
                        principalSchema: "emr",
                        principalTable: "ClinicalNotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Allergies_IsDeleted",
                schema: "emr",
                table: "Allergies",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Allergies_PatientId_Status",
                schema: "emr",
                table: "Allergies",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Allergies_RecordedBy",
                schema: "emr",
                table: "Allergies",
                column: "RecordedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalAnnotations_AnatomicalFindingId_BodyMapView",
                schema: "emr",
                table: "AnatomicalAnnotations",
                columns: new[] { "AnatomicalFindingId", "BodyMapView" });

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalAnnotations_IsDeleted",
                schema: "emr",
                table: "AnatomicalAnnotations",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalFindings_AnatomicalStructureId",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "AnatomicalStructureId");

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalFindings_Author",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "Author");

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalFindings_ConfirmedDiagnosisId",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "ConfirmedDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalFindings_EncounterId",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalFindings_IsDeleted",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalFindings_PatientId_AnatomicalStructureId",
                schema: "emr",
                table: "AnatomicalFindings",
                columns: new[] { "PatientId", "AnatomicalStructureId" });

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalFindings_SuspectedDiagnosisId",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "SuspectedDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalStructures_Code",
                schema: "emr",
                table: "AnatomicalStructures",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalStructures_IsDeleted",
                schema: "emr",
                table: "AnatomicalStructures",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalStructures_ParentStructureId",
                schema: "emr",
                table: "AnatomicalStructures",
                column: "ParentStructureId");

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_AssessedBy",
                schema: "emr",
                table: "Assessments",
                column: "AssessedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_EncounterId",
                schema: "emr",
                table: "Assessments",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_IsDeleted",
                schema: "emr",
                table: "Assessments",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_PatientId_AssessedAt",
                schema: "emr",
                table: "Assessments",
                columns: new[] { "PatientId", "AssessedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNoteAmendments_AmendedBy",
                schema: "emr",
                table: "ClinicalNoteAmendments",
                column: "AmendedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNoteAmendments_ClinicalNoteId",
                schema: "emr",
                table: "ClinicalNoteAmendments",
                column: "ClinicalNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNoteAmendments_IsDeleted",
                schema: "emr",
                table: "ClinicalNoteAmendments",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNotes_Author",
                schema: "emr",
                table: "ClinicalNotes",
                column: "Author");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNotes_CosignedBy",
                schema: "emr",
                table: "ClinicalNotes",
                column: "CosignedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNotes_EncounterId",
                schema: "emr",
                table: "ClinicalNotes",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNotes_IsDeleted",
                schema: "emr",
                table: "ClinicalNotes",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNotes_PatientId_AuthoredAt",
                schema: "emr",
                table: "ClinicalNotes",
                columns: new[] { "PatientId", "AuthoredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNotes_SignedBy",
                schema: "emr",
                table: "ClinicalNotes",
                column: "SignedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNotes_TemplateVersionId",
                schema: "emr",
                table: "ClinicalNotes",
                column: "TemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNoteTemplates_IsDeleted",
                schema: "emr",
                table: "ClinicalNoteTemplates",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNoteTemplates_NoteType",
                schema: "emr",
                table: "ClinicalNoteTemplates",
                column: "NoteType");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNoteTemplateVersions_ClinicalNoteTemplateId_Version~",
                schema: "emr",
                table: "ClinicalNoteTemplateVersions",
                columns: new[] { "ClinicalNoteTemplateId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNoteTemplateVersions_IsDeleted",
                schema: "emr",
                table: "ClinicalNoteTemplateVersions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_VitalSigns_EncounterId",
                schema: "emr",
                table: "VitalSigns",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_VitalSigns_IsDeleted",
                schema: "emr",
                table: "VitalSigns",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_VitalSigns_PatientId_RecordedAt",
                schema: "emr",
                table: "VitalSigns",
                columns: new[] { "PatientId", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_VitalSigns_RecordedBy",
                schema: "emr",
                table: "VitalSigns",
                column: "RecordedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Allergies",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "AnatomicalAnnotations",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Assessments",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "ClinicalNoteAmendments",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "VitalSigns",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "AnatomicalFindings",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "ClinicalNotes",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "AnatomicalStructures",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "ClinicalNoteTemplateVersions",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "ClinicalNoteTemplates",
                schema: "emr");
        }
    }
}
