using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RehabOutcomeMeasures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OutcomeInstrumentSettings",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InstrumentCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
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
                    table.PrimaryKey("PK_OutcomeInstrumentSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OutcomeMeasures",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: true),
                    InstrumentCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    InstrumentVersion = table.Column<int>(type: "integer", nullable: false),
                    Timepoint = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(9,2)", precision: 9, scale: 2, nullable: false),
                    BandCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    ContextCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AssessedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    AssessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EnteredInErrorAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EnteredInErrorBy = table.Column<Guid>(type: "uuid", nullable: true),
                    EnteredInErrorReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    EnteredInErrorReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("PK_OutcomeMeasures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OutcomeMeasures_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalSchema: "emr",
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMeasures_AppUsers_AssessedBy",
                        column: x => x.AssessedBy,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMeasures_ClinicalCatalogItems_EnteredInErrorReasonIt~",
                        column: x => x.EnteredInErrorReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMeasures_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMeasures_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OutcomeMeasureResponses",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OutcomeMeasureId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Value = table.Column<decimal>(type: "numeric(9,2)", precision: 9, scale: 2, nullable: false),
                    Mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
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
                    table.PrimaryKey("PK_OutcomeMeasureResponses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OutcomeMeasureResponses_OutcomeMeasures_OutcomeMeasureId",
                        column: x => x.OutcomeMeasureId,
                        principalSchema: "emr",
                        principalTable: "OutcomeMeasures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeInstrumentSettings_InstrumentCode",
                schema: "emr",
                table: "OutcomeInstrumentSettings",
                column: "InstrumentCode",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMeasureResponses_OutcomeMeasureId_ItemCode",
                schema: "emr",
                table: "OutcomeMeasureResponses",
                columns: new[] { "OutcomeMeasureId", "ItemCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMeasures_AdmissionId_InstrumentCode_Timepoint",
                schema: "emr",
                table: "OutcomeMeasures",
                columns: new[] { "AdmissionId", "InstrumentCode", "Timepoint" });

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMeasures_AssessedBy",
                schema: "emr",
                table: "OutcomeMeasures",
                column: "AssessedBy");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMeasures_EncounterId",
                schema: "emr",
                table: "OutcomeMeasures",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMeasures_EnteredInErrorReasonItemId",
                schema: "emr",
                table: "OutcomeMeasures",
                column: "EnteredInErrorReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMeasures_PatientId_AssessedAt",
                schema: "emr",
                table: "OutcomeMeasures",
                columns: new[] { "PatientId", "AssessedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OutcomeInstrumentSettings",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "OutcomeMeasureResponses",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "OutcomeMeasures",
                schema: "emr");
        }
    }
}
