using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAssetCategoriesAndClasses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssetCategoryId",
                schema: "billing",
                table: "FixedAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AssetClassId",
                schema: "billing",
                table: "FixedAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AssetCategories",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AssetClasses",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AssetCategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetClasses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetClasses_AssetCategories_AssetCategoryId",
                        column: x => x.AssetCategoryId,
                        principalSchema: "billing",
                        principalTable: "AssetCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FixedAssets_AssetCategoryId",
                schema: "billing",
                table: "FixedAssets",
                column: "AssetCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_FixedAssets_AssetClassId",
                schema: "billing",
                table: "FixedAssets",
                column: "AssetClassId");

            migrationBuilder.CreateIndex(
                name: "IX_AssetCategories_Code",
                schema: "billing",
                table: "AssetCategories",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetClasses_AssetCategoryId",
                schema: "billing",
                table: "AssetClasses",
                column: "AssetCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_AssetClasses_Code",
                schema: "billing",
                table: "AssetClasses",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_FixedAssets_AssetCategories_AssetCategoryId",
                schema: "billing",
                table: "FixedAssets",
                column: "AssetCategoryId",
                principalSchema: "billing",
                principalTable: "AssetCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FixedAssets_AssetClasses_AssetClassId",
                schema: "billing",
                table: "FixedAssets",
                column: "AssetClassId",
                principalSchema: "billing",
                principalTable: "AssetClasses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FixedAssets_AssetCategories_AssetCategoryId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropForeignKey(
                name: "FK_FixedAssets_AssetClasses_AssetClassId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropTable(
                name: "AssetClasses",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "AssetCategories",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_FixedAssets_AssetCategoryId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropIndex(
                name: "IX_FixedAssets_AssetClassId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropColumn(
                name: "AssetCategoryId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropColumn(
                name: "AssetClassId",
                schema: "billing",
                table: "FixedAssets");
        }
    }
}
