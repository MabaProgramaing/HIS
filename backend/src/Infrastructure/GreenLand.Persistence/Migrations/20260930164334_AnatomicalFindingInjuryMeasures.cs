using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AnatomicalFindingInjuryMeasures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PainScore",
                schema: "emr",
                table: "AnatomicalFindings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RangeOfMotionItemId",
                schema: "emr",
                table: "AnatomicalFindings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Swelling",
                schema: "emr",
                table: "AnatomicalFindings",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnatomicalFindings_RangeOfMotionItemId",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "RangeOfMotionItemId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AnatomicalFindings_PainScore_Range",
                schema: "emr",
                table: "AnatomicalFindings",
                sql: "\"PainScore\" IS NULL OR \"PainScore\" BETWEEN 0 AND 10");

            migrationBuilder.AddForeignKey(
                name: "FK_AnatomicalFindings_ClinicalCatalogItems_RangeOfMotionItemId",
                schema: "emr",
                table: "AnatomicalFindings",
                column: "RangeOfMotionItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AnatomicalFindings_ClinicalCatalogItems_RangeOfMotionItemId",
                schema: "emr",
                table: "AnatomicalFindings");

            migrationBuilder.DropIndex(
                name: "IX_AnatomicalFindings_RangeOfMotionItemId",
                schema: "emr",
                table: "AnatomicalFindings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AnatomicalFindings_PainScore_Range",
                schema: "emr",
                table: "AnatomicalFindings");

            migrationBuilder.DropColumn(
                name: "PainScore",
                schema: "emr",
                table: "AnatomicalFindings");

            migrationBuilder.DropColumn(
                name: "RangeOfMotionItemId",
                schema: "emr",
                table: "AnatomicalFindings");

            migrationBuilder.DropColumn(
                name: "Swelling",
                schema: "emr",
                table: "AnatomicalFindings");
        }
    }
}
