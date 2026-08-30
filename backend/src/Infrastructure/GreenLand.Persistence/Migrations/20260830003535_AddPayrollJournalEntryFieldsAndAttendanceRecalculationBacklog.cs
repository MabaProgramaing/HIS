using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPayrollJournalEntryFieldsAndAttendanceRecalculationBacklog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BatchNumber",
                schema: "hr",
                table: "PayrollJournalEntries",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Checksum",
                schema: "hr",
                table: "PayrollJournalEntries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExportedAt",
                schema: "hr",
                table: "PayrollJournalEntries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "hr",
                table: "PayrollJournalEntries",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "SkippedAttendanceRecalculations",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RawAttendanceTransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    AttendanceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DetectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_SkippedAttendanceRecalculations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SkippedAttendanceRecalculations_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SkippedAttendanceRecalculations_RawAttendanceTransactions_R~",
                        column: x => x.RawAttendanceTransactionId,
                        principalSchema: "hr",
                        principalTable: "RawAttendanceTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PayrollJournalEntries_BatchNumber",
                schema: "hr",
                table: "PayrollJournalEntries",
                column: "BatchNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SkippedAttendanceRecalculations_EmployeeId_AttendanceDate",
                schema: "hr",
                table: "SkippedAttendanceRecalculations",
                columns: new[] { "EmployeeId", "AttendanceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SkippedAttendanceRecalculations_IsDeleted",
                schema: "hr",
                table: "SkippedAttendanceRecalculations",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SkippedAttendanceRecalculations_RawAttendanceTransactionId",
                schema: "hr",
                table: "SkippedAttendanceRecalculations",
                column: "RawAttendanceTransactionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SkippedAttendanceRecalculations",
                schema: "hr");

            migrationBuilder.DropIndex(
                name: "IX_PayrollJournalEntries_BatchNumber",
                schema: "hr",
                table: "PayrollJournalEntries");

            migrationBuilder.DropColumn(
                name: "BatchNumber",
                schema: "hr",
                table: "PayrollJournalEntries");

            migrationBuilder.DropColumn(
                name: "Checksum",
                schema: "hr",
                table: "PayrollJournalEntries");

            migrationBuilder.DropColumn(
                name: "ExportedAt",
                schema: "hr",
                table: "PayrollJournalEntries");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "hr",
                table: "PayrollJournalEntries");
        }
    }
}
