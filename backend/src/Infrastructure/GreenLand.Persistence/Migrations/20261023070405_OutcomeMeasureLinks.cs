using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OutcomeMeasureLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FollowUpId",
                schema: "emr",
                table: "OutcomeMeasures",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequiredOutcomeInstrumentCodes",
                schema: "emr",
                table: "FollowUps",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OutcomeInstrumentCode",
                schema: "emr",
                table: "CarePlans",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "OutcomeTargetDate",
                schema: "emr",
                table: "CarePlans",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OutcomeTargetScore",
                schema: "emr",
                table: "CarePlans",
                type: "numeric(9,2)",
                precision: 9,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMeasures_FollowUpId",
                schema: "emr",
                table: "OutcomeMeasures",
                column: "FollowUpId");

            migrationBuilder.AddForeignKey(
                name: "FK_OutcomeMeasures_FollowUps_FollowUpId",
                schema: "emr",
                table: "OutcomeMeasures",
                column: "FollowUpId",
                principalSchema: "emr",
                principalTable: "FollowUps",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OutcomeMeasures_FollowUps_FollowUpId",
                schema: "emr",
                table: "OutcomeMeasures");

            migrationBuilder.DropIndex(
                name: "IX_OutcomeMeasures_FollowUpId",
                schema: "emr",
                table: "OutcomeMeasures");

            migrationBuilder.DropColumn(
                name: "FollowUpId",
                schema: "emr",
                table: "OutcomeMeasures");

            migrationBuilder.DropColumn(
                name: "RequiredOutcomeInstrumentCodes",
                schema: "emr",
                table: "FollowUps");

            migrationBuilder.DropColumn(
                name: "OutcomeInstrumentCode",
                schema: "emr",
                table: "CarePlans");

            migrationBuilder.DropColumn(
                name: "OutcomeTargetDate",
                schema: "emr",
                table: "CarePlans");

            migrationBuilder.DropColumn(
                name: "OutcomeTargetScore",
                schema: "emr",
                table: "CarePlans");
        }
    }
}
