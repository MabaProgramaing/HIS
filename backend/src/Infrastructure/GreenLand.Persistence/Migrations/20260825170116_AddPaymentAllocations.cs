using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentAllocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPayments_SalesInvoices_SalesInvoiceId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_PurchaseInvoices_PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_SalesInvoiceId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.CreateTable(
                name: "CustomerPaymentAllocations",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerPaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerPaymentAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentAllocations_CustomerPayments_CustomerPayment~",
                        column: x => x.CustomerPaymentId,
                        principalSchema: "billing",
                        principalTable: "CustomerPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentAllocations_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalSchema: "billing",
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierPaymentAllocations",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierPaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierPaymentAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierPaymentAllocations_PurchaseInvoices_PurchaseInvoice~",
                        column: x => x.PurchaseInvoiceId,
                        principalSchema: "billing",
                        principalTable: "PurchaseInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierPaymentAllocations_SupplierPayments_SupplierPayment~",
                        column: x => x.SupplierPaymentId,
                        principalSchema: "billing",
                        principalTable: "SupplierPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentAllocations_CustomerPaymentId",
                schema: "billing",
                table: "CustomerPaymentAllocations",
                column: "CustomerPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentAllocations_SalesInvoiceId",
                schema: "billing",
                table: "CustomerPaymentAllocations",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPaymentAllocations_PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPaymentAllocations",
                column: "PurchaseInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPaymentAllocations_SupplierPaymentId",
                schema: "billing",
                table: "SupplierPaymentAllocations",
                column: "SupplierPaymentId");

            // Backfill: every existing CustomerPayment/SupplierPayment row was created back when
            // the payment had exactly one invoice (SalesInvoiceId/PurchaseInvoiceId), before
            // Payment Allocation existed -- turn that single link into the one allocation row it
            // implies, before the old column is dropped below and that link is lost for good.
            migrationBuilder.Sql(@"
                INSERT INTO billing.""CustomerPaymentAllocations"" (""Id"", ""CustomerPaymentId"", ""SalesInvoiceId"", ""Amount"")
                SELECT gen_random_uuid(), ""Id"", ""SalesInvoiceId"", ""Amount"" FROM billing.""CustomerPayments"";
            ");

            migrationBuilder.Sql(@"
                INSERT INTO billing.""SupplierPaymentAllocations"" (""Id"", ""SupplierPaymentId"", ""PurchaseInvoiceId"", ""Amount"")
                SELECT gen_random_uuid(), ""Id"", ""PurchaseInvoiceId"", ""Amount"" FROM billing.""SupplierPayments"";
            ");

            migrationBuilder.DropColumn(
                name: "PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "SalesInvoiceId",
                schema: "billing",
                table: "CustomerPayments");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerPaymentAllocations",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SupplierPaymentAllocations",
                schema: "billing");

            migrationBuilder.AddColumn<Guid>(
                name: "PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPayments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "SalesInvoiceId",
                schema: "billing",
                table: "CustomerPayments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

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

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPayments_SalesInvoices_SalesInvoiceId",
                schema: "billing",
                table: "CustomerPayments",
                column: "SalesInvoiceId",
                principalSchema: "billing",
                principalTable: "SalesInvoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_PurchaseInvoices_PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPayments",
                column: "PurchaseInvoiceId",
                principalSchema: "billing",
                principalTable: "PurchaseInvoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
