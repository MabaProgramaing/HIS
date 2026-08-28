using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCreditDebitNoteCancellation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing rows (created before Status existed) were all implicitly Posted -- Cancelled
            // wasn't reachable until this migration's own feature slice, so defaulting to "" would
            // leave any pre-existing note with a Status EF can't parse back into the enum.
            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "billing",
                table: "SupplierDebitNotes",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Posted");

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "billing",
                table: "CustomerCreditNotes",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Posted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Status",
                schema: "billing",
                table: "SupplierDebitNotes");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "billing",
                table: "CustomerCreditNotes");
        }
    }
}
