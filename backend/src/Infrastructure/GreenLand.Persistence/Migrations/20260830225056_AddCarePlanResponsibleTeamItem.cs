using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCarePlanResponsibleTeamItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ResponsibleTeamItemId",
                schema: "emr",
                table: "CarePlans",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CarePlans_ResponsibleTeamItemId",
                schema: "emr",
                table: "CarePlans",
                column: "ResponsibleTeamItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_CarePlans_ClinicalCatalogItems_ResponsibleTeamItemId",
                schema: "emr",
                table: "CarePlans",
                column: "ResponsibleTeamItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CarePlans_ClinicalCatalogItems_ResponsibleTeamItemId",
                schema: "emr",
                table: "CarePlans");

            migrationBuilder.DropIndex(
                name: "IX_CarePlans_ResponsibleTeamItemId",
                schema: "emr",
                table: "CarePlans");

            migrationBuilder.DropColumn(
                name: "ResponsibleTeamItemId",
                schema: "emr",
                table: "CarePlans");
        }
    }
}
