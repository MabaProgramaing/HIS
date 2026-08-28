using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPartialPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_SalesInvoiceId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "PaymentId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "PaymentId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.AddColumn<decimal>(
                name: "AmountPaid",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "AmountPaid",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPayments",
                column: "PurchaseInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_SalesInvoiceId",
                schema: "billing",
                table: "CustomerPayments",
                column: "SalesInvoiceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_SalesInvoiceId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "AmountPaid",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "AmountPaid",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.AddColumn<Guid>(
                name: "PaymentId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PaymentId",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPayments",
                column: "PurchaseInvoiceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_SalesInvoiceId",
                schema: "billing",
                table: "CustomerPayments",
                column: "SalesInvoiceId",
                unique: true);
        }
    }
}
