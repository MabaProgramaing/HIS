using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyOnDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "SupplierPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "CustomerPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_CompanyId",
                schema: "billing",
                table: "SupplierPayments",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_CompanyId",
                schema: "billing",
                table: "SalesInvoices",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_CompanyId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CompanyId",
                schema: "billing",
                table: "CustomerPayments",
                column: "CompanyId");

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPayments_Companies_CompanyId",
                schema: "billing",
                table: "CustomerPayments",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_Companies_CompanyId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_Companies_CompanyId",
                schema: "billing",
                table: "SalesInvoices",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_Companies_CompanyId",
                schema: "billing",
                table: "SupplierPayments",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPayments_Companies_CompanyId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_Companies_CompanyId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Companies_CompanyId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_Companies_CompanyId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_CompanyId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_CompanyId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_CompanyId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_CompanyId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "CustomerPayments");
        }
    }
}
