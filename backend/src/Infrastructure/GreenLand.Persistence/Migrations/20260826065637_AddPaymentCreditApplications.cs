using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentCreditApplications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AdvanceAccountId",
                schema: "billing",
                table: "SupplierPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AdvanceAccountId",
                schema: "billing",
                table: "CustomerPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CustomerPaymentCreditApplications",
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
                    table.PrimaryKey("PK_CustomerPaymentCreditApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentCreditApplications_CustomerPayments_Customer~",
                        column: x => x.CustomerPaymentId,
                        principalSchema: "billing",
                        principalTable: "CustomerPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentCreditApplications_SalesInvoices_SalesInvoic~",
                        column: x => x.SalesInvoiceId,
                        principalSchema: "billing",
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierPaymentCreditApplications",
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
                    table.PrimaryKey("PK_SupplierPaymentCreditApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierPaymentCreditApplications_PurchaseInvoices_Purchase~",
                        column: x => x.PurchaseInvoiceId,
                        principalSchema: "billing",
                        principalTable: "PurchaseInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierPaymentCreditApplications_SupplierPayments_Supplier~",
                        column: x => x.SupplierPaymentId,
                        principalSchema: "billing",
                        principalTable: "SupplierPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_AdvanceAccountId",
                schema: "billing",
                table: "SupplierPayments",
                column: "AdvanceAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_AdvanceAccountId",
                schema: "billing",
                table: "CustomerPayments",
                column: "AdvanceAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentCreditApplications_CustomerPaymentId",
                schema: "billing",
                table: "CustomerPaymentCreditApplications",
                column: "CustomerPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentCreditApplications_SalesInvoiceId",
                schema: "billing",
                table: "CustomerPaymentCreditApplications",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPaymentCreditApplications_PurchaseInvoiceId",
                schema: "billing",
                table: "SupplierPaymentCreditApplications",
                column: "PurchaseInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPaymentCreditApplications_SupplierPaymentId",
                schema: "billing",
                table: "SupplierPaymentCreditApplications",
                column: "SupplierPaymentId");

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPayments_Accounts_AdvanceAccountId",
                schema: "billing",
                table: "CustomerPayments",
                column: "AdvanceAccountId",
                principalSchema: "billing",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_Accounts_AdvanceAccountId",
                schema: "billing",
                table: "SupplierPayments",
                column: "AdvanceAccountId",
                principalSchema: "billing",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPayments_Accounts_AdvanceAccountId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_Accounts_AdvanceAccountId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropTable(
                name: "CustomerPaymentCreditApplications",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SupplierPaymentCreditApplications",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_AdvanceAccountId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_AdvanceAccountId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "AdvanceAccountId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "AdvanceAccountId",
                schema: "billing",
                table: "CustomerPayments");
        }
    }
}
