using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHrOffboarding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RehireOfEmployeeId",
                schema: "hr",
                table: "Employees",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OffboardingCases",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TerminationReason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    NoticeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    LastWorkingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    InitiatedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ExitInterviewCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    ExitInterviewNotes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    KnowledgeTransferCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    KnowledgeTransferNotes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ExperienceCertificateIssued = table.Column<bool>(type: "boolean", nullable: false),
                    FinalSettlementPayrollRunId = table.Column<Guid>(type: "uuid", nullable: true),
                    RehireEligible = table.Column<bool>(type: "boolean", nullable: true),
                    RehireNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ClosureNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_OffboardingCases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OffboardingCases_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OffboardingCases_PayrollRuns_FinalSettlementPayrollRunId",
                        column: x => x.FinalSettlementPayrollRunId,
                        principalSchema: "hr",
                        principalTable: "PayrollRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServiceBreaks",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                    BreakStart = table.Column<DateOnly>(type: "date", nullable: false),
                    BreakEnd = table.Column<DateOnly>(type: "date", nullable: true),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CountsAgainstSeniority = table.Column<bool>(type: "boolean", nullable: false),
                    CountsAgainstLeave = table.Column<bool>(type: "boolean", nullable: false),
                    CountsAgainstBenefits = table.Column<bool>(type: "boolean", nullable: false),
                    CountsAgainstEndOfService = table.Column<bool>(type: "boolean", nullable: false),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_ServiceBreaks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServiceBreaks_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OffboardingClearances",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OffboardingCaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Area = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CompletedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_OffboardingClearances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OffboardingClearances_OffboardingCases_OffboardingCaseId",
                        column: x => x.OffboardingCaseId,
                        principalSchema: "hr",
                        principalTable: "OffboardingCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Employees_RehireOfEmployeeId",
                schema: "hr",
                table: "Employees",
                column: "RehireOfEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_OffboardingCases_EmployeeId",
                schema: "hr",
                table: "OffboardingCases",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_OffboardingCases_FinalSettlementPayrollRunId",
                schema: "hr",
                table: "OffboardingCases",
                column: "FinalSettlementPayrollRunId");

            migrationBuilder.CreateIndex(
                name: "IX_OffboardingCases_IsDeleted",
                schema: "hr",
                table: "OffboardingCases",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OffboardingCases_Status",
                schema: "hr",
                table: "OffboardingCases",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OffboardingClearances_IsDeleted",
                schema: "hr",
                table: "OffboardingClearances",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OffboardingClearances_OffboardingCaseId",
                schema: "hr",
                table: "OffboardingClearances",
                column: "OffboardingCaseId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceBreaks_EmployeeId",
                schema: "hr",
                table: "ServiceBreaks",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceBreaks_IsDeleted",
                schema: "hr",
                table: "ServiceBreaks",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.AddForeignKey(
                name: "FK_Employees_Employees_RehireOfEmployeeId",
                schema: "hr",
                table: "Employees",
                column: "RehireOfEmployeeId",
                principalSchema: "hr",
                principalTable: "Employees",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Employees_Employees_RehireOfEmployeeId",
                schema: "hr",
                table: "Employees");

            migrationBuilder.DropTable(
                name: "OffboardingClearances",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "ServiceBreaks",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "OffboardingCases",
                schema: "hr");

            migrationBuilder.DropIndex(
                name: "IX_Employees_RehireOfEmployeeId",
                schema: "hr",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "RehireOfEmployeeId",
                schema: "hr",
                table: "Employees");
        }
    }
}
