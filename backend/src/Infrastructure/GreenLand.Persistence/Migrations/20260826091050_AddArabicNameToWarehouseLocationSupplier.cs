using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddArabicNameToWarehouseLocationSupplier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ArabicName",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArabicName",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArabicName",
                schema: "inventory",
                table: "Suppliers",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ArabicName",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "ArabicName",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "ArabicName",
                schema: "inventory",
                table: "Suppliers");
        }
    }
}
