using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBonusQuantityAndCartonConversion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BonusQuantity",
                schema: "inventory",
                table: "PurchaseOrderLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitsPerCarton",
                schema: "inventory",
                table: "Items",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BonusQuantity",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BonusQuantity",
                schema: "inventory",
                table: "PurchaseOrderLines");

            migrationBuilder.DropColumn(
                name: "UnitsPerCarton",
                schema: "inventory",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "BonusQuantity",
                schema: "inventory",
                table: "GoodsReceiptLines");
        }
    }
}
