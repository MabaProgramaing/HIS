using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiCurrencyDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "SupplierPayments",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "SupplierPayments",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "SupplierPayments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "SupplierPayments",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RealizedExchangeDifference",
                schema: "billing",
                table: "SupplierPayments",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "SupplierPaymentAllocations",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "SupplierDebitNotes",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmountSettled",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "SalesInvoices",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "SalesInvoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "SalesInvoices",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmountSettled",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "JournalEntryLines",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,6)",
                oldPrecision: 18,
                oldScale: 6);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "Customers",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "CustomerPayments",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "CustomerPayments",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "CustomerPayments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "CustomerPayments",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RealizedExchangeDifference",
                schema: "billing",
                table: "CustomerPayments",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "CustomerPaymentAllocations",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "CustomerCreditNotes",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "BillingSuppliers",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            // Everything recorded before this was in the base currency: stamp it with the base currency's code, book every
            // posted invoice at its own amount, and count what payments and notes already cleared as settled at rate 1.
            migrationBuilder.Sql("""
                UPDATE billing."SalesInvoices"
                SET "CurrencyCode" = (SELECT "Code" FROM billing."Currencies" WHERE "IsBaseCurrency" AND NOT "IsDeleted" LIMIT 1),
                    "BaseAmount" = CASE WHEN "JournalEntryId" IS NULL THEN 0 ELSE "Amount" END,
                    "BaseAmountSettled" = "AmountPaid" + "AmountCredited";

                UPDATE billing."PurchaseInvoices"
                SET "CurrencyCode" = (SELECT "Code" FROM billing."Currencies" WHERE "IsBaseCurrency" AND NOT "IsDeleted" LIMIT 1),
                    "BaseAmount" = CASE WHEN "JournalEntryId" IS NULL THEN 0 ELSE "Amount" END,
                    "BaseAmountSettled" = "AmountPaid" + "AmountCredited";

                UPDATE billing."CustomerPayments"
                SET "CurrencyCode" = (SELECT "Code" FROM billing."Currencies" WHERE "IsBaseCurrency" AND NOT "IsDeleted" LIMIT 1);

                UPDATE billing."SupplierPayments"
                SET "CurrencyCode" = (SELECT "Code" FROM billing."Currencies" WHERE "IsBaseCurrency" AND NOT "IsDeleted" LIMIT 1);

                UPDATE billing."CustomerPaymentAllocations" SET "BaseAmount" = "Amount";
                UPDATE billing."SupplierPaymentAllocations" SET "BaseAmount" = "Amount";
                UPDATE billing."CustomerCreditNotes" SET "BaseAmount" = "Amount";
                UPDATE billing."SupplierDebitNotes" SET "BaseAmount" = "Amount";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "RealizedExchangeDifference",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "SupplierPaymentAllocations");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "SupplierDebitNotes");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "BaseAmountSettled",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "BaseAmountSettled",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "RealizedExchangeDifference",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "CustomerPaymentAllocations");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "CustomerCreditNotes");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "BillingSuppliers");

            migrationBuilder.AlterColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "JournalEntryLines",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,8)",
                oldPrecision: 18,
                oldScale: 8);
        }
    }
}
