using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <summary>
    /// Adds the delivery-note void timestamp.
    ///
    /// <para>This migration also used to create <c>SalesReturns</c> and <c>SalesReturnLines</c> in an invoice-based
    /// shape, which came from a parallel branch. <c>20260927152929_AddSalesControlsReturnsRecurringInvoices</c> already
    /// creates both tables in the delivery-note-based shape the domain model uses, so running both made the second
    /// <c>CREATE TABLE</c> fail on any database built from the full history. Neither migration had reached
    /// <c>main</c>, so no deployed database had applied either; the duplicate creation was removed here rather than
    /// papered over with a corrective migration. The id is unchanged.</para>
    /// </summary>
    public partial class AddSalesReturnsDeliveryVoidCogsQuotationApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "VoidedAt",
                schema: "billing",
                table: "DeliveryNotes",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VoidedAt",
                schema: "billing",
                table: "DeliveryNotes");
        }
    }
}
