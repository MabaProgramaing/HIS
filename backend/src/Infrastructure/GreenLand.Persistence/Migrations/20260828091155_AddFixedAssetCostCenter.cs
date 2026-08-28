using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFixedAssetCostCenter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CostCenterId",
                schema: "billing",
                table: "FixedAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FixedAssets_CostCenterId",
                schema: "billing",
                table: "FixedAssets",
                column: "CostCenterId");

            migrationBuilder.AddForeignKey(
                name: "FK_FixedAssets_BillingCostCenters_CostCenterId",
                schema: "billing",
                table: "FixedAssets",
                column: "CostCenterId",
                principalSchema: "billing",
                principalTable: "BillingCostCenters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FixedAssets_BillingCostCenters_CostCenterId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropIndex(
                name: "IX_FixedAssets_CostCenterId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropColumn(
                name: "CostCenterId",
                schema: "billing",
                table: "FixedAssets");
        }
    }
}
