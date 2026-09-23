using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClinicalReferenceDataCompleteness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsOnSupplementalOxygen",
                schema: "emr",
                table: "VitalSigns",
                type: "boolean",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "RadiologyStudyDefinitions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "ProcedureDefinitions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "Problems",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "PastMedicalHistoryEntries",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "MedicationDefinitions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "pharmacy",
                table: "MedicationConcepts",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "LabTestDefinitions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "L",
                schema: "emr",
                table: "GrowthReferences",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "M",
                schema: "emr",
                table: "GrowthReferences",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "S",
                schema: "emr",
                table: "GrowthReferences",
                type: "numeric(12,6)",
                precision: 12,
                scale: 6,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "FamilyHistoryEntries",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "DiagnosisDefinitions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            // Default true, not the bool CLR default: every diagnosis already on file -- the demo
            // seed set and anything a hospital added by hand before this column existed -- was
            // billable under the old, single-flag model. Defaulting the backfill to false would
            // silently pull every existing diagnosis out of billing on upgrade. New rows still pass
            // the flag explicitly (Create() defaults to true; the bulk ICD-10-CM loader passes the
            // real CDC billable flag per code), so this default only matters for the backfill.
            migrationBuilder.AddColumn<bool>(
                name: "IsBillable",
                schema: "emr",
                table: "DiagnosisDefinitions",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "Diagnoses",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "ClinicalCatalogItems",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "AnatomicalFindings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "ReferenceDatasetLoads",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DatasetCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Source = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    RowsLoaded = table.Column<int>(type: "integer", nullable: false),
                    RowsSkipped = table.Column<int>(type: "integer", nullable: false),
                    LoadedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_ReferenceDatasetLoads", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosisDefinitions_IsActive_IsBillable",
                schema: "emr",
                table: "DiagnosisDefinitions",
                columns: new[] { "IsActive", "IsBillable" });

            migrationBuilder.CreateIndex(
                name: "IX_ReferenceDatasetLoads_DatasetCode_Version_IsCurrent",
                schema: "emr",
                table: "ReferenceDatasetLoads",
                columns: new[] { "DatasetCode", "Version", "IsCurrent" });

            migrationBuilder.CreateIndex(
                name: "IX_ReferenceDatasetLoads_IsDeleted",
                schema: "emr",
                table: "ReferenceDatasetLoads",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReferenceDatasetLoads",
                schema: "emr");

            migrationBuilder.DropIndex(
                name: "IX_DiagnosisDefinitions_IsActive_IsBillable",
                schema: "emr",
                table: "DiagnosisDefinitions");

            migrationBuilder.DropColumn(
                name: "IsOnSupplementalOxygen",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropColumn(
                name: "L",
                schema: "emr",
                table: "GrowthReferences");

            migrationBuilder.DropColumn(
                name: "M",
                schema: "emr",
                table: "GrowthReferences");

            migrationBuilder.DropColumn(
                name: "S",
                schema: "emr",
                table: "GrowthReferences");

            migrationBuilder.DropColumn(
                name: "IsBillable",
                schema: "emr",
                table: "DiagnosisDefinitions");

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "RadiologyStudyDefinitions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "ProcedureDefinitions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "Problems",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "PastMedicalHistoryEntries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "MedicationDefinitions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "pharmacy",
                table: "MedicationConcepts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "LabTestDefinitions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "FamilyHistoryEntries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "DiagnosisDefinitions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "Diagnoses",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "CodingSystem",
                schema: "emr",
                table: "ClinicalCatalogItems",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CodeSystem",
                schema: "emr",
                table: "AnatomicalFindings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);
        }
    }
}
