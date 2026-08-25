using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWarehouseDepthAndType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AddressLine1",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddressLine2",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CapacityNotes",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDepartmentDestination",
                schema: "inventory",
                table: "Warehouses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ManagerContact",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ManagerName",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Region",
                schema: "inventory",
                table: "Warehouses",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Type",
                schema: "inventory",
                table: "Warehouses",
                type: "integer",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AddressLine1",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "AddressLine2",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "CapacityNotes",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "City",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "IsDepartmentDestination",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "ManagerContact",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "ManagerName",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "Region",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "Type",
                schema: "inventory",
                table: "Warehouses");
        }
    }
}
