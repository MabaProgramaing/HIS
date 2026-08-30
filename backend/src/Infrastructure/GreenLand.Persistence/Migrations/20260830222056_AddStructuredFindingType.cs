using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredFindingType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FindingTypeItemId",
                schema: "emr",
                table: "AnatomicalFindings",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalFindings_FindingTypeItemId",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "FindingTypeItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_AnatomicalFindings_ClinicalCatalogItems_FindingTypeItemId",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "FindingTypeItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AnatomicalFindings_ClinicalCatalogItems_FindingTypeItemId",
                schema: "emr",
                table: "AnatomicalFindings");

            migrationBuilder.DropIndex(
                name: "IX_AnatomicalFindings_FindingTypeItemId",
                schema: "emr",
                table: "AnatomicalFindings");

            migrationBuilder.DropColumn(
                name: "FindingTypeItemId",
                schema: "emr",
                table: "AnatomicalFindings");
        }
    }
}
