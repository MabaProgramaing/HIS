using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BillableServiceOrderables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClinicalOrderId",
                schema: "billing",
                table: "PatientCharges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LabTestDefinitionId",
                schema: "billing",
                table: "BillableServices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProcedureDefinitionId",
                schema: "billing",
                table: "BillableServices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RadiologyStudyDefinitionId",
                schema: "billing",
                table: "BillableServices",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_ClinicalOrderId",
                schema: "billing",
                table: "PatientCharges",
                column: "ClinicalOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_BillableServices_ActivePerImagingStudy",
                schema: "billing",
                table: "BillableServices",
                column: "RadiologyStudyDefinitionId",
                unique: true,
                filter: "\"RadiologyStudyDefinitionId\" IS NOT NULL AND \"IsActive\" = true AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_BillableServices_ActivePerLabTest",
                schema: "billing",
                table: "BillableServices",
                column: "LabTestDefinitionId",
                unique: true,
                filter: "\"LabTestDefinitionId\" IS NOT NULL AND \"IsActive\" = true AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_BillableServices_ActivePerProcedure",
                schema: "billing",
                table: "BillableServices",
                column: "ProcedureDefinitionId",
                unique: true,
                filter: "\"ProcedureDefinitionId\" IS NOT NULL AND \"IsActive\" = true AND \"IsDeleted\" = false");

            migrationBuilder.AddForeignKey(
                name: "FK_BillableServices_LabTestDefinitions_LabTestDefinitionId",
                schema: "billing",
                table: "BillableServices",
                column: "LabTestDefinitionId",
                principalSchema: "emr",
                principalTable: "LabTestDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BillableServices_ProcedureDefinitions_ProcedureDefinitionId",
                schema: "billing",
                table: "BillableServices",
                column: "ProcedureDefinitionId",
                principalSchema: "emr",
                principalTable: "ProcedureDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BillableServices_RadiologyStudyDefinitions_RadiologyStudyDe~",
                schema: "billing",
                table: "BillableServices",
                column: "RadiologyStudyDefinitionId",
                principalSchema: "emr",
                principalTable: "RadiologyStudyDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PatientCharges_ClinicalOrders_ClinicalOrderId",
                schema: "billing",
                table: "PatientCharges",
                column: "ClinicalOrderId",
                principalSchema: "emr",
                principalTable: "ClinicalOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillableServices_LabTestDefinitions_LabTestDefinitionId",
                schema: "billing",
                table: "BillableServices");

            migrationBuilder.DropForeignKey(
                name: "FK_BillableServices_ProcedureDefinitions_ProcedureDefinitionId",
                schema: "billing",
                table: "BillableServices");

            migrationBuilder.DropForeignKey(
                name: "FK_BillableServices_RadiologyStudyDefinitions_RadiologyStudyDe~",
                schema: "billing",
                table: "BillableServices");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientCharges_ClinicalOrders_ClinicalOrderId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropIndex(
                name: "IX_PatientCharges_ClinicalOrderId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropIndex(
                name: "IX_BillableServices_ActivePerImagingStudy",
                schema: "billing",
                table: "BillableServices");

            migrationBuilder.DropIndex(
                name: "IX_BillableServices_ActivePerLabTest",
                schema: "billing",
                table: "BillableServices");

            migrationBuilder.DropIndex(
                name: "IX_BillableServices_ActivePerProcedure",
                schema: "billing",
                table: "BillableServices");

            migrationBuilder.DropColumn(
                name: "ClinicalOrderId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "LabTestDefinitionId",
                schema: "billing",
                table: "BillableServices");

            migrationBuilder.DropColumn(
                name: "ProcedureDefinitionId",
                schema: "billing",
                table: "BillableServices");

            migrationBuilder.DropColumn(
                name: "RadiologyStudyDefinitionId",
                schema: "billing",
                table: "BillableServices");
        }
    }
}
