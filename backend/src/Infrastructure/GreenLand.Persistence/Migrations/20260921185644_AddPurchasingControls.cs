using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPurchasingControls : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "MatchOverriddenAt",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MatchOverriddenBy",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MatchOverrideReason",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProcurementStatus",
                schema: "billing",
                table: "BillingSuppliers",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ProcurementStatusChangedAt",
                schema: "billing",
                table: "BillingSuppliers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProcurementStatusReason",
                schema: "billing",
                table: "BillingSuppliers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MatchOverriddenAt",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "MatchOverriddenBy",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "MatchOverrideReason",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "ProcurementStatus",
                schema: "billing",
                table: "BillingSuppliers");

            migrationBuilder.DropColumn(
                name: "ProcurementStatusChangedAt",
                schema: "billing",
                table: "BillingSuppliers");

            migrationBuilder.DropColumn(
                name: "ProcurementStatusReason",
                schema: "billing",
                table: "BillingSuppliers");
        }
    }
}
