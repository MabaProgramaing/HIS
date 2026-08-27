using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClinicalReferenceLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "StageItemId",
                schema: "emr",
                table: "WoundAssessments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WoundTypeItemId",
                schema: "emr",
                table: "WoundAssessments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ConsciousnessLevelItemId",
                schema: "emr",
                table: "VitalSigns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OutcomeReasonItemId",
                schema: "emr",
                table: "Referrals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReasonItemId",
                schema: "emr",
                table: "Referrals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SpecialtyItemId",
                schema: "emr",
                table: "Referrals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DiagnosisDefinitionId",
                schema: "emr",
                table: "Problems",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DiagnosisDefinitionId",
                schema: "emr",
                table: "PastMedicalHistoryEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DiscontinuationReasonItemId",
                schema: "emr",
                table: "MedicationOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DoseUnitItemId",
                schema: "emr",
                table: "MedicationOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DoseValue",
                schema: "emr",
                table: "MedicationOrders",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurationDays",
                schema: "emr",
                table: "MedicationOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FrequencyItemId",
                schema: "emr",
                table: "MedicationOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IndicationDiagnosisId",
                schema: "emr",
                table: "MedicationOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MedicationDefinitionId",
                schema: "emr",
                table: "MedicationOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LabTestDefinitionId",
                schema: "emr",
                table: "LaboratoryResults",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryItemId",
                schema: "emr",
                table: "IntakeOutputRecords",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RadiologyStudyDefinitionId",
                schema: "emr",
                table: "ImagingStudies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DiagnosisDefinitionId",
                schema: "emr",
                table: "FamilyHistoryEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RelationshipItemId",
                schema: "emr",
                table: "FamilyHistoryEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DiagnosisDefinitionId",
                schema: "emr",
                table: "Diagnoses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeclineCancelReasonItemId",
                schema: "emr",
                table: "Consultations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RequestedSpecialtyItemId",
                schema: "emr",
                table: "Consultations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancellationReasonItemId",
                schema: "emr",
                table: "ClinicalOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LabTestDefinitionId",
                schema: "emr",
                table: "ClinicalOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OrderableName",
                schema: "emr",
                table: "ClinicalOrders",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProcedureDefinitionId",
                schema: "emr",
                table: "ClinicalOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RadiologyStudyDefinitionId",
                schema: "emr",
                table: "ClinicalOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OverrideReasonItemId",
                schema: "emr",
                table: "ClinicalAlerts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AssessmentTypeItemId",
                schema: "emr",
                table: "Assessments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AllergenItemId",
                schema: "emr",
                table: "Allergies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReactionItemId",
                schema: "emr",
                table: "Allergies",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WoundAssessments_StageItemId",
                schema: "emr",
                table: "WoundAssessments",
                column: "StageItemId");

            migrationBuilder.CreateIndex(
                name: "IX_WoundAssessments_WoundTypeItemId",
                schema: "emr",
                table: "WoundAssessments",
                column: "WoundTypeItemId");

            migrationBuilder.CreateIndex(
                name: "IX_VitalSigns_ConsciousnessLevelItemId",
                schema: "emr",
                table: "VitalSigns",
                column: "ConsciousnessLevelItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Referrals_OutcomeReasonItemId",
                schema: "emr",
                table: "Referrals",
                column: "OutcomeReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Referrals_ReasonItemId",
                schema: "emr",
                table: "Referrals",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Referrals_SpecialtyItemId",
                schema: "emr",
                table: "Referrals",
                column: "SpecialtyItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Problems_DiagnosisDefinitionId",
                schema: "emr",
                table: "Problems",
                column: "DiagnosisDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_PastMedicalHistoryEntries_DiagnosisDefinitionId",
                schema: "emr",
                table: "PastMedicalHistoryEntries",
                column: "DiagnosisDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationOrders_DiscontinuationReasonItemId",
                schema: "emr",
                table: "MedicationOrders",
                column: "DiscontinuationReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationOrders_DoseUnitItemId",
                schema: "emr",
                table: "MedicationOrders",
                column: "DoseUnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationOrders_FrequencyItemId",
                schema: "emr",
                table: "MedicationOrders",
                column: "FrequencyItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationOrders_IndicationDiagnosisId",
                schema: "emr",
                table: "MedicationOrders",
                column: "IndicationDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationOrders_MedicationDefinitionId",
                schema: "emr",
                table: "MedicationOrders",
                column: "MedicationDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_LaboratoryResults_LabTestDefinitionId",
                schema: "emr",
                table: "LaboratoryResults",
                column: "LabTestDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_IntakeOutputRecords_CategoryItemId",
                schema: "emr",
                table: "IntakeOutputRecords",
                column: "CategoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ImagingStudies_RadiologyStudyDefinitionId",
                schema: "emr",
                table: "ImagingStudies",
                column: "RadiologyStudyDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_FamilyHistoryEntries_DiagnosisDefinitionId",
                schema: "emr",
                table: "FamilyHistoryEntries",
                column: "DiagnosisDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_FamilyHistoryEntries_RelationshipItemId",
                schema: "emr",
                table: "FamilyHistoryEntries",
                column: "RelationshipItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Diagnoses_DiagnosisDefinitionId",
                schema: "emr",
                table: "Diagnoses",
                column: "DiagnosisDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_Consultations_DeclineCancelReasonItemId",
                schema: "emr",
                table: "Consultations",
                column: "DeclineCancelReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Consultations_RequestedSpecialtyItemId",
                schema: "emr",
                table: "Consultations",
                column: "RequestedSpecialtyItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalOrders_CancellationReasonItemId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "CancellationReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalOrders_LabTestDefinitionId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "LabTestDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalOrders_ProcedureDefinitionId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "ProcedureDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalOrders_RadiologyStudyDefinitionId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "RadiologyStudyDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalAlerts_OverrideReasonItemId",
                schema: "emr",
                table: "ClinicalAlerts",
                column: "OverrideReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_AssessmentTypeItemId",
                schema: "emr",
                table: "Assessments",
                column: "AssessmentTypeItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Allergies_AllergenItemId",
                schema: "emr",
                table: "Allergies",
                column: "AllergenItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Allergies_ReactionItemId",
                schema: "emr",
                table: "Allergies",
                column: "ReactionItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_Allergies_ClinicalCatalogItems_AllergenItemId",
                schema: "emr",
                table: "Allergies",
                column: "AllergenItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Allergies_ClinicalCatalogItems_ReactionItemId",
                schema: "emr",
                table: "Allergies",
                column: "ReactionItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Assessments_ClinicalCatalogItems_AssessmentTypeItemId",
                schema: "emr",
                table: "Assessments",
                column: "AssessmentTypeItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ClinicalAlerts_ClinicalCatalogItems_OverrideReasonItemId",
                schema: "emr",
                table: "ClinicalAlerts",
                column: "OverrideReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ClinicalOrders_ClinicalCatalogItems_CancellationReasonItemId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "CancellationReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ClinicalOrders_LabTestDefinitions_LabTestDefinitionId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "LabTestDefinitionId",
                principalSchema: "emr",
                principalTable: "LabTestDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ClinicalOrders_ProcedureDefinitions_ProcedureDefinitionId",
                schema: "emr",
                table: "ClinicalOrders",
                column: "ProcedureDefinitionId",
                principalSchema: "emr",
                principalTable: "ProcedureDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ClinicalOrders_RadiologyStudyDefinitions_RadiologyStudyDefi~",
                schema: "emr",
                table: "ClinicalOrders",
                column: "RadiologyStudyDefinitionId",
                principalSchema: "emr",
                principalTable: "RadiologyStudyDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Consultations_ClinicalCatalogItems_DeclineCancelReasonItemId",
                schema: "emr",
                table: "Consultations",
                column: "DeclineCancelReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Consultations_ClinicalCatalogItems_RequestedSpecialtyItemId",
                schema: "emr",
                table: "Consultations",
                column: "RequestedSpecialtyItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Diagnoses_DiagnosisDefinitions_DiagnosisDefinitionId",
                schema: "emr",
                table: "Diagnoses",
                column: "DiagnosisDefinitionId",
                principalSchema: "emr",
                principalTable: "DiagnosisDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FamilyHistoryEntries_ClinicalCatalogItems_RelationshipItemId",
                schema: "emr",
                table: "FamilyHistoryEntries",
                column: "RelationshipItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FamilyHistoryEntries_DiagnosisDefinitions_DiagnosisDefiniti~",
                schema: "emr",
                table: "FamilyHistoryEntries",
                column: "DiagnosisDefinitionId",
                principalSchema: "emr",
                principalTable: "DiagnosisDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ImagingStudies_RadiologyStudyDefinitions_RadiologyStudyDefi~",
                schema: "emr",
                table: "ImagingStudies",
                column: "RadiologyStudyDefinitionId",
                principalSchema: "emr",
                principalTable: "RadiologyStudyDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_IntakeOutputRecords_ClinicalCatalogItems_CategoryItemId",
                schema: "emr",
                table: "IntakeOutputRecords",
                column: "CategoryItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LaboratoryResults_LabTestDefinitions_LabTestDefinitionId",
                schema: "emr",
                table: "LaboratoryResults",
                column: "LabTestDefinitionId",
                principalSchema: "emr",
                principalTable: "LabTestDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MedicationOrders_ClinicalCatalogItems_DiscontinuationReason~",
                schema: "emr",
                table: "MedicationOrders",
                column: "DiscontinuationReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MedicationOrders_ClinicalCatalogItems_DoseUnitItemId",
                schema: "emr",
                table: "MedicationOrders",
                column: "DoseUnitItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MedicationOrders_ClinicalCatalogItems_FrequencyItemId",
                schema: "emr",
                table: "MedicationOrders",
                column: "FrequencyItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MedicationOrders_Diagnoses_IndicationDiagnosisId",
                schema: "emr",
                table: "MedicationOrders",
                column: "IndicationDiagnosisId",
                principalSchema: "emr",
                principalTable: "Diagnoses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MedicationOrders_MedicationDefinitions_MedicationDefinition~",
                schema: "emr",
                table: "MedicationOrders",
                column: "MedicationDefinitionId",
                principalSchema: "emr",
                principalTable: "MedicationDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PastMedicalHistoryEntries_DiagnosisDefinitions_DiagnosisDef~",
                schema: "emr",
                table: "PastMedicalHistoryEntries",
                column: "DiagnosisDefinitionId",
                principalSchema: "emr",
                principalTable: "DiagnosisDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Problems_DiagnosisDefinitions_DiagnosisDefinitionId",
                schema: "emr",
                table: "Problems",
                column: "DiagnosisDefinitionId",
                principalSchema: "emr",
                principalTable: "DiagnosisDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Referrals_ClinicalCatalogItems_OutcomeReasonItemId",
                schema: "emr",
                table: "Referrals",
                column: "OutcomeReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Referrals_ClinicalCatalogItems_ReasonItemId",
                schema: "emr",
                table: "Referrals",
                column: "ReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Referrals_ClinicalCatalogItems_SpecialtyItemId",
                schema: "emr",
                table: "Referrals",
                column: "SpecialtyItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VitalSigns_ClinicalCatalogItems_ConsciousnessLevelItemId",
                schema: "emr",
                table: "VitalSigns",
                column: "ConsciousnessLevelItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WoundAssessments_ClinicalCatalogItems_StageItemId",
                schema: "emr",
                table: "WoundAssessments",
                column: "StageItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WoundAssessments_ClinicalCatalogItems_WoundTypeItemId",
                schema: "emr",
                table: "WoundAssessments",
                column: "WoundTypeItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Allergies_ClinicalCatalogItems_AllergenItemId",
                schema: "emr",
                table: "Allergies");

            migrationBuilder.DropForeignKey(
                name: "FK_Allergies_ClinicalCatalogItems_ReactionItemId",
                schema: "emr",
                table: "Allergies");

            migrationBuilder.DropForeignKey(
                name: "FK_Assessments_ClinicalCatalogItems_AssessmentTypeItemId",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropForeignKey(
                name: "FK_ClinicalAlerts_ClinicalCatalogItems_OverrideReasonItemId",
                schema: "emr",
                table: "ClinicalAlerts");

            migrationBuilder.DropForeignKey(
                name: "FK_ClinicalOrders_ClinicalCatalogItems_CancellationReasonItemId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_ClinicalOrders_LabTestDefinitions_LabTestDefinitionId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_ClinicalOrders_ProcedureDefinitions_ProcedureDefinitionId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_ClinicalOrders_RadiologyStudyDefinitions_RadiologyStudyDefi~",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_Consultations_ClinicalCatalogItems_DeclineCancelReasonItemId",
                schema: "emr",
                table: "Consultations");

            migrationBuilder.DropForeignKey(
                name: "FK_Consultations_ClinicalCatalogItems_RequestedSpecialtyItemId",
                schema: "emr",
                table: "Consultations");

            migrationBuilder.DropForeignKey(
                name: "FK_Diagnoses_DiagnosisDefinitions_DiagnosisDefinitionId",
                schema: "emr",
                table: "Diagnoses");

            migrationBuilder.DropForeignKey(
                name: "FK_FamilyHistoryEntries_ClinicalCatalogItems_RelationshipItemId",
                schema: "emr",
                table: "FamilyHistoryEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_FamilyHistoryEntries_DiagnosisDefinitions_DiagnosisDefiniti~",
                schema: "emr",
                table: "FamilyHistoryEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_ImagingStudies_RadiologyStudyDefinitions_RadiologyStudyDefi~",
                schema: "emr",
                table: "ImagingStudies");

            migrationBuilder.DropForeignKey(
                name: "FK_IntakeOutputRecords_ClinicalCatalogItems_CategoryItemId",
                schema: "emr",
                table: "IntakeOutputRecords");

            migrationBuilder.DropForeignKey(
                name: "FK_LaboratoryResults_LabTestDefinitions_LabTestDefinitionId",
                schema: "emr",
                table: "LaboratoryResults");

            migrationBuilder.DropForeignKey(
                name: "FK_MedicationOrders_ClinicalCatalogItems_DiscontinuationReason~",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_MedicationOrders_ClinicalCatalogItems_DoseUnitItemId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_MedicationOrders_ClinicalCatalogItems_FrequencyItemId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_MedicationOrders_Diagnoses_IndicationDiagnosisId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_MedicationOrders_MedicationDefinitions_MedicationDefinition~",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_PastMedicalHistoryEntries_DiagnosisDefinitions_DiagnosisDef~",
                schema: "emr",
                table: "PastMedicalHistoryEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_Problems_DiagnosisDefinitions_DiagnosisDefinitionId",
                schema: "emr",
                table: "Problems");

            migrationBuilder.DropForeignKey(
                name: "FK_Referrals_ClinicalCatalogItems_OutcomeReasonItemId",
                schema: "emr",
                table: "Referrals");

            migrationBuilder.DropForeignKey(
                name: "FK_Referrals_ClinicalCatalogItems_ReasonItemId",
                schema: "emr",
                table: "Referrals");

            migrationBuilder.DropForeignKey(
                name: "FK_Referrals_ClinicalCatalogItems_SpecialtyItemId",
                schema: "emr",
                table: "Referrals");

            migrationBuilder.DropForeignKey(
                name: "FK_VitalSigns_ClinicalCatalogItems_ConsciousnessLevelItemId",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropForeignKey(
                name: "FK_WoundAssessments_ClinicalCatalogItems_StageItemId",
                schema: "emr",
                table: "WoundAssessments");

            migrationBuilder.DropForeignKey(
                name: "FK_WoundAssessments_ClinicalCatalogItems_WoundTypeItemId",
                schema: "emr",
                table: "WoundAssessments");

            migrationBuilder.DropIndex(
                name: "IX_WoundAssessments_StageItemId",
                schema: "emr",
                table: "WoundAssessments");

            migrationBuilder.DropIndex(
                name: "IX_WoundAssessments_WoundTypeItemId",
                schema: "emr",
                table: "WoundAssessments");

            migrationBuilder.DropIndex(
                name: "IX_VitalSigns_ConsciousnessLevelItemId",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropIndex(
                name: "IX_Referrals_OutcomeReasonItemId",
                schema: "emr",
                table: "Referrals");

            migrationBuilder.DropIndex(
                name: "IX_Referrals_ReasonItemId",
                schema: "emr",
                table: "Referrals");

            migrationBuilder.DropIndex(
                name: "IX_Referrals_SpecialtyItemId",
                schema: "emr",
                table: "Referrals");

            migrationBuilder.DropIndex(
                name: "IX_Problems_DiagnosisDefinitionId",
                schema: "emr",
                table: "Problems");

            migrationBuilder.DropIndex(
                name: "IX_PastMedicalHistoryEntries_DiagnosisDefinitionId",
                schema: "emr",
                table: "PastMedicalHistoryEntries");

            migrationBuilder.DropIndex(
                name: "IX_MedicationOrders_DiscontinuationReasonItemId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropIndex(
                name: "IX_MedicationOrders_DoseUnitItemId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropIndex(
                name: "IX_MedicationOrders_FrequencyItemId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropIndex(
                name: "IX_MedicationOrders_IndicationDiagnosisId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropIndex(
                name: "IX_MedicationOrders_MedicationDefinitionId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropIndex(
                name: "IX_LaboratoryResults_LabTestDefinitionId",
                schema: "emr",
                table: "LaboratoryResults");

            migrationBuilder.DropIndex(
                name: "IX_IntakeOutputRecords_CategoryItemId",
                schema: "emr",
                table: "IntakeOutputRecords");

            migrationBuilder.DropIndex(
                name: "IX_ImagingStudies_RadiologyStudyDefinitionId",
                schema: "emr",
                table: "ImagingStudies");

            migrationBuilder.DropIndex(
                name: "IX_FamilyHistoryEntries_DiagnosisDefinitionId",
                schema: "emr",
                table: "FamilyHistoryEntries");

            migrationBuilder.DropIndex(
                name: "IX_FamilyHistoryEntries_RelationshipItemId",
                schema: "emr",
                table: "FamilyHistoryEntries");

            migrationBuilder.DropIndex(
                name: "IX_Diagnoses_DiagnosisDefinitionId",
                schema: "emr",
                table: "Diagnoses");

            migrationBuilder.DropIndex(
                name: "IX_Consultations_DeclineCancelReasonItemId",
                schema: "emr",
                table: "Consultations");

            migrationBuilder.DropIndex(
                name: "IX_Consultations_RequestedSpecialtyItemId",
                schema: "emr",
                table: "Consultations");

            migrationBuilder.DropIndex(
                name: "IX_ClinicalOrders_CancellationReasonItemId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropIndex(
                name: "IX_ClinicalOrders_LabTestDefinitionId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropIndex(
                name: "IX_ClinicalOrders_ProcedureDefinitionId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropIndex(
                name: "IX_ClinicalOrders_RadiologyStudyDefinitionId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropIndex(
                name: "IX_ClinicalAlerts_OverrideReasonItemId",
                schema: "emr",
                table: "ClinicalAlerts");

            migrationBuilder.DropIndex(
                name: "IX_Assessments_AssessmentTypeItemId",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropIndex(
                name: "IX_Allergies_AllergenItemId",
                schema: "emr",
                table: "Allergies");

            migrationBuilder.DropIndex(
                name: "IX_Allergies_ReactionItemId",
                schema: "emr",
                table: "Allergies");

            migrationBuilder.DropColumn(
                name: "StageItemId",
                schema: "emr",
                table: "WoundAssessments");

            migrationBuilder.DropColumn(
                name: "WoundTypeItemId",
                schema: "emr",
                table: "WoundAssessments");

            migrationBuilder.DropColumn(
                name: "ConsciousnessLevelItemId",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropColumn(
                name: "OutcomeReasonItemId",
                schema: "emr",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "ReasonItemId",
                schema: "emr",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "SpecialtyItemId",
                schema: "emr",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "DiagnosisDefinitionId",
                schema: "emr",
                table: "Problems");

            migrationBuilder.DropColumn(
                name: "DiagnosisDefinitionId",
                schema: "emr",
                table: "PastMedicalHistoryEntries");

            migrationBuilder.DropColumn(
                name: "DiscontinuationReasonItemId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropColumn(
                name: "DoseUnitItemId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropColumn(
                name: "DoseValue",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropColumn(
                name: "DurationDays",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropColumn(
                name: "FrequencyItemId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropColumn(
                name: "IndicationDiagnosisId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropColumn(
                name: "MedicationDefinitionId",
                schema: "emr",
                table: "MedicationOrders");

            migrationBuilder.DropColumn(
                name: "LabTestDefinitionId",
                schema: "emr",
                table: "LaboratoryResults");

            migrationBuilder.DropColumn(
                name: "CategoryItemId",
                schema: "emr",
                table: "IntakeOutputRecords");

            migrationBuilder.DropColumn(
                name: "RadiologyStudyDefinitionId",
                schema: "emr",
                table: "ImagingStudies");

            migrationBuilder.DropColumn(
                name: "DiagnosisDefinitionId",
                schema: "emr",
                table: "FamilyHistoryEntries");

            migrationBuilder.DropColumn(
                name: "RelationshipItemId",
                schema: "emr",
                table: "FamilyHistoryEntries");

            migrationBuilder.DropColumn(
                name: "DiagnosisDefinitionId",
                schema: "emr",
                table: "Diagnoses");

            migrationBuilder.DropColumn(
                name: "DeclineCancelReasonItemId",
                schema: "emr",
                table: "Consultations");

            migrationBuilder.DropColumn(
                name: "RequestedSpecialtyItemId",
                schema: "emr",
                table: "Consultations");

            migrationBuilder.DropColumn(
                name: "CancellationReasonItemId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropColumn(
                name: "LabTestDefinitionId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropColumn(
                name: "OrderableName",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropColumn(
                name: "ProcedureDefinitionId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropColumn(
                name: "RadiologyStudyDefinitionId",
                schema: "emr",
                table: "ClinicalOrders");

            migrationBuilder.DropColumn(
                name: "OverrideReasonItemId",
                schema: "emr",
                table: "ClinicalAlerts");

            migrationBuilder.DropColumn(
                name: "AssessmentTypeItemId",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "AllergenItemId",
                schema: "emr",
                table: "Allergies");

            migrationBuilder.DropColumn(
                name: "ReactionItemId",
                schema: "emr",
                table: "Allergies");
        }
    }
}
