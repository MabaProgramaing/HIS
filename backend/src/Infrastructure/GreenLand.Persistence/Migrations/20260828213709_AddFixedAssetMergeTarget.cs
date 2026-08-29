using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFixedAssetMergeTarget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MergedIntoFixedAssetId",
                schema: "billing",
                table: "FixedAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FixedAssets_MergedIntoFixedAssetId",
                schema: "billing",
                table: "FixedAssets",
                column: "MergedIntoFixedAssetId");

            migrationBuilder.AddForeignKey(
                name: "FK_FixedAssets_FixedAssets_MergedIntoFixedAssetId",
                schema: "billing",
                table: "FixedAssets",
                column: "MergedIntoFixedAssetId",
                principalSchema: "billing",
                principalTable: "FixedAssets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FixedAssets_FixedAssets_MergedIntoFixedAssetId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropIndex(
                name: "IX_FixedAssets_MergedIntoFixedAssetId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropColumn(
                name: "MergedIntoFixedAssetId",
                schema: "billing",
                table: "FixedAssets");
        }
    }
}
