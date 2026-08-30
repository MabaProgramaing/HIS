using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StockCountAndExpiry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CountType",
                schema: "inventory",
                table: "CycleCounts",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "CycleCount");

            migrationBuilder.AddColumn<bool>(
                name: "IsBlind",
                schema: "inventory",
                table: "CycleCounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "FirstCountedQuantity",
                schema: "inventory",
                table: "CycleCountLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LocationId",
                schema: "inventory",
                table: "CycleCountLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecountReason",
                schema: "inventory",
                table: "CycleCountLines",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StockLotId",
                schema: "inventory",
                table: "CycleCountLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StockSerialId",
                schema: "inventory",
                table: "CycleCountLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StockStatus",
                schema: "inventory",
                table: "CycleCountLines",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Available");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CountType",
                schema: "inventory",
                table: "CycleCounts");

            migrationBuilder.DropColumn(
                name: "IsBlind",
                schema: "inventory",
                table: "CycleCounts");

            migrationBuilder.DropColumn(
                name: "FirstCountedQuantity",
                schema: "inventory",
                table: "CycleCountLines");

            migrationBuilder.DropColumn(
                name: "LocationId",
                schema: "inventory",
                table: "CycleCountLines");

            migrationBuilder.DropColumn(
                name: "RecountReason",
                schema: "inventory",
                table: "CycleCountLines");

            migrationBuilder.DropColumn(
                name: "StockLotId",
                schema: "inventory",
                table: "CycleCountLines");

            migrationBuilder.DropColumn(
                name: "StockSerialId",
                schema: "inventory",
                table: "CycleCountLines");

            migrationBuilder.DropColumn(
                name: "StockStatus",
                schema: "inventory",
                table: "CycleCountLines");
        }
    }
}
