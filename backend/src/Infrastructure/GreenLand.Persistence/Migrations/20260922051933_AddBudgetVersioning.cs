using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBudgetVersioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SourceBudgetId",
                schema: "billing",
                table: "Budgets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_SourceBudgetId",
                schema: "billing",
                table: "Budgets",
                column: "SourceBudgetId");

            migrationBuilder.AddForeignKey(
                name: "FK_Budgets_Budgets_SourceBudgetId",
                schema: "billing",
                table: "Budgets",
                column: "SourceBudgetId",
                principalSchema: "billing",
                principalTable: "Budgets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Budgets_Budgets_SourceBudgetId",
                schema: "billing",
                table: "Budgets");

            migrationBuilder.DropIndex(
                name: "IX_Budgets_SourceBudgetId",
                schema: "billing",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "SourceBudgetId",
                schema: "billing",
                table: "Budgets");
        }
    }
}
