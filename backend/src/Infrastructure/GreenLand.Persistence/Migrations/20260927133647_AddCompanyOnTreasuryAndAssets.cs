using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyOnTreasuryAndAssets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "PrepaidSchedules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "PettyCashFunds",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "LandedCostAllocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "FixedAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "BankAccounts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "Accruals",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringJournalTemplateLines_CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PrepaidSchedules_CompanyId",
                schema: "billing",
                table: "PrepaidSchedules",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PettyCashFunds_CompanyId",
                schema: "billing",
                table: "PettyCashFunds",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostAllocations_CompanyId",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_FixedAssets_CompanyId",
                schema: "billing",
                table: "FixedAssets",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccounts_CompanyId",
                schema: "billing",
                table: "BankAccounts",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Accruals_CompanyId",
                schema: "billing",
                table: "Accruals",
                column: "CompanyId");

            migrationBuilder.AddForeignKey(
                name: "FK_Accruals_Companies_CompanyId",
                schema: "billing",
                table: "Accruals",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BankAccounts_Companies_CompanyId",
                schema: "billing",
                table: "BankAccounts",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FixedAssets_Companies_CompanyId",
                schema: "billing",
                table: "FixedAssets",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LandedCostAllocations_Companies_CompanyId",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PettyCashFunds_Companies_CompanyId",
                schema: "billing",
                table: "PettyCashFunds",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PrepaidSchedules_Companies_CompanyId",
                schema: "billing",
                table: "PrepaidSchedules",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RecurringJournalTemplateLines_Companies_CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accruals_Companies_CompanyId",
                schema: "billing",
                table: "Accruals");

            migrationBuilder.DropForeignKey(
                name: "FK_BankAccounts_Companies_CompanyId",
                schema: "billing",
                table: "BankAccounts");

            migrationBuilder.DropForeignKey(
                name: "FK_FixedAssets_Companies_CompanyId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropForeignKey(
                name: "FK_LandedCostAllocations_Companies_CompanyId",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropForeignKey(
                name: "FK_PettyCashFunds_Companies_CompanyId",
                schema: "billing",
                table: "PettyCashFunds");

            migrationBuilder.DropForeignKey(
                name: "FK_PrepaidSchedules_Companies_CompanyId",
                schema: "billing",
                table: "PrepaidSchedules");

            migrationBuilder.DropForeignKey(
                name: "FK_RecurringJournalTemplateLines_Companies_CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines");

            migrationBuilder.DropIndex(
                name: "IX_RecurringJournalTemplateLines_CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines");

            migrationBuilder.DropIndex(
                name: "IX_PrepaidSchedules_CompanyId",
                schema: "billing",
                table: "PrepaidSchedules");

            migrationBuilder.DropIndex(
                name: "IX_PettyCashFunds_CompanyId",
                schema: "billing",
                table: "PettyCashFunds");

            migrationBuilder.DropIndex(
                name: "IX_LandedCostAllocations_CompanyId",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropIndex(
                name: "IX_FixedAssets_CompanyId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropIndex(
                name: "IX_BankAccounts_CompanyId",
                schema: "billing",
                table: "BankAccounts");

            migrationBuilder.DropIndex(
                name: "IX_Accruals_CompanyId",
                schema: "billing",
                table: "Accruals");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "PrepaidSchedules");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "PettyCashFunds");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "BankAccounts");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "Accruals");
        }
    }
}
