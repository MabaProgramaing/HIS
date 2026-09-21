using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierInvoiceNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SupplierInvoiceKey",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierInvoiceNumber",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_SupplierId_SupplierInvoiceKey",
                schema: "billing",
                table: "PurchaseInvoices",
                columns: new[] { "SupplierId", "SupplierInvoiceKey" },
                unique: true,
                filter: "\"SupplierInvoiceKey\" IS NOT NULL AND \"Status\" NOT IN ('Cancelled', 'Voided')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_SupplierId_SupplierInvoiceKey",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "SupplierInvoiceKey",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "SupplierInvoiceNumber",
                schema: "billing",
                table: "PurchaseInvoices");
        }
    }
}
