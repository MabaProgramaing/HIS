using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyBranchOnDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CurrencyRevaluationEntries_AccountId_CurrencyCode_PeriodEnd~",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "TaxTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "SupplierPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "SalesOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "Quotations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "CustomerPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WarehouseCompanies",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseCompanies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WarehouseCompanies_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "billing",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WarehouseCompanies_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaxTransactions_CompanyId",
                schema: "billing",
                table: "TaxTransactions",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_BranchId",
                schema: "billing",
                table: "SupplierPayments",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CompanyId",
                schema: "billing",
                table: "SalesOrders",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_BranchId",
                schema: "billing",
                table: "SalesInvoices",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_CompanyId",
                schema: "billing",
                table: "Quotations",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_BranchId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_BranchId",
                schema: "billing",
                table: "CustomerPayments",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_CurrencyRevaluationEntries_AccountId_CurrencyCode_PeriodEnd~",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                columns: new[] { "AccountId", "CurrencyCode", "PeriodEndDate", "CompanyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurrencyRevaluationEntries_CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseCompanies_CompanyId",
                schema: "billing",
                table: "WarehouseCompanies",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseCompanies_WarehouseId",
                schema: "billing",
                table: "WarehouseCompanies",
                column: "WarehouseId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_CurrencyRevaluationEntries_Companies_CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPayments_Branches_BranchId",
                schema: "billing",
                table: "CustomerPayments",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_Branches_BranchId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Companies_CompanyId",
                schema: "billing",
                table: "Quotations",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_Branches_BranchId",
                schema: "billing",
                table: "SalesInvoices",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Companies_CompanyId",
                schema: "billing",
                table: "SalesOrders",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_Branches_BranchId",
                schema: "billing",
                table: "SupplierPayments",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TaxTransactions_Companies_CompanyId",
                schema: "billing",
                table: "TaxTransactions",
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
                name: "FK_CurrencyRevaluationEntries_Companies_CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPayments_Branches_BranchId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_Branches_BranchId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Companies_CompanyId",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Branches_BranchId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Companies_CompanyId",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_Branches_BranchId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_TaxTransactions_Companies_CompanyId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropTable(
                name: "WarehouseCompanies",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_TaxTransactions_CompanyId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_BranchId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_CompanyId",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_BranchId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_CompanyId",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_BranchId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_BranchId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropIndex(
                name: "IX_CurrencyRevaluationEntries_AccountId_CurrencyCode_PeriodEnd~",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.DropIndex(
                name: "IX_CurrencyRevaluationEntries_CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.CreateIndex(
                name: "IX_CurrencyRevaluationEntries_AccountId_CurrencyCode_PeriodEnd~",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                columns: new[] { "AccountId", "CurrencyCode", "PeriodEndDate" },
                unique: true);
        }
    }
}
