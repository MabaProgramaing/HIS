using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_SupplierId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_CustomerId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                schema: "billing",
                table: "SupplierPayments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReferenceKey",
                schema: "billing",
                table: "SupplierPayments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                schema: "billing",
                table: "CustomerPayments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReferenceKey",
                schema: "billing",
                table: "CustomerPayments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_SupplierId_PaymentReferenceKey",
                schema: "billing",
                table: "SupplierPayments",
                columns: new[] { "SupplierId", "PaymentReferenceKey" },
                unique: true,
                filter: "\"PaymentReferenceKey\" IS NOT NULL AND \"Status\" <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CustomerId_PaymentReferenceKey",
                schema: "billing",
                table: "CustomerPayments",
                columns: new[] { "CustomerId", "PaymentReferenceKey" },
                unique: true,
                filter: "\"PaymentReferenceKey\" IS NOT NULL AND \"Status\" <> 'Cancelled'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_SupplierId_PaymentReferenceKey",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_CustomerId_PaymentReferenceKey",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "PaymentReferenceKey",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "PaymentReferenceKey",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_SupplierId",
                schema: "billing",
                table: "SupplierPayments",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CustomerId",
                schema: "billing",
                table: "CustomerPayments",
                column: "CustomerId");
        }
    }
}
