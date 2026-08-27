using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNursing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CarePlans",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProblemDescription = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Goal = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Target = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Intervention = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ResponsiblePersonId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResponsibleTeam = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    PlannedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReviewDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Progress = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Outcome = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_CarePlans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CarePlans_AppUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CarePlans_AppUsers_ResponsiblePersonId",
                        column: x => x.ResponsiblePersonId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CarePlans_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CarePlans_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IntakeOutputRecords",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    AmountMl = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RecordedBy = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_IntakeOutputRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IntakeOutputRecords_AppUsers_RecordedBy",
                        column: x => x.RecordedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntakeOutputRecords_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntakeOutputRecords_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WoundAssessments",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnatomicalStructureId = table.Column<Guid>(type: "uuid", nullable: true),
                    Laterality = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    WoundType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LengthCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    WidthCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    DepthCm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    Stage = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Appearance = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Exudate = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Odor = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SurroundingSkin = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Pain = table.Column<int>(type: "integer", nullable: true),
                    Treatment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Dressing = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FollowUpDate = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_WoundAssessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WoundAssessments_AnatomicalStructures_AnatomicalStructureId",
                        column: x => x.AnatomicalStructureId,
                        principalSchema: "emr",
                        principalTable: "AnatomicalStructures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WoundAssessments_AppUsers_AssessedBy",
                        column: x => x.AssessedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WoundAssessments_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WoundAssessments_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CarePlans_CreatedByUserId",
                schema: "emr",
                table: "CarePlans",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CarePlans_EncounterId",
                schema: "emr",
                table: "CarePlans",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_CarePlans_IsDeleted",
                schema: "emr",
                table: "CarePlans",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CarePlans_PatientId_Status",
                schema: "emr",
                table: "CarePlans",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CarePlans_ResponsiblePersonId",
                schema: "emr",
                table: "CarePlans",
                column: "ResponsiblePersonId");

            migrationBuilder.CreateIndex(
                name: "IX_IntakeOutputRecords_EncounterId",
                schema: "emr",
                table: "IntakeOutputRecords",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_IntakeOutputRecords_IsDeleted",
                schema: "emr",
                table: "IntakeOutputRecords",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_IntakeOutputRecords_PatientId_EncounterId_Type",
                schema: "emr",
                table: "IntakeOutputRecords",
                columns: new[] { "PatientId", "EncounterId", "Type" });

            migrationBuilder.CreateIndex(
                name: "IX_IntakeOutputRecords_RecordedBy",
                schema: "emr",
                table: "IntakeOutputRecords",
                column: "RecordedBy");

            migrationBuilder.CreateIndex(
                name: "IX_WoundAssessments_AnatomicalStructureId",
                schema: "emr",
                table: "WoundAssessments",
                column: "AnatomicalStructureId");

            migrationBuilder.CreateIndex(
                name: "IX_WoundAssessments_AssessedBy",
                schema: "emr",
                table: "WoundAssessments",
                column: "AssessedBy");

            migrationBuilder.CreateIndex(
                name: "IX_WoundAssessments_EncounterId",
                schema: "emr",
                table: "WoundAssessments",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_WoundAssessments_IsDeleted",
                schema: "emr",
                table: "WoundAssessments",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_WoundAssessments_PatientId_AssessedAt",
                schema: "emr",
                table: "WoundAssessments",
                columns: new[] { "PatientId", "AssessedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CarePlans",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "IntakeOutputRecords",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "WoundAssessments",
                schema: "emr");
        }
    }
}
