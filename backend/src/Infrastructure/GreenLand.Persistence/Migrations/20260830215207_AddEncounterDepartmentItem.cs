using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEncounterDepartmentItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentItemId",
                schema: "emr",
                table: "Encounters",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Encounters_DepartmentItemId_StartedAt",
                schema: "emr",
                table: "Encounters",
                columns: new[] { "DepartmentItemId", "StartedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Encounters_ClinicalCatalogItems_DepartmentItemId",
                schema: "emr",
                table: "Encounters",
                column: "DepartmentItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Encounters_ClinicalCatalogItems_DepartmentItemId",
                schema: "emr",
                table: "Encounters");

            migrationBuilder.DropIndex(
                name: "IX_Encounters_DepartmentItemId_StartedAt",
                schema: "emr",
                table: "Encounters");

            migrationBuilder.DropColumn(
                name: "DepartmentItemId",
                schema: "emr",
                table: "Encounters");
        }
    }
}
