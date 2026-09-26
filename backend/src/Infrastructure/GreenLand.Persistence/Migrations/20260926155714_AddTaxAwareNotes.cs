using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTaxAwareNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceLineNumber",
                schema: "billing",
                table: "TaxTransactions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxAmount",
                schema: "billing",
                table: "SupplierDebitNotes",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxAmount",
                schema: "billing",
                table: "CustomerCreditNotes",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_TaxTransactions_ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions",
                column: "ReversesTaxTransactionId");

            migrationBuilder.AddForeignKey(
                name: "FK_TaxTransactions_TaxTransactions_ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions",
                column: "ReversesTaxTransactionId",
                principalSchema: "billing",
                principalTable: "TaxTransactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Invoice postings always described their tax transactions as "<number> line <n>", so the line each
            // one was charged on can be recovered for invoices posted before it was stored; returns need it.
            migrationBuilder.Sql("""
                UPDATE billing."TaxTransactions" AS t
                SET "SourceLineNumber" = CAST(substring(t."Description" from ' line ([0-9]+)$') AS integer)
                FROM billing."JournalEntries" AS e
                WHERE e."Id" = t."JournalEntryId"
                  AND e."SourceType" IN ('SalesInvoice', 'PurchaseInvoice')
                  AND t."Description" ~ ' line [0-9]+$';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TaxTransactions_TaxTransactions_ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropIndex(
                name: "IX_TaxTransactions_ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropColumn(
                name: "ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropColumn(
                name: "SourceLineNumber",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropColumn(
                name: "TaxAmount",
                schema: "billing",
                table: "SupplierDebitNotes");

            migrationBuilder.DropColumn(
                name: "TaxAmount",
                schema: "billing",
                table: "CustomerCreditNotes");
        }
    }
}
