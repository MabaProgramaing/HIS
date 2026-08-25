using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentCancellation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "billing",
                table: "SupplierPayments",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Posted");

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "billing",
                table: "CustomerPayments",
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
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "billing",
                table: "CustomerPayments");
        }
    }
}
