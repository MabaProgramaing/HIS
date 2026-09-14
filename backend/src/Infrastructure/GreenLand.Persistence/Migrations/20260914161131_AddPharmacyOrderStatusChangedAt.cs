using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyOrderStatusChangedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StatusChangedAt",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            // Existing orders have sat in their status since the last thing that touched them, or
            // since they arrived: the stage clock (HIS-062) starts there rather than at year 1.
            migrationBuilder.Sql("""
                UPDATE pharmacy."PharmacyOrders"
                SET "StatusChangedAt" = COALESCE("UpdatedAt", "ReceivedAt")
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StatusChangedAt",
                schema: "pharmacy",
                table: "PharmacyOrders");
        }
    }
}
