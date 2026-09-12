using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddItemGlobalIdentifiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Gtin",
                schema: "inventory",
                table: "Items",
                type: "character varying(14)",
                maxLength: 14,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UdiDeviceIdentifier",
                schema: "inventory",
                table: "Items",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UdiIssuingAgency",
                schema: "inventory",
                table: "Items",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Items_Gtin",
                schema: "inventory",
                table: "Items",
                column: "Gtin",
                unique: true,
                filter: "\"Gtin\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Items_UdiDeviceIdentifier",
                schema: "inventory",
                table: "Items",
                column: "UdiDeviceIdentifier",
                filter: "\"UdiDeviceIdentifier\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Items_Gtin",
                schema: "inventory",
                table: "Items");

            migrationBuilder.DropIndex(
                name: "IX_Items_UdiDeviceIdentifier",
                schema: "inventory",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "Gtin",
                schema: "inventory",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "UdiDeviceIdentifier",
                schema: "inventory",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "UdiIssuingAgency",
                schema: "inventory",
                table: "Items");
        }
    }
}
