using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStorageLocationHierarchyAndFacility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FacilityId",
                schema: "inventory",
                table: "Warehouses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AllowedCategoryId",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Capacity",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Level",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Logical");

            migrationBuilder.AddColumn<string>(
                name: "LocationType",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Normal");

            migrationBuilder.AddColumn<decimal>(
                name: "MaxTemperatureCelsius",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MinTemperatureCelsius",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentLocationId",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecurityClass",
                schema: "inventory",
                table: "WarehouseLocations",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_FacilityId",
                schema: "inventory",
                table: "Warehouses",
                column: "FacilityId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseLocations_ParentLocationId",
                schema: "inventory",
                table: "WarehouseLocations",
                column: "ParentLocationId");

            migrationBuilder.AddForeignKey(
                name: "FK_WarehouseLocations_WarehouseLocations_ParentLocationId",
                schema: "inventory",
                table: "WarehouseLocations",
                column: "ParentLocationId",
                principalSchema: "inventory",
                principalTable: "WarehouseLocations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WarehouseLocations_WarehouseLocations_ParentLocationId",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropIndex(
                name: "IX_Warehouses_FacilityId",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropIndex(
                name: "IX_WarehouseLocations_ParentLocationId",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "FacilityId",
                schema: "inventory",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "AllowedCategoryId",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "Capacity",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "Level",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "LocationType",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "MaxTemperatureCelsius",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "MinTemperatureCelsius",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "ParentLocationId",
                schema: "inventory",
                table: "WarehouseLocations");

            migrationBuilder.DropColumn(
                name: "SecurityClass",
                schema: "inventory",
                table: "WarehouseLocations");
        }
    }
}
