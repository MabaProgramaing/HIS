using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBudgetLineDimensionScopes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_CostCenterId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "BudgetLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "billing",
                table: "BudgetLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                schema: "billing",
                table: "BudgetLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_BranchId",
                schema: "billing",
                table: "BudgetLines",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines",
                columns: new[] { "BudgetId", "AccountId", "FiscalPeriodId" });

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_DepartmentId",
                schema: "billing",
                table: "BudgetLines",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_ProjectId",
                schema: "billing",
                table: "BudgetLines",
                column: "ProjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetLines_Branches_BranchId",
                schema: "billing",
                table: "BudgetLines",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetLines_Departments_DepartmentId",
                schema: "billing",
                table: "BudgetLines",
                column: "DepartmentId",
                principalSchema: "billing",
                principalTable: "Departments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetLines_Projects_ProjectId",
                schema: "billing",
                table: "BudgetLines",
                column: "ProjectId",
                principalSchema: "billing",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BudgetLines_Branches_BranchId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetLines_Departments_DepartmentId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetLines_Projects_ProjectId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_BranchId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_DepartmentId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_ProjectId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_CostCenterId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines",
                columns: new[] { "BudgetId", "AccountId", "CostCenterId", "FiscalPeriodId" },
                unique: true,
                filter: "\"CostCenterId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines",
                columns: new[] { "BudgetId", "AccountId", "FiscalPeriodId" },
                unique: true,
                filter: "\"CostCenterId\" IS NULL");
        }
    }
}
