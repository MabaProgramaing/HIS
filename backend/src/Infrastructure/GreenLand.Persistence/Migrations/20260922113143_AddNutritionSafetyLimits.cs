using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNutritionSafetyLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PrecipitationFactorPerUnit",
                schema: "pharmacy",
                table: "NutritionComponentProfiles",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Role",
                schema: "pharmacy",
                table: "NutritionComponentProfiles",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "NutritionAccessRoute",
                schema: "pharmacy",
                table: "CompoundingOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NutritionSafetyLimits",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LimitType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AccessRoute = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    MaximumValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Reference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_NutritionSafetyLimits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PreparationNutritionFactors",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundedPreparationId = table.Column<Guid>(type: "uuid", nullable: false),
                    NutritionComponentItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    ComponentName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    UnitItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    NutritionComponentProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    KilocaloriesPerUnit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    MilliosmolesPerUnit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    MillilitresPerUnit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    Role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PrecipitationFactorPerUnit = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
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
                    table.PrimaryKey("PK_PreparationNutritionFactors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PreparationNutritionFactors_ClinicalCatalogItems_NutritionC~",
                        column: x => x.NutritionComponentItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationNutritionFactors_ClinicalCatalogItems_UnitItemId",
                        column: x => x.UnitItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreparationNutritionFactors_CompoundedPreparations_Compound~",
                        column: x => x.CompoundedPreparationId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundedPreparations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PreparationNutritionFactors_NutritionComponentProfiles_Nutr~",
                        column: x => x.NutritionComponentProfileId,
                        principalSchema: "pharmacy",
                        principalTable: "NutritionComponentProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NutritionSafetyLimits_LimitType_AccessRoute",
                schema: "pharmacy",
                table: "NutritionSafetyLimits",
                columns: new[] { "LimitType", "AccessRoute" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationNutritionFactors_CompoundedPreparationId",
                schema: "pharmacy",
                table: "PreparationNutritionFactors",
                column: "CompoundedPreparationId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationNutritionFactors_NutritionComponentItemId",
                schema: "pharmacy",
                table: "PreparationNutritionFactors",
                column: "NutritionComponentItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationNutritionFactors_NutritionComponentProfileId",
                schema: "pharmacy",
                table: "PreparationNutritionFactors",
                column: "NutritionComponentProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_PreparationNutritionFactors_UnitItemId",
                schema: "pharmacy",
                table: "PreparationNutritionFactors",
                column: "UnitItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NutritionSafetyLimits",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PreparationNutritionFactors",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "PrecipitationFactorPerUnit",
                schema: "pharmacy",
                table: "NutritionComponentProfiles");

            migrationBuilder.DropColumn(
                name: "Role",
                schema: "pharmacy",
                table: "NutritionComponentProfiles");

            migrationBuilder.DropColumn(
                name: "NutritionAccessRoute",
                schema: "pharmacy",
                table: "CompoundingOrders");
        }
    }
}
