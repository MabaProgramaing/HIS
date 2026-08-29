using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPolicyEffectiveDating : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Nullable first, then backfilled from each row's own CreatedAt -- the most honest available
            // fact for "when did this version start applying" for a row that predates this migration,
            // rather than an arbitrary placeholder date (this codebase's standing backfill discipline).
            migrationBuilder.AddColumn<DateOnly>(
                name: "EffectiveFrom",
                schema: "hr",
                table: "LeavePolicies",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EffectiveFrom",
                schema: "hr",
                table: "EndOfServicePolicies",
                type: "date",
                nullable: true);

            migrationBuilder.Sql(@"UPDATE hr.""LeavePolicies"" SET ""EffectiveFrom"" = CAST(""CreatedAt"" AS date) WHERE ""EffectiveFrom"" IS NULL;");
            migrationBuilder.Sql(@"UPDATE hr.""EndOfServicePolicies"" SET ""EffectiveFrom"" = CAST(""CreatedAt"" AS date) WHERE ""EffectiveFrom"" IS NULL;");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "EffectiveFrom",
                schema: "hr",
                table: "LeavePolicies",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateOnly>(
                name: "EffectiveFrom",
                schema: "hr",
                table: "EndOfServicePolicies",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EffectiveFrom",
                schema: "hr",
                table: "LeavePolicies");

            migrationBuilder.DropColumn(
                name: "EffectiveFrom",
                schema: "hr",
                table: "EndOfServicePolicies");
        }
    }
}
