using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClientApplicationAccessLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AllowedIpRangeList",
                schema: "integration",
                table: "ClientApplications",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "RateLimitPerMinute",
                schema: "integration",
                table: "ClientApplications",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AllowedIpRangeList",
                schema: "integration",
                table: "ClientApplications");

            migrationBuilder.DropColumn(
                name: "RateLimitPerMinute",
                schema: "integration",
                table: "ClientApplications");
        }
    }
}
