using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddArabicNameToCategoryAndUom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ArabicName",
                schema: "inventory",
                table: "UnitsOfMeasure",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArabicName",
                schema: "inventory",
                table: "ItemCategories",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ArabicName",
                schema: "inventory",
                table: "UnitsOfMeasure");

            migrationBuilder.DropColumn(
                name: "ArabicName",
                schema: "inventory",
                table: "ItemCategories");
        }
    }
}
