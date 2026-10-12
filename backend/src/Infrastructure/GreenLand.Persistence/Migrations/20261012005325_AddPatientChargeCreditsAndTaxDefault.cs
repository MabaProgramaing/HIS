using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPatientChargeCreditsAndTaxDefault : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreditNoteId",
                schema: "billing",
                table: "PatientCharges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CreditedQuantity",
                schema: "billing",
                table: "PatientCharges",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "DefaultTaxCodeId",
                schema: "billing",
                table: "PatientChargePolicies",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_CreditNoteId",
                schema: "billing",
                table: "PatientCharges",
                column: "CreditNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientChargePolicies_DefaultTaxCodeId",
                schema: "billing",
                table: "PatientChargePolicies",
                column: "DefaultTaxCodeId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientChargePolicies_TaxCodes_DefaultTaxCodeId",
                schema: "billing",
                table: "PatientChargePolicies",
                column: "DefaultTaxCodeId",
                principalSchema: "billing",
                principalTable: "TaxCodes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PatientCharges_CustomerCreditNotes_CreditNoteId",
                schema: "billing",
                table: "PatientCharges",
                column: "CreditNoteId",
                principalSchema: "billing",
                principalTable: "CustomerCreditNotes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PatientChargePolicies_TaxCodes_DefaultTaxCodeId",
                schema: "billing",
                table: "PatientChargePolicies");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientCharges_CustomerCreditNotes_CreditNoteId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropIndex(
                name: "IX_PatientCharges_CreditNoteId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropIndex(
                name: "IX_PatientChargePolicies_DefaultTaxCodeId",
                schema: "billing",
                table: "PatientChargePolicies");

            migrationBuilder.DropColumn(
                name: "CreditNoteId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "CreditedQuantity",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "DefaultTaxCodeId",
                schema: "billing",
                table: "PatientChargePolicies");
        }
    }
}
