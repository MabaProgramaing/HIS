using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFrequencyDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FrequencyItemId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FrequencyDefinitions",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClinicalCatalogItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdministrationsPerCycle = table.Column<int>(type: "integer", nullable: false),
                    CycleHours = table.Column<int>(type: "integer", nullable: false),
                    IsAsNeeded = table.Column<bool>(type: "boolean", nullable: false),
                    MaxAdministrationsPerDay = table.Column<int>(type: "integer", nullable: true),
                    CycleDaysOn = table.Column<int>(type: "integer", nullable: true),
                    CycleDaysOff = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("PK_FrequencyDefinitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FrequencyDefinitions_ClinicalCatalogItems_ClinicalCatalogIt~",
                        column: x => x.ClinicalCatalogItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyOrders_FrequencyItemId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "FrequencyItemId");

            migrationBuilder.CreateIndex(
                name: "IX_FrequencyDefinitions_ClinicalCatalogItemId",
                schema: "emr",
                table: "FrequencyDefinitions",
                column: "ClinicalCatalogItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FrequencyDefinitions_IsDeleted",
                schema: "emr",
                table: "FrequencyDefinitions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.AddForeignKey(
                name: "FK_PharmacyOrders_ClinicalCatalogItems_FrequencyItemId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                column: "FrequencyItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PharmacyOrders_ClinicalCatalogItems_FrequencyItemId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropTable(
                name: "FrequencyDefinitions",
                schema: "emr");

            migrationBuilder.DropIndex(
                name: "IX_PharmacyOrders_FrequencyItemId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "FrequencyItemId",
                schema: "pharmacy",
                table: "PharmacyOrders");
        }
    }
}
