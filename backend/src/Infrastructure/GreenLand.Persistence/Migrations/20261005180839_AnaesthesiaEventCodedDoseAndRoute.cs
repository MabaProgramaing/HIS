using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AnaesthesiaEventCodedDoseAndRoute : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DoseUnitItemId",
                schema: "emr",
                table: "AnaesthesiaEvents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DoseValue",
                schema: "emr",
                table: "AnaesthesiaEvents",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RouteItemId",
                schema: "emr",
                table: "AnaesthesiaEvents",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaEvents_DoseUnitItemId",
                schema: "emr",
                table: "AnaesthesiaEvents",
                column: "DoseUnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_AnaesthesiaEvents_RouteItemId",
                schema: "emr",
                table: "AnaesthesiaEvents",
                column: "RouteItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_AnaesthesiaEvents_ClinicalCatalogItems_DoseUnitItemId",
                schema: "emr",
                table: "AnaesthesiaEvents",
                column: "DoseUnitItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AnaesthesiaEvents_ClinicalCatalogItems_RouteItemId",
                schema: "emr",
                table: "AnaesthesiaEvents",
                column: "RouteItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AnaesthesiaEvents_ClinicalCatalogItems_DoseUnitItemId",
                schema: "emr",
                table: "AnaesthesiaEvents");

            migrationBuilder.DropForeignKey(
                name: "FK_AnaesthesiaEvents_ClinicalCatalogItems_RouteItemId",
                schema: "emr",
                table: "AnaesthesiaEvents");

            migrationBuilder.DropIndex(
                name: "IX_AnaesthesiaEvents_DoseUnitItemId",
                schema: "emr",
                table: "AnaesthesiaEvents");

            migrationBuilder.DropIndex(
                name: "IX_AnaesthesiaEvents_RouteItemId",
                schema: "emr",
                table: "AnaesthesiaEvents");

            migrationBuilder.DropColumn(
                name: "DoseUnitItemId",
                schema: "emr",
                table: "AnaesthesiaEvents");

            migrationBuilder.DropColumn(
                name: "DoseValue",
                schema: "emr",
                table: "AnaesthesiaEvents");

            migrationBuilder.DropColumn(
                name: "RouteItemId",
                schema: "emr",
                table: "AnaesthesiaEvents");
        }
    }
}
