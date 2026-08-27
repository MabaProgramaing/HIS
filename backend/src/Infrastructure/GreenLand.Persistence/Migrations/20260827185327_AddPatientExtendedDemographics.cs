using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPatientExtendedDemographics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ArabicName",
                schema: "emr",
                table: "Patients",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CityItemId",
                schema: "emr",
                table: "Patients",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Country",
                schema: "emr",
                table: "Patients",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeceasedAt",
                schema: "emr",
                table: "Patients",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactName",
                schema: "emr",
                table: "Patients",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactPhone",
                schema: "emr",
                table: "Patients",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactRelation",
                schema: "emr",
                table: "Patients",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EmergencyContactRelationItemId",
                schema: "emr",
                table: "Patients",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalIdentifiers",
                schema: "emr",
                table: "Patients",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuardianAuthorizationInfo",
                schema: "emr",
                table: "Patients",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuardianName",
                schema: "emr",
                table: "Patients",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuardianPhone",
                schema: "emr",
                table: "Patients",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuardianRelation",
                schema: "emr",
                table: "Patients",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GuardianRelationItemId",
                schema: "emr",
                table: "Patients",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeceased",
                schema: "emr",
                table: "Patients",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsVip",
                schema: "emr",
                table: "Patients",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MaritalStatus",
                schema: "emr",
                table: "Patients",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MaritalStatusItemId",
                schema: "emr",
                table: "Patients",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Nationality",
                schema: "emr",
                table: "Patients",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "NationalityItemId",
                schema: "emr",
                table: "Patients",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Occupation",
                schema: "emr",
                table: "Patients",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OccupationItemId",
                schema: "emr",
                table: "Patients",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PassportNumber",
                schema: "emr",
                table: "Patients",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreferredLanguage",
                schema: "emr",
                table: "Patients",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PreferredLanguageItemId",
                schema: "emr",
                table: "Patients",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecondaryPhoneNumber",
                schema: "emr",
                table: "Patients",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Patients_CityItemId",
                schema: "emr",
                table: "Patients",
                column: "CityItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_EmergencyContactRelationItemId",
                schema: "emr",
                table: "Patients",
                column: "EmergencyContactRelationItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_GuardianRelationItemId",
                schema: "emr",
                table: "Patients",
                column: "GuardianRelationItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_MaritalStatusItemId",
                schema: "emr",
                table: "Patients",
                column: "MaritalStatusItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_NationalityItemId",
                schema: "emr",
                table: "Patients",
                column: "NationalityItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_OccupationItemId",
                schema: "emr",
                table: "Patients",
                column: "OccupationItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_PreferredLanguageItemId",
                schema: "emr",
                table: "Patients",
                column: "PreferredLanguageItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_CityItemId",
                schema: "emr",
                table: "Patients",
                column: "CityItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_EmergencyContactRelationItemId",
                schema: "emr",
                table: "Patients",
                column: "EmergencyContactRelationItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_GuardianRelationItemId",
                schema: "emr",
                table: "Patients",
                column: "GuardianRelationItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_MaritalStatusItemId",
                schema: "emr",
                table: "Patients",
                column: "MaritalStatusItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_NationalityItemId",
                schema: "emr",
                table: "Patients",
                column: "NationalityItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_OccupationItemId",
                schema: "emr",
                table: "Patients",
                column: "OccupationItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_PreferredLanguageItemId",
                schema: "emr",
                table: "Patients",
                column: "PreferredLanguageItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_CityItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_EmergencyContactRelationItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_GuardianRelationItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_MaritalStatusItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_NationalityItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_OccupationItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropForeignKey(
                name: "FK_Patients_ClinicalCatalogItems_PreferredLanguageItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_CityItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_EmergencyContactRelationItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_GuardianRelationItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_MaritalStatusItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_NationalityItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_OccupationItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_PreferredLanguageItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "ArabicName",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "CityItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "Country",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "DeceasedAt",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EmergencyContactName",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EmergencyContactPhone",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EmergencyContactRelation",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EmergencyContactRelationItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "ExternalIdentifiers",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "GuardianAuthorizationInfo",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "GuardianName",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "GuardianPhone",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "GuardianRelation",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "GuardianRelationItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "IsDeceased",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "IsVip",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "MaritalStatus",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "MaritalStatusItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "Nationality",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "NationalityItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "Occupation",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "OccupationItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "PassportNumber",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "PreferredLanguage",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "PreferredLanguageItemId",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "SecondaryPhoneNumber",
                schema: "emr",
                table: "Patients");
        }
    }
}
