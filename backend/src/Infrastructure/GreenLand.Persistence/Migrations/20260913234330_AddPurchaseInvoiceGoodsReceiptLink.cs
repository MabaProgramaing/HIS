using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPurchaseInvoiceGoodsReceiptLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PurchaseInvoiceReferenceId",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_PurchaseInvoiceReferenceId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "PurchaseInvoiceReferenceId",
                unique: true,
                filter: "\"PurchaseInvoiceReferenceId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_PurchaseInvoiceReferences_PurchaseInvoiceR~",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "PurchaseInvoiceReferenceId",
                principalSchema: "inventory",
                principalTable: "PurchaseInvoiceReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_PurchaseInvoiceReferences_PurchaseInvoiceR~",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_PurchaseInvoiceReferenceId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "PurchaseInvoiceReferenceId",
                schema: "billing",
                table: "PurchaseInvoices");
        }
    }
}
