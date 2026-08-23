using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "emr");

            migrationBuilder.CreateTable(
                name: "Patients",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Mrn = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MiddleName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DateOfBirth = table.Column<DateOnly>(type: "date", nullable: false),
                    BiologicalSex = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Gender = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    BloodType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PhoneNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    AddressLine = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NationalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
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
                    table.PrimaryKey("PK_Patients", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Sessions",
                schema: "shared",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AppUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    AuthenticatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastSeenAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AbsoluteExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    InitialClientIp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LastClientIp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    InitialUserAgent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    Browser = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    BrowserVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    OperatingSystem = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    OperatingSystemVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    DeviceType = table.Column<int>(type: "integer", nullable: false),
                    RevokedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevokedBy = table.Column<int>(type: "integer", nullable: true),
                    RevocationReason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    CompromisedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MfaCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    AuthenticationMethod = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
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
                    table.PrimaryKey("PK_Sessions", x => x.Id);
                });

            // Backfill: every pre-existing RefreshTokens row needs a matching Session row before the
            // FK constraint added at the end of this migration can be applied.
            //
            // A handful of RefreshTokens rows may still carry the all-zero FamilyId sentinel that
            // migration 20260823142255_AddLoginLockoutAndRefreshTokenFamily assigned as a default for
            // rows that pre-date the FamilyId column. Grouping those under one shared "session" would
            // incorrectly merge unrelated logins into a single fake session, so they're deleted
            // outright instead: with a 7-day refresh-token lifetime and this column having existed for
            // well under that on a freshly-built system, any such row is already dead weight, not
            // meaningful session history worth preserving.
            migrationBuilder.Sql(
                """
                DELETE FROM "shared"."RefreshTokens" WHERE "FamilyId" = '00000000-0000-0000-0000-000000000000';
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO "shared"."Sessions" (
                    "Id", "AppUserId", "Status", "AuthenticatedAtUtc", "LastSeenAtUtc", "AbsoluteExpiresAtUtc",
                    "InitialClientIp", "LastClientIp", "DeviceType", "RevokedAtUtc", "RevokedBy", "RevocationReason",
                    "MfaCompleted", "AuthenticationMethod", "CreatedAt", "IsDeleted", "RowVersion")
                SELECT
                    grp."FamilyId",
                    grp."AppUserId",
                    CASE WHEN grp."HasActiveToken" THEN 1 ELSE 2 END, -- SessionStatus.Active : SessionStatus.Revoked
                    grp."AuthenticatedAtUtc",
                    grp."LastSeenAtUtc",
                    grp."AbsoluteExpiresAtUtc",
                    grp."InitialClientIp",
                    grp."LastClientIp",
                    0, -- SessionDeviceType.Unknown: no device/browser history was ever captured pre-migration
                    CASE WHEN grp."HasActiveToken" THEN NULL ELSE grp."LastSeenAtUtc" END,
                    CASE WHEN grp."HasActiveToken" THEN NULL ELSE 3 END, -- SessionRevokedBy.System
                    CASE WHEN grp."HasActiveToken" THEN NULL
                         ELSE 'Migrated from legacy refresh-token-only session tracking; already inactive at migration time.' END,
                    false,
                    'password', -- best-effort default: MFA/passkey login methods post-date every pre-migration row
                    grp."AuthenticatedAtUtc",
                    false,
                    uuid_send(gen_random_uuid())
                FROM (
                    SELECT
                        rt."FamilyId",
                        (array_agg(rt."AppUserId"))[1] AS "AppUserId",
                        MIN(rt."CreatedAt") AS "AuthenticatedAtUtc",
                        MAX(rt."CreatedAt") AS "LastSeenAtUtc",
                        MAX(rt."ExpiresAt") AS "AbsoluteExpiresAtUtc",
                        (array_agg(rt."CreatedByIp" ORDER BY rt."CreatedAt" ASC))[1] AS "InitialClientIp",
                        (array_agg(rt."CreatedByIp" ORDER BY rt."CreatedAt" DESC))[1] AS "LastClientIp",
                        bool_or(rt."RevokedAt" IS NULL AND rt."ExpiresAt" > now()) AS "HasActiveToken"
                    FROM "shared"."RefreshTokens" rt
                    GROUP BY rt."FamilyId"
                ) grp;
                """);

            migrationBuilder.CreateTable(
                name: "Encounters",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ChiefComplaint = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Facility = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Department = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_Encounters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Encounters_AppUsers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Encounters_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FamilyHistoryEntries",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Relationship = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Condition = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CodeSystem = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CodeDisplay = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CodeSystemVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    AgeOfOnset = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("PK_FamilyHistoryEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FamilyHistoryEntries_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PastMedicalHistoryEntries",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Condition = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CodeSystem = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CodeDisplay = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CodeSystemVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    OnsetDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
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
                    table.PrimaryKey("PK_PastMedicalHistoryEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PastMedicalHistoryEntries_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SocialHistoryEntries",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Detail = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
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
                    table.PrimaryKey("PK_SocialHistoryEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SocialHistoryEntries_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClinicalTimelineEvents",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EventTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    SourceEntityType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SourceEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Facility = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Department = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_ClinicalTimelineEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicalTimelineEvents_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalTimelineEvents_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Problems",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CodeSystem = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CodeDisplay = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CodeSystemVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Chronicity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Certainty = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OnsetDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ResolvedDate = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_Problems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Problems_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Problems_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Diagnoses",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProblemId = table.Column<Guid>(type: "uuid", nullable: true),
                    CodeSystem = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CodeDisplay = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CodeSystemVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    ClinicalText = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    DiagnosisType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: true),
                    DiagnosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_Diagnoses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Diagnoses_AppUsers_ProviderId",
                        column: x => x.ProviderId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Diagnoses_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Diagnoses_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Diagnoses_Problems_ProblemId",
                        column: x => x.ProblemId,
                        principalSchema: "emr",
                        principalTable: "Problems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalTimelineEvents_EncounterId",
                schema: "emr",
                table: "ClinicalTimelineEvents",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalTimelineEvents_IsDeleted",
                schema: "emr",
                table: "ClinicalTimelineEvents",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalTimelineEvents_PatientId_EventTime",
                schema: "emr",
                table: "ClinicalTimelineEvents",
                columns: new[] { "PatientId", "EventTime" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalTimelineEvents_PatientId_EventType",
                schema: "emr",
                table: "ClinicalTimelineEvents",
                columns: new[] { "PatientId", "EventType" });

            migrationBuilder.CreateIndex(
                name: "IX_Diagnoses_EncounterId",
                schema: "emr",
                table: "Diagnoses",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_Diagnoses_IsDeleted",
                schema: "emr",
                table: "Diagnoses",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Diagnoses_PatientId_DiagnosedAt",
                schema: "emr",
                table: "Diagnoses",
                columns: new[] { "PatientId", "DiagnosedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Diagnoses_ProblemId",
                schema: "emr",
                table: "Diagnoses",
                column: "ProblemId");

            migrationBuilder.CreateIndex(
                name: "IX_Diagnoses_ProviderId",
                schema: "emr",
                table: "Diagnoses",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_Encounters_IsDeleted",
                schema: "emr",
                table: "Encounters",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Encounters_PatientId_StartedAt",
                schema: "emr",
                table: "Encounters",
                columns: new[] { "PatientId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Encounters_ProviderId",
                schema: "emr",
                table: "Encounters",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_FamilyHistoryEntries_IsDeleted",
                schema: "emr",
                table: "FamilyHistoryEntries",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_FamilyHistoryEntries_PatientId",
                schema: "emr",
                table: "FamilyHistoryEntries",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PastMedicalHistoryEntries_IsDeleted",
                schema: "emr",
                table: "PastMedicalHistoryEntries",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PastMedicalHistoryEntries_PatientId",
                schema: "emr",
                table: "PastMedicalHistoryEntries",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_IsDeleted",
                schema: "emr",
                table: "Patients",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_Mrn",
                schema: "emr",
                table: "Patients",
                column: "Mrn",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Patients_NationalId",
                schema: "emr",
                table: "Patients",
                column: "NationalId",
                unique: true,
                filter: "\"NationalId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Problems_EncounterId",
                schema: "emr",
                table: "Problems",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_Problems_IsDeleted",
                schema: "emr",
                table: "Problems",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Problems_PatientId_Status",
                schema: "emr",
                table: "Problems",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_AppUserId",
                schema: "shared",
                table: "Sessions",
                column: "AppUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_AppUserId_Status",
                schema: "shared",
                table: "Sessions",
                columns: new[] { "AppUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_IsDeleted",
                schema: "shared",
                table: "Sessions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SocialHistoryEntries_IsDeleted",
                schema: "emr",
                table: "SocialHistoryEntries",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SocialHistoryEntries_PatientId",
                schema: "emr",
                table: "SocialHistoryEntries",
                column: "PatientId");

            migrationBuilder.AddForeignKey(
                name: "FK_RefreshTokens_Sessions_FamilyId",
                schema: "shared",
                table: "RefreshTokens",
                column: "FamilyId",
                principalSchema: "shared",
                principalTable: "Sessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RefreshTokens_Sessions_FamilyId",
                schema: "shared",
                table: "RefreshTokens");

            migrationBuilder.DropTable(
                name: "ClinicalTimelineEvents",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Diagnoses",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "FamilyHistoryEntries",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "PastMedicalHistoryEntries",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Sessions",
                schema: "shared");

            migrationBuilder.DropTable(
                name: "SocialHistoryEntries",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Problems",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Encounters",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "Patients",
                schema: "emr");
        }
    }
}
