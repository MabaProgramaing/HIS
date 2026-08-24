using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddImagingDicomIdentifiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SeriesInstanceUid",
                schema: "emr",
                table: "ImagingStudies",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SopInstanceUid",
                schema: "emr",
                table: "ImagingStudies",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StudyInstanceUid",
                schema: "emr",
                table: "ImagingStudies",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SeriesInstanceUid",
                schema: "emr",
                table: "ImagingStudies");

            migrationBuilder.DropColumn(
                name: "SopInstanceUid",
                schema: "emr",
                table: "ImagingStudies");

            migrationBuilder.DropColumn(
                name: "StudyInstanceUid",
                schema: "emr",
                table: "ImagingStudies");
        }
    }
}
