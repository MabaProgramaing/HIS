using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPatientConfidentialityAndAuditEventExtensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ConfidentialityLevel",
                schema: "emr",
                table: "Patients",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Normal");

            migrationBuilder.AddColumn<Guid>(
                name: "EntityId",
                schema: "shared",
                table: "AuditEvents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EntityType",
                schema: "shared",
                table: "AuditEvents",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Facility",
                schema: "shared",
                table: "AuditEvents",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PatientId",
                schema: "shared",
                table: "AuditEvents",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_PatientId",
                schema: "shared",
                table: "AuditEvents",
                column: "PatientId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AuditEvents_PatientId",
                schema: "shared",
                table: "AuditEvents");

            migrationBuilder.DropColumn(
                name: "ConfidentialityLevel",
                schema: "emr",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "EntityId",
                schema: "shared",
                table: "AuditEvents");

            migrationBuilder.DropColumn(
                name: "EntityType",
                schema: "shared",
                table: "AuditEvents");

            migrationBuilder.DropColumn(
                name: "Facility",
                schema: "shared",
                table: "AuditEvents");

            migrationBuilder.DropColumn(
                name: "PatientId",
                schema: "shared",
                table: "AuditEvents");
        }
    }
}
