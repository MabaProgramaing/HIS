using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPerformanceReviewSelfAssessmentAndCalibration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CalibrationCompletedAt",
                schema: "hr",
                table: "PerformanceReviews",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SelfAssessmentComments",
                schema: "hr",
                table: "PerformanceReviews",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SelfAssessmentSkipped",
                schema: "hr",
                table: "PerformanceReviews",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SelfAssessmentSubmittedAt",
                schema: "hr",
                table: "PerformanceReviews",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SelfAttendanceScore",
                schema: "hr",
                table: "PerformanceReviews",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SelfBehaviorScore",
                schema: "hr",
                table: "PerformanceReviews",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SelfCompetenciesScore",
                schema: "hr",
                table: "PerformanceReviews",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SelfGoalsScore",
                schema: "hr",
                table: "PerformanceReviews",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CalibrationCompletedAt",
                schema: "hr",
                table: "PerformanceReviews");

            migrationBuilder.DropColumn(
                name: "SelfAssessmentComments",
                schema: "hr",
                table: "PerformanceReviews");

            migrationBuilder.DropColumn(
                name: "SelfAssessmentSkipped",
                schema: "hr",
                table: "PerformanceReviews");

            migrationBuilder.DropColumn(
                name: "SelfAssessmentSubmittedAt",
                schema: "hr",
                table: "PerformanceReviews");

            migrationBuilder.DropColumn(
                name: "SelfAttendanceScore",
                schema: "hr",
                table: "PerformanceReviews");

            migrationBuilder.DropColumn(
                name: "SelfBehaviorScore",
                schema: "hr",
                table: "PerformanceReviews");

            migrationBuilder.DropColumn(
                name: "SelfCompetenciesScore",
                schema: "hr",
                table: "PerformanceReviews");

            migrationBuilder.DropColumn(
                name: "SelfGoalsScore",
                schema: "hr",
                table: "PerformanceReviews");
        }
    }
}
