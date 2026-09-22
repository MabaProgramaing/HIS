using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPatientLeaflets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PatientLeafletVersionId",
                schema: "pharmacy",
                table: "CounselingRecords",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PatientLeaflets",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: true),
                    TherapeuticClassItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Language = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_PatientLeaflets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientLeaflets_ClinicalCatalogItems_TherapeuticClassItemId",
                        column: x => x.TherapeuticClassItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientLeaflets_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PatientLeafletVersions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientLeafletId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PharmacyAttachmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PublishedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PatientLeafletVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientLeafletVersions_AppUsers_PublishedByUserId",
                        column: x => x.PublishedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientLeafletVersions_PatientLeaflets_PatientLeafletId",
                        column: x => x.PatientLeafletId,
                        principalSchema: "pharmacy",
                        principalTable: "PatientLeaflets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PatientLeafletVersions_PharmacyAttachments_PharmacyAttachme~",
                        column: x => x.PharmacyAttachmentId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyAttachments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CounselingRecords_PatientLeafletVersionId",
                schema: "pharmacy",
                table: "CounselingRecords",
                column: "PatientLeafletVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientLeaflets_MedicationConceptId_Language",
                schema: "pharmacy",
                table: "PatientLeaflets",
                columns: new[] { "MedicationConceptId", "Language" },
                unique: true,
                filter: "\"IsDeleted\" = false AND \"MedicationConceptId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PatientLeaflets_TherapeuticClassItemId_Language",
                schema: "pharmacy",
                table: "PatientLeaflets",
                columns: new[] { "TherapeuticClassItemId", "Language" },
                unique: true,
                filter: "\"IsDeleted\" = false AND \"TherapeuticClassItemId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PatientLeafletVersions_PatientLeafletId_Status",
                schema: "pharmacy",
                table: "PatientLeafletVersions",
                columns: new[] { "PatientLeafletId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientLeafletVersions_PatientLeafletId_Version",
                schema: "pharmacy",
                table: "PatientLeafletVersions",
                columns: new[] { "PatientLeafletId", "Version" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientLeafletVersions_PharmacyAttachmentId",
                schema: "pharmacy",
                table: "PatientLeafletVersions",
                column: "PharmacyAttachmentId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientLeafletVersions_PublishedByUserId",
                schema: "pharmacy",
                table: "PatientLeafletVersions",
                column: "PublishedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CounselingRecords_PatientLeafletVersions_PatientLeafletVers~",
                schema: "pharmacy",
                table: "CounselingRecords",
                column: "PatientLeafletVersionId",
                principalSchema: "pharmacy",
                principalTable: "PatientLeafletVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CounselingRecords_PatientLeafletVersions_PatientLeafletVers~",
                schema: "pharmacy",
                table: "CounselingRecords");

            migrationBuilder.DropTable(
                name: "PatientLeafletVersions",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PatientLeaflets",
                schema: "pharmacy");

            migrationBuilder.DropIndex(
                name: "IX_CounselingRecords_PatientLeafletVersionId",
                schema: "pharmacy",
                table: "CounselingRecords");

            migrationBuilder.DropColumn(
                name: "PatientLeafletVersionId",
                schema: "pharmacy",
                table: "CounselingRecords");
        }
    }
}
