using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyOrderVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PharmacyOrders_MedicationOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.AddColumn<string>(
                name: "AmendmentReason",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCurrentVersion",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "StatusBeforeHold",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupersedesPharmacyOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RetrospectiveCorrectionReasonItemId",
                schema: "pharmacy",
                table: "Dispenses",
                type: "uuid",
                nullable: true);

            // Every order that exists today is the live version of its clinical order -- there were
            // no other versions before this migration. Without this the new column would default to
            // false and every existing queue entry would fall out of intake, the queue and the board
            // at once (HIS-082).
            migrationBuilder.Sql(
                "UPDATE pharmacy.\"PharmacyOrders\" SET \"IsCurrentVersion\" = true;");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_MedicationOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "MedicationOrderId",
                unique: true,
                filter: "\"IsDeleted\" = false AND \"IsCurrentVersion\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_SupersedesPharmacyOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "SupersedesPharmacyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_Dispenses_RetrospectiveCorrectionReasonItemId",
                schema: "pharmacy",
                table: "Dispenses",
                column: "RetrospectiveCorrectionReasonItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_Dispenses_ClinicalCatalogItems_RetrospectiveCorrectionReaso~",
                schema: "pharmacy",
                table: "Dispenses",
                column: "RetrospectiveCorrectionReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PharmacyOrders_PharmacyOrders_SupersedesPharmacyOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "SupersedesPharmacyOrderId",
                principalSchema: "pharmacy",
                principalTable: "PharmacyOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Dispenses_ClinicalCatalogItems_RetrospectiveCorrectionReaso~",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropForeignKey(
                name: "FK_PharmacyOrders_PharmacyOrders_SupersedesPharmacyOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropIndex(
                name: "IX_PharmacyOrders_MedicationOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropIndex(
                name: "IX_PharmacyOrders_SupersedesPharmacyOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropIndex(
                name: "IX_Dispenses_RetrospectiveCorrectionReasonItemId",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropColumn(
                name: "AmendmentReason",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "IsCurrentVersion",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "StatusBeforeHold",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "SupersedesPharmacyOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "RetrospectiveCorrectionReasonItemId",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_MedicationOrderId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "MedicationOrderId",
                unique: true,
                filter: "\"IsDeleted\" = false");
        }
    }
}
