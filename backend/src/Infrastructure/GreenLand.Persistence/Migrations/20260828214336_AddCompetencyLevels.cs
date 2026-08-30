using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompetencyLevels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Default "Novice" for any pre-existing row is a backfill placeholder, not a recovered historical
            // fact -- neither table had a level concept before this migration, so there is no real level to
            // restore. "Novice" (the lowest tier) is the least presumptuous default: it never overstates a
            // pre-existing position requirement or a pre-existing assessment's rigor.
            migrationBuilder.AddColumn<string>(
                name: "RequiredLevel",
                schema: "hr",
                table: "PositionCompetencies",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Novice");

            migrationBuilder.AddColumn<string>(
                name: "AchievedLevel",
                schema: "hr",
                table: "EmployeeCompetencies",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Level",
                schema: "hr",
                table: "CompetencyAssessments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Novice");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequiredLevel",
                schema: "hr",
                table: "PositionCompetencies");

            migrationBuilder.DropColumn(
                name: "AchievedLevel",
                schema: "hr",
                table: "EmployeeCompetencies");

            migrationBuilder.DropColumn(
                name: "Level",
                schema: "hr",
                table: "CompetencyAssessments");
        }
    }
}
