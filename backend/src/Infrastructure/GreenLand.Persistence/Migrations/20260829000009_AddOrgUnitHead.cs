using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrgUnitHead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "HeadEmployeeId",
                schema: "hr",
                table: "OrgUnits",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrgUnits_HeadEmployeeId",
                schema: "hr",
                table: "OrgUnits",
                column: "HeadEmployeeId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrgUnits_Employees_HeadEmployeeId",
                schema: "hr",
                table: "OrgUnits",
                column: "HeadEmployeeId",
                principalSchema: "hr",
                principalTable: "Employees",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrgUnits_Employees_HeadEmployeeId",
                schema: "hr",
                table: "OrgUnits");

            migrationBuilder.DropIndex(
                name: "IX_OrgUnits_HeadEmployeeId",
                schema: "hr",
                table: "OrgUnits");

            migrationBuilder.DropColumn(
                name: "HeadEmployeeId",
                schema: "hr",
                table: "OrgUnits");
        }
    }
}
