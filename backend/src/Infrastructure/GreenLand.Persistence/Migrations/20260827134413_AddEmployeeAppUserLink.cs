using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeAppUserLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AppUserId",
                schema: "hr",
                table: "Employees",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Employees_AppUserId",
                schema: "hr",
                table: "Employees",
                column: "AppUserId",
                unique: true,
                filter: "\"AppUserId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Employees_AppUsers_AppUserId",
                schema: "hr",
                table: "Employees",
                column: "AppUserId",
                principalSchema: "shared",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Employees_AppUsers_AppUserId",
                schema: "hr",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_Employees_AppUserId",
                schema: "hr",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "AppUserId",
                schema: "hr",
                table: "Employees");
        }
    }
}
