using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TimelineSummaryKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SummaryKey",
                schema: "emr",
                table: "ClinicalTimelineEvents",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SummaryParams",
                schema: "emr",
                table: "ClinicalTimelineEvents",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SummaryKey",
                schema: "emr",
                table: "ClinicalTimelineEvents");

            migrationBuilder.DropColumn(
                name: "SummaryParams",
                schema: "emr",
                table: "ClinicalTimelineEvents");
        }
    }
}
