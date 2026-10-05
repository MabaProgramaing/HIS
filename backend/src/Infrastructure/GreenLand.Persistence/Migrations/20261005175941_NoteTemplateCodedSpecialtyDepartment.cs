using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NoteTemplateCodedSpecialtyDepartment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SpecialtyItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNoteTemplates_DepartmentItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates",
                column: "DepartmentItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalNoteTemplates_SpecialtyItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates",
                column: "SpecialtyItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_ClinicalNoteTemplates_ClinicalCatalogItems_DepartmentItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates",
                column: "DepartmentItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ClinicalNoteTemplates_ClinicalCatalogItems_SpecialtyItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates",
                column: "SpecialtyItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ClinicalNoteTemplates_ClinicalCatalogItems_DepartmentItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates");

            migrationBuilder.DropForeignKey(
                name: "FK_ClinicalNoteTemplates_ClinicalCatalogItems_SpecialtyItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates");

            migrationBuilder.DropIndex(
                name: "IX_ClinicalNoteTemplates_DepartmentItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates");

            migrationBuilder.DropIndex(
                name: "IX_ClinicalNoteTemplates_SpecialtyItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates");

            migrationBuilder.DropColumn(
                name: "DepartmentItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates");

            migrationBuilder.DropColumn(
                name: "SpecialtyItemId",
                schema: "emr",
                table: "ClinicalNoteTemplates");
        }
    }
}
