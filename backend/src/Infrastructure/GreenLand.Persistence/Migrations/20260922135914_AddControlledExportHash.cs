using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddControlledExportHash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContentHash",
                schema: "pharmacy",
                table: "ControlledAccessRecords",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ControlledCategoryItemId",
                schema: "pharmacy",
                table: "ControlledAccessRecords",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ControlledAccessRecords_ContentHash",
                schema: "pharmacy",
                table: "ControlledAccessRecords",
                column: "ContentHash");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledAccessRecords_ControlledCategoryItemId",
                schema: "pharmacy",
                table: "ControlledAccessRecords",
                column: "ControlledCategoryItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_ControlledAccessRecords_ClinicalCatalogItems_ControlledCate~",
                schema: "pharmacy",
                table: "ControlledAccessRecords",
                column: "ControlledCategoryItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ControlledAccessRecords_ClinicalCatalogItems_ControlledCate~",
                schema: "pharmacy",
                table: "ControlledAccessRecords");

            migrationBuilder.DropIndex(
                name: "IX_ControlledAccessRecords_ContentHash",
                schema: "pharmacy",
                table: "ControlledAccessRecords");

            migrationBuilder.DropIndex(
                name: "IX_ControlledAccessRecords_ControlledCategoryItemId",
                schema: "pharmacy",
                table: "ControlledAccessRecords");

            migrationBuilder.DropColumn(
                name: "ContentHash",
                schema: "pharmacy",
                table: "ControlledAccessRecords");

            migrationBuilder.DropColumn(
                name: "ControlledCategoryItemId",
                schema: "pharmacy",
                table: "ControlledAccessRecords");
        }
    }
}
