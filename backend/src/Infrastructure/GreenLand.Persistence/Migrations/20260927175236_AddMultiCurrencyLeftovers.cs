using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiCurrencyLeftovers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ExchangeRates_CurrencyCode_EffectiveDate",
                schema: "billing",
                table: "ExchangeRates");

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "SalesOrders",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "SalesOrders",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "Quotations",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "Quotations",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "RateType",
                schema: "billing",
                table: "ExchangeRates",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Average");

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "BankAccounts",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_CurrencyCode_EffectiveDate_RateType",
                schema: "billing",
                table: "ExchangeRates",
                columns: new[] { "CurrencyCode", "EffectiveDate", "RateType" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ExchangeRates_CurrencyCode_EffectiveDate_RateType",
                schema: "billing",
                table: "ExchangeRates");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "RateType",
                schema: "billing",
                table: "ExchangeRates");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "BankAccounts");

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_CurrencyCode_EffectiveDate",
                schema: "billing",
                table: "ExchangeRates",
                columns: new[] { "CurrencyCode", "EffectiveDate" },
                unique: true);
        }
    }
}
