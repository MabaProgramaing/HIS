using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BillingPatientChargeBridge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "BillableServiceId",
                schema: "billing",
                table: "PatientCharges",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<decimal>(
                name: "CreditDueQuantity",
                schema: "billing",
                table: "PatientCharges",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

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
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "InventoryItemId",
                schema: "billing",
                table: "PatientCharges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InvoiceLineNumber",
                schema: "billing",
                table: "PatientCharges",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPriced",
                schema: "billing",
                table: "PatientCharges",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OriginalQuantity",
                schema: "billing",
                table: "PatientCharges",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReturnedAt",
                schema: "billing",
                table: "PatientCharges",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "LandedCostCharges",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DocumentAmount",
                schema: "billing",
                table: "LandedCostCharges",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "LandedCostCharges",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "LandedCostCharges",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "LandedCostCharges",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            // Every existing landed-cost charge is in the base currency, so its billed amount is its base amount;
            // every existing patient charge was charged at its current quantity.
            migrationBuilder.Sql("UPDATE billing.\"LandedCostCharges\" SET \"DocumentAmount\" = \"Amount\";");
            migrationBuilder.Sql("UPDATE billing.\"PatientCharges\" SET \"OriginalQuantity\" = \"Quantity\";");

            migrationBuilder.CreateTable(
                name: "PatientChargePolicies",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DefaultPriceListId = table.Column<Guid>(type: "uuid", nullable: true),
                    DefaultTaxCodeId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatientChargePolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientChargePolicies_PriceLists_DefaultPriceListId",
                        column: x => x.DefaultPriceListId,
                        principalSchema: "billing",
                        principalTable: "PriceLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientChargePolicies_TaxCodes_DefaultTaxCodeId",
                        column: x => x.DefaultTaxCodeId,
                        principalSchema: "billing",
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_CreditNoteId",
                schema: "billing",
                table: "PatientCharges",
                column: "CreditNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_InventoryItemId",
                schema: "billing",
                table: "PatientCharges",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientChargePolicies_DefaultPriceListId",
                schema: "billing",
                table: "PatientChargePolicies",
                column: "DefaultPriceListId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientChargePolicies_DefaultTaxCodeId",
                schema: "billing",
                table: "PatientChargePolicies",
                column: "DefaultTaxCodeId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientCharges_CustomerCreditNotes_CreditNoteId",
                schema: "billing",
                table: "PatientCharges",
                column: "CreditNoteId",
                principalSchema: "billing",
                principalTable: "CustomerCreditNotes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PatientCharges_Items_InventoryItemId",
                schema: "billing",
                table: "PatientCharges",
                column: "InventoryItemId",
                principalSchema: "inventory",
                principalTable: "Items",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PatientCharges_CustomerCreditNotes_CreditNoteId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientCharges_Items_InventoryItemId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropTable(
                name: "PatientChargePolicies",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_PatientCharges_CreditNoteId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropIndex(
                name: "IX_PatientCharges_InventoryItemId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "CreditDueQuantity",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "CreditNoteId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "CreditedQuantity",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "InventoryItemId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "InvoiceLineNumber",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "IsPriced",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "OriginalQuantity",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "ReturnedAt",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "LandedCostCharges");

            migrationBuilder.DropColumn(
                name: "DocumentAmount",
                schema: "billing",
                table: "LandedCostCharges");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "LandedCostCharges");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "LandedCostCharges");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "LandedCostCharges");

            migrationBuilder.AlterColumn<Guid>(
                name: "BillableServiceId",
                schema: "billing",
                table: "PatientCharges",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
