using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHrEmployeeRelationsOccupationalHealth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DisciplinaryCases",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IncidentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Severity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    InvestigatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    HearingDate = table.Column<DateOnly>(type: "date", nullable: true),
                    HearingNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DecisionSummary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DecisionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClosureNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_DisciplinaryCases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DisciplinaryCases_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DisciplinaryCases_Employees_InvestigatorId",
                        column: x => x.InvestigatorId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExposureIncidents",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExposureType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IncidentDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    SourceDetails = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ImmediateActionTaken = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ReportedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AssessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AssessmentNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ProphylaxisGiven = table.Column<bool>(type: "boolean", nullable: false),
                    ProphylaxisDetails = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    WorkRestrictionApplied = table.Column<bool>(type: "boolean", nullable: false),
                    WorkRestrictionDetails = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    WorkRestrictionStartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    WorkRestrictionEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ClearedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClearedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClosureNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_ExposureIncidents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExposureIncidents_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Grievances",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsAnonymous = table.Column<bool>(type: "boolean", nullable: false),
                    AgainstEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    FiledDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ConfidentialityLevel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    InvestigatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    SlaDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EscalationReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    EscalatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResolutionOutcome = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ResolutionNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DismissalReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DismissedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsAppealed = table.Column<bool>(type: "boolean", nullable: false),
                    AppealReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AppealFiledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AppealOutcome = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AppealResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_Grievances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Grievances_Employees_AgainstEmployeeId",
                        column: x => x.AgainstEmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Grievances_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Grievances_Employees_InvestigatorId",
                        column: x => x.InvestigatorId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OccupationalHealthAssessments",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssessmentType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ScheduledDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ConductedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    FitnessStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    RestrictionDetails = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RestrictionStartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    RestrictionEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextAssessmentDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_OccupationalHealthAssessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OccupationalHealthAssessments_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VaccinationRecords",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    VaccineName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DoseNumber = table.Column<int>(type: "integer", nullable: false),
                    DateAdministered = table.Column<DateOnly>(type: "date", nullable: false),
                    AdministeredBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    BatchLotNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    TiterResult = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ImmunityStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    BoosterDueDate = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_VaccinationRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VaccinationRecords_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DisciplinaryActions",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActionType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    SuspensionStartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SuspensionEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    HrApprovedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    HrApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    HrRejectionReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AppealReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AppealFiledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AppealOutcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    AppealNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AppealResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_DisciplinaryActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DisciplinaryActions_DisciplinaryCases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "hr",
                        principalTable: "DisciplinaryCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExposureFollowUpTests",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ExposureIncidentId = table.Column<Guid>(type: "uuid", nullable: false),
                    TestType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TestDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Result = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_ExposureFollowUpTests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExposureFollowUpTests_ExposureIncidents_ExposureIncidentId",
                        column: x => x.ExposureIncidentId,
                        principalSchema: "hr",
                        principalTable: "ExposureIncidents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SafetyIncidents",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrgUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReportedByEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    InjuredEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    IncidentType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Severity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IncidentDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Location = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    LinkedExposureIncidentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    InvestigatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    RootCause = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CorrectiveActions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PreventiveActions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ActionsTakenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReturnToWorkDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClosureNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_SafetyIncidents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SafetyIncidents_Employees_InjuredEmployeeId",
                        column: x => x.InjuredEmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SafetyIncidents_Employees_InvestigatorId",
                        column: x => x.InvestigatorId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SafetyIncidents_Employees_ReportedByEmployeeId",
                        column: x => x.ReportedByEmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SafetyIncidents_ExposureIncidents_LinkedExposureIncidentId",
                        column: x => x.LinkedExposureIncidentId,
                        principalSchema: "hr",
                        principalTable: "ExposureIncidents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SafetyIncidents_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SafetyIncidents_OrgUnits_OrgUnitId",
                        column: x => x.OrgUnitId,
                        principalSchema: "hr",
                        principalTable: "OrgUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GrievanceInvestigationNotes",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GrievanceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Note = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    RecordedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_GrievanceInvestigationNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GrievanceInvestigationNotes_Grievances_GrievanceId",
                        column: x => x.GrievanceId,
                        principalSchema: "hr",
                        principalTable: "Grievances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DisciplinaryActions_CaseId",
                schema: "hr",
                table: "DisciplinaryActions",
                column: "CaseId");

            migrationBuilder.CreateIndex(
                name: "IX_DisciplinaryActions_IsDeleted",
                schema: "hr",
                table: "DisciplinaryActions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DisciplinaryCases_EmployeeId",
                schema: "hr",
                table: "DisciplinaryCases",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_DisciplinaryCases_InvestigatorId",
                schema: "hr",
                table: "DisciplinaryCases",
                column: "InvestigatorId");

            migrationBuilder.CreateIndex(
                name: "IX_DisciplinaryCases_IsDeleted",
                schema: "hr",
                table: "DisciplinaryCases",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DisciplinaryCases_Status",
                schema: "hr",
                table: "DisciplinaryCases",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ExposureFollowUpTests_ExposureIncidentId",
                schema: "hr",
                table: "ExposureFollowUpTests",
                column: "ExposureIncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_ExposureFollowUpTests_IsDeleted",
                schema: "hr",
                table: "ExposureFollowUpTests",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ExposureIncidents_EmployeeId",
                schema: "hr",
                table: "ExposureIncidents",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_ExposureIncidents_IsDeleted",
                schema: "hr",
                table: "ExposureIncidents",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ExposureIncidents_Status",
                schema: "hr",
                table: "ExposureIncidents",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_GrievanceInvestigationNotes_GrievanceId",
                schema: "hr",
                table: "GrievanceInvestigationNotes",
                column: "GrievanceId");

            migrationBuilder.CreateIndex(
                name: "IX_GrievanceInvestigationNotes_IsDeleted",
                schema: "hr",
                table: "GrievanceInvestigationNotes",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Grievances_AgainstEmployeeId",
                schema: "hr",
                table: "Grievances",
                column: "AgainstEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_Grievances_EmployeeId",
                schema: "hr",
                table: "Grievances",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_Grievances_InvestigatorId",
                schema: "hr",
                table: "Grievances",
                column: "InvestigatorId");

            migrationBuilder.CreateIndex(
                name: "IX_Grievances_IsDeleted",
                schema: "hr",
                table: "Grievances",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Grievances_Status",
                schema: "hr",
                table: "Grievances",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OccupationalHealthAssessments_EmployeeId",
                schema: "hr",
                table: "OccupationalHealthAssessments",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_OccupationalHealthAssessments_IsDeleted",
                schema: "hr",
                table: "OccupationalHealthAssessments",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OccupationalHealthAssessments_NextAssessmentDueDate",
                schema: "hr",
                table: "OccupationalHealthAssessments",
                column: "NextAssessmentDueDate");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyIncidents_FacilityId",
                schema: "hr",
                table: "SafetyIncidents",
                column: "FacilityId");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyIncidents_InjuredEmployeeId",
                schema: "hr",
                table: "SafetyIncidents",
                column: "InjuredEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyIncidents_InvestigatorId",
                schema: "hr",
                table: "SafetyIncidents",
                column: "InvestigatorId");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyIncidents_IsDeleted",
                schema: "hr",
                table: "SafetyIncidents",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyIncidents_LinkedExposureIncidentId",
                schema: "hr",
                table: "SafetyIncidents",
                column: "LinkedExposureIncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyIncidents_OrgUnitId",
                schema: "hr",
                table: "SafetyIncidents",
                column: "OrgUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyIncidents_ReportedByEmployeeId",
                schema: "hr",
                table: "SafetyIncidents",
                column: "ReportedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyIncidents_Status",
                schema: "hr",
                table: "SafetyIncidents",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_VaccinationRecords_BoosterDueDate",
                schema: "hr",
                table: "VaccinationRecords",
                column: "BoosterDueDate");

            migrationBuilder.CreateIndex(
                name: "IX_VaccinationRecords_EmployeeId",
                schema: "hr",
                table: "VaccinationRecords",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_VaccinationRecords_IsDeleted",
                schema: "hr",
                table: "VaccinationRecords",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DisciplinaryActions",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "ExposureFollowUpTests",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "GrievanceInvestigationNotes",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "OccupationalHealthAssessments",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "SafetyIncidents",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "VaccinationRecords",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "DisciplinaryCases",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "Grievances",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "ExposureIncidents",
                schema: "hr");
        }
    }
}
