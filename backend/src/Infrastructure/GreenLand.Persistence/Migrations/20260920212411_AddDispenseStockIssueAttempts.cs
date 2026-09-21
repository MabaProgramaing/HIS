using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDispenseStockIssueAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastStockIssueAttemptAt",
                schema: "pharmacy",
                table: "Dispenses",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StockIssueAttemptCount",
                schema: "pharmacy",
                table: "Dispenses",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastStockIssueAttemptAt",
                schema: "pharmacy",
                table: "Dispenses");

            migrationBuilder.DropColumn(
                name: "StockIssueAttemptCount",
                schema: "pharmacy",
                table: "Dispenses");
        }
    }
}
