using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ObservationCorrectionsAndFollowUpAppointments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CorrectsVitalSignsId",
                schema: "emr",
                table: "VitalSigns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EnteredInErrorAt",
                schema: "emr",
                table: "VitalSigns",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EnteredInErrorBy",
                schema: "emr",
                table: "VitalSigns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EnteredInErrorReason",
                schema: "emr",
                table: "VitalSigns",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EnteredInErrorReasonItemId",
                schema: "emr",
                table: "VitalSigns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AppointmentId",
                schema: "emr",
                table: "FollowUps",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CorrectsAssessmentId",
                schema: "emr",
                table: "Assessments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EnteredInErrorAt",
                schema: "emr",
                table: "Assessments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EnteredInErrorBy",
                schema: "emr",
                table: "Assessments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EnteredInErrorReason",
                schema: "emr",
                table: "Assessments",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EnteredInErrorReasonItemId",
                schema: "emr",
                table: "Assessments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_VitalSigns_CorrectsVitalSignsId",
                schema: "emr",
                table: "VitalSigns",
                column: "CorrectsVitalSignsId",
                unique: true,
                filter: "\"CorrectsVitalSignsId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_VitalSigns_EnteredInErrorBy",
                schema: "emr",
                table: "VitalSigns",
                column: "EnteredInErrorBy");

            migrationBuilder.CreateIndex(
                name: "IX_VitalSigns_EnteredInErrorReasonItemId",
                schema: "emr",
                table: "VitalSigns",
                column: "EnteredInErrorReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_FollowUps_AppointmentId",
                schema: "emr",
                table: "FollowUps",
                column: "AppointmentId",
                unique: true,
                filter: "\"AppointmentId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_CorrectsAssessmentId",
                schema: "emr",
                table: "Assessments",
                column: "CorrectsAssessmentId",
                unique: true,
                filter: "\"CorrectsAssessmentId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_EnteredInErrorBy",
                schema: "emr",
                table: "Assessments",
                column: "EnteredInErrorBy");

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_EnteredInErrorReasonItemId",
                schema: "emr",
                table: "Assessments",
                column: "EnteredInErrorReasonItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_Assessments_AppUsers_EnteredInErrorBy",
                schema: "emr",
                table: "Assessments",
                column: "EnteredInErrorBy",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Assessments_Assessments_CorrectsAssessmentId",
                schema: "emr",
                table: "Assessments",
                column: "CorrectsAssessmentId",
                principalSchema: "emr",
                principalTable: "Assessments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Assessments_ClinicalCatalogItems_EnteredInErrorReasonItemId",
                schema: "emr",
                table: "Assessments",
                column: "EnteredInErrorReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FollowUps_Appointments_AppointmentId",
                schema: "emr",
                table: "FollowUps",
                column: "AppointmentId",
                principalSchema: "emr",
                principalTable: "Appointments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VitalSigns_AppUsers_EnteredInErrorBy",
                schema: "emr",
                table: "VitalSigns",
                column: "EnteredInErrorBy",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VitalSigns_ClinicalCatalogItems_EnteredInErrorReasonItemId",
                schema: "emr",
                table: "VitalSigns",
                column: "EnteredInErrorReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_VitalSigns_VitalSigns_CorrectsVitalSignsId",
                schema: "emr",
                table: "VitalSigns",
                column: "CorrectsVitalSignsId",
                principalSchema: "emr",
                principalTable: "VitalSigns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assessments_AppUsers_EnteredInErrorBy",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropForeignKey(
                name: "FK_Assessments_Assessments_CorrectsAssessmentId",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropForeignKey(
                name: "FK_Assessments_ClinicalCatalogItems_EnteredInErrorReasonItemId",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropForeignKey(
                name: "FK_FollowUps_Appointments_AppointmentId",
                schema: "emr",
                table: "FollowUps");

            migrationBuilder.DropForeignKey(
                name: "FK_VitalSigns_AppUsers_EnteredInErrorBy",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropForeignKey(
                name: "FK_VitalSigns_ClinicalCatalogItems_EnteredInErrorReasonItemId",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropForeignKey(
                name: "FK_VitalSigns_VitalSigns_CorrectsVitalSignsId",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropIndex(
                name: "IX_VitalSigns_CorrectsVitalSignsId",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropIndex(
                name: "IX_VitalSigns_EnteredInErrorBy",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropIndex(
                name: "IX_VitalSigns_EnteredInErrorReasonItemId",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropIndex(
                name: "IX_FollowUps_AppointmentId",
                schema: "emr",
                table: "FollowUps");

            migrationBuilder.DropIndex(
                name: "IX_Assessments_CorrectsAssessmentId",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropIndex(
                name: "IX_Assessments_EnteredInErrorBy",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropIndex(
                name: "IX_Assessments_EnteredInErrorReasonItemId",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "CorrectsVitalSignsId",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropColumn(
                name: "EnteredInErrorAt",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropColumn(
                name: "EnteredInErrorBy",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropColumn(
                name: "EnteredInErrorReason",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropColumn(
                name: "EnteredInErrorReasonItemId",
                schema: "emr",
                table: "VitalSigns");

            migrationBuilder.DropColumn(
                name: "AppointmentId",
                schema: "emr",
                table: "FollowUps");

            migrationBuilder.DropColumn(
                name: "CorrectsAssessmentId",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "EnteredInErrorAt",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "EnteredInErrorBy",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "EnteredInErrorReason",
                schema: "emr",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "EnteredInErrorReasonItemId",
                schema: "emr",
                table: "Assessments");
        }
    }
}
