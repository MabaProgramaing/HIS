using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomerPaymentRefunds",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerPaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    CashAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerPaymentRefunds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentRefunds_Accounts_CashAccountId",
                        column: x => x.CashAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomerPaymentRefunds_CustomerPayments_CustomerPaymentId",
                        column: x => x.CustomerPaymentId,
                        principalSchema: "billing",
                        principalTable: "CustomerPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierPaymentRefunds",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierPaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    CashAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierPaymentRefunds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierPaymentRefunds_Accounts_CashAccountId",
                        column: x => x.CashAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierPaymentRefunds_SupplierPayments_SupplierPaymentId",
                        column: x => x.SupplierPaymentId,
                        principalSchema: "billing",
                        principalTable: "SupplierPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentRefunds_CashAccountId",
                schema: "billing",
                table: "CustomerPaymentRefunds",
                column: "CashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPaymentRefunds_CustomerPaymentId",
                schema: "billing",
                table: "CustomerPaymentRefunds",
                column: "CustomerPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPaymentRefunds_CashAccountId",
                schema: "billing",
                table: "SupplierPaymentRefunds",
                column: "CashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPaymentRefunds_SupplierPaymentId",
                schema: "billing",
                table: "SupplierPaymentRefunds",
                column: "SupplierPaymentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerPaymentRefunds",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SupplierPaymentRefunds",
                schema: "billing");
        }
    }
}
