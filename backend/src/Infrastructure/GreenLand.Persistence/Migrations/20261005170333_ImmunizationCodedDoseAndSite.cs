using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImmunizationCodedDoseAndSite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DoseUnitItemId",
                schema: "emr",
                table: "Immunizations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DoseValue",
                schema: "emr",
                table: "Immunizations",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SiteItemId",
                schema: "emr",
                table: "Immunizations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Immunizations_DoseUnitItemId",
                schema: "emr",
                table: "Immunizations",
                column: "DoseUnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_Immunizations_SiteItemId",
                schema: "emr",
                table: "Immunizations",
                column: "SiteItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_Immunizations_ClinicalCatalogItems_DoseUnitItemId",
                schema: "emr",
                table: "Immunizations",
                column: "DoseUnitItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Immunizations_ClinicalCatalogItems_SiteItemId",
                schema: "emr",
                table: "Immunizations",
                column: "SiteItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Immunizations_ClinicalCatalogItems_DoseUnitItemId",
                schema: "emr",
                table: "Immunizations");

            migrationBuilder.DropForeignKey(
                name: "FK_Immunizations_ClinicalCatalogItems_SiteItemId",
                schema: "emr",
                table: "Immunizations");

            migrationBuilder.DropIndex(
                name: "IX_Immunizations_DoseUnitItemId",
                schema: "emr",
                table: "Immunizations");

            migrationBuilder.DropIndex(
                name: "IX_Immunizations_SiteItemId",
                schema: "emr",
                table: "Immunizations");

            migrationBuilder.DropColumn(
                name: "DoseUnitItemId",
                schema: "emr",
                table: "Immunizations");

            migrationBuilder.DropColumn(
                name: "DoseValue",
                schema: "emr",
                table: "Immunizations");

            migrationBuilder.DropColumn(
                name: "SiteItemId",
                schema: "emr",
                table: "Immunizations");
        }
    }
}
