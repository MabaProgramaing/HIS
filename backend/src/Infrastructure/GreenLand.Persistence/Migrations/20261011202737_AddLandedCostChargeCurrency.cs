using System;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <summary>
    /// Landed-cost charges can be billed in a foreign currency (spec §44-45). Amount stays the base-currency figure the
    /// allocation spreads and posts; the document amount, currency and rate are recorded alongside it. Existing charges
    /// are base-currency, so their document amount is their base amount and their rate is 1.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261011202737_AddLandedCostChargeCurrency")]
    public partial class AddLandedCostChargeCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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

            // Every existing charge is in the base currency, so its billed amount is its base amount.
            migrationBuilder.Sql("UPDATE billing.\"LandedCostCharges\" SET \"DocumentAmount\" = \"Amount\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "CurrencyCode", schema: "billing", table: "LandedCostCharges");

            migrationBuilder.DropColumn(name: "DocumentAmount", schema: "billing", table: "LandedCostCharges");

            migrationBuilder.DropColumn(name: "ExchangeRate", schema: "billing", table: "LandedCostCharges");

            migrationBuilder.DropColumn(name: "ExchangeRateDate", schema: "billing", table: "LandedCostCharges");

            migrationBuilder.DropColumn(name: "ExchangeRateSource", schema: "billing", table: "LandedCostCharges");
        }
    }
}
