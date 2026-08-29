using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EmrCompletionPass : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CareLevel",
                schema: "emr",
                table: "Wards",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "MergedIntoPatientId",
                schema: "emr",
                table: "Patients",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ImportBatchId",
                schema: "emr",
                table: "MedicationDoseRules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ImportBatchId",
                schema: "emr",
                table: "DrugInteractionRules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ImportBatchId",
                schema: "emr",
                table: "AllergyCrossReactivityRules",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DecisionSupportImportBatches",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FileName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ImportedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ImportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    InteractionCount = table.Column<int>(type: "integer", nullable: false),
                    CrossReactivityCount = table.Column<int>(type: "integer", nullable: false),
                    DoseRuleCount = table.Column<int>(type: "integer", nullable: false),
                    IsRetired = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_DecisionSupportImportBatches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GrowthReferences",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Sex = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Measure = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AgeMonths = table.Column<int>(type: "integer", nullable: false),
                    P3 = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    P15 = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    P50 = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    P85 = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    P97 = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    Source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_GrowthReferences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PacsConfigurations",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UrlTemplate = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_PacsConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PatientMergeRequests",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourcePatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetPatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RequestedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReviewNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ExecutedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ExecutedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ExecutionSummary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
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
                    table.PrimaryKey("PK_PatientMergeRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientMergeRequests_Patients_SourcePatientId",
                        column: x => x.SourcePatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientMergeRequests_Patients_TargetPatientId",
                        column: x => x.TargetPatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MedicationDoseRules_ImportBatchId",
                schema: "emr",
                table: "MedicationDoseRules",
                column: "ImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_DrugInteractionRules_ImportBatchId",
                schema: "emr",
                table: "DrugInteractionRules",
                column: "ImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_AllergyCrossReactivityRules_ImportBatchId",
                schema: "emr",
                table: "AllergyCrossReactivityRules",
                column: "ImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionSupportImportBatches_ImportedAt",
                schema: "emr",
                table: "DecisionSupportImportBatches",
                column: "ImportedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionSupportImportBatches_IsDeleted",
                schema: "emr",
                table: "DecisionSupportImportBatches",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_GrowthReferences_IsDeleted",
                schema: "emr",
                table: "GrowthReferences",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_GrowthReferences_Measure_Sex_IsActive_AgeMonths",
                schema: "emr",
                table: "GrowthReferences",
                columns: new[] { "Measure", "Sex", "IsActive", "AgeMonths" });

            migrationBuilder.CreateIndex(
                name: "IX_PacsConfigurations_IsDeleted",
                schema: "emr",
                table: "PacsConfigurations",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientMergeRequests_IsDeleted",
                schema: "emr",
                table: "PatientMergeRequests",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientMergeRequests_SourcePatientId",
                schema: "emr",
                table: "PatientMergeRequests",
                column: "SourcePatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientMergeRequests_Status",
                schema: "emr",
                table: "PatientMergeRequests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PatientMergeRequests_TargetPatientId",
                schema: "emr",
                table: "PatientMergeRequests",
                column: "TargetPatientId");

            migrationBuilder.AddForeignKey(
                name: "FK_AllergyCrossReactivityRules_DecisionSupportImportBatches_Im~",
                schema: "emr",
                table: "AllergyCrossReactivityRules",
                column: "ImportBatchId",
                principalSchema: "emr",
                principalTable: "DecisionSupportImportBatches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DrugInteractionRules_DecisionSupportImportBatches_ImportBat~",
                schema: "emr",
                table: "DrugInteractionRules",
                column: "ImportBatchId",
                principalSchema: "emr",
                principalTable: "DecisionSupportImportBatches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MedicationDoseRules_DecisionSupportImportBatches_ImportBatc~",
                schema: "emr",
                table: "MedicationDoseRules",
                column: "ImportBatchId",
                principalSchema: "emr",
                principalTable: "DecisionSupportImportBatches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AllergyCrossReactivityRules_DecisionSupportImportBatches_Im~",
                schema: "emr",
                table: "AllergyCrossReactivityRules");

            migrationBuilder.DropForeignKey(
                name: "FK_DrugInteractionRules_DecisionSupportImportBatches_ImportBat~",
                schema: "emr",
                table: "DrugInteractionRules");

            migrationBuilder.DropForeignKey(
                name: "FK_MedicationDoseRules_DecisionSupportImportBatches_ImportBatc~",
                schema: "emr",
                table: "MedicationDoseRules");

            migrationBuilder.DropTable(
                name: "DecisionSupportImportBatches",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "GrowthReferences",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "PacsConfigurations",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "PatientMergeRequests",
                schema: "emr");

            migrationBuilder.DropIndex(
                name: "IX_MedicationDoseRules_ImportBatchId",
                schema: "emr",
                table: "MedicationDoseRules");

            migrationBuilder.DropIndex(
                name: "IX_DrugInteractionRules_ImportBatchId",
                schema: "emr",
                table: "DrugInteractionRules");

            migrationBuilder.DropIndex(
                name: "IX_AllergyCrossReactivityRules_ImportBatchId",
                schema: "emr",
                table: "AllergyCrossReactivityRules");

            migrationBuilder.DropColumn(
                name: "CareLevel",
                schema: "emr",
                table: "Wards");

            migrationBuilder.DropColumn(
                name: "MergedIntoPatientId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "ImportBatchId",
                schema: "emr",
                table: "MedicationDoseRules");

            migrationBuilder.DropColumn(
                name: "ImportBatchId",
                schema: "emr",
                table: "DrugInteractionRules");

            migrationBuilder.DropColumn(
                name: "ImportBatchId",
                schema: "emr",
                table: "AllergyCrossReactivityRules");
        }
    }
}
