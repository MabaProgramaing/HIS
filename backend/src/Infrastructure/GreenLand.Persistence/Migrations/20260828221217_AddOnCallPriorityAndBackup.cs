using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOnCallPriorityAndBackup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BackupEmployeeId",
                schema: "hr",
                table: "OnCallAssignments",
                type: "uuid",
                nullable: true);

            // Default 1 (not 0) for any pre-existing row -- OnCallAssignment.Create's own invariant requires
            // Priority >= 1, and 1 ("called first") is also the least presumptuous backfill: it never
            // implies a pre-existing assignment was meant to be lower-priority than it actually was.
            migrationBuilder.AddColumn<int>(
                name: "Priority",
                schema: "hr",
                table: "OnCallAssignments",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "IX_OnCallAssignments_BackupEmployeeId",
                schema: "hr",
                table: "OnCallAssignments",
                column: "BackupEmployeeId");

            migrationBuilder.AddForeignKey(
                name: "FK_OnCallAssignments_Employees_BackupEmployeeId",
                schema: "hr",
                table: "OnCallAssignments",
                column: "BackupEmployeeId",
                principalSchema: "hr",
                principalTable: "Employees",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OnCallAssignments_Employees_BackupEmployeeId",
                schema: "hr",
                table: "OnCallAssignments");

            migrationBuilder.DropIndex(
                name: "IX_OnCallAssignments_BackupEmployeeId",
                schema: "hr",
                table: "OnCallAssignments");

            migrationBuilder.DropColumn(
                name: "BackupEmployeeId",
                schema: "hr",
                table: "OnCallAssignments");

            migrationBuilder.DropColumn(
                name: "Priority",
                schema: "hr",
                table: "OnCallAssignments");
        }
    }
}
