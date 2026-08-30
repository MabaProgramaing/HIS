using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccrualsAndPrepaidSchedules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Accruals",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AccrualAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecognitionAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    EntryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReversalJournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_Accruals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Accruals_Accounts_AccrualAccountId",
                        column: x => x.AccrualAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Accruals_Accounts_RecognitionAccountId",
                        column: x => x.RecognitionAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PrepaidSchedules",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PrepaidAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecognitionAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_PrepaidSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrepaidSchedules_Accounts_PrepaidAccountId",
                        column: x => x.PrepaidAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrepaidSchedules_Accounts_RecognitionAccountId",
                        column: x => x.RecognitionAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PrepaidScheduleLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PrepaidScheduleId = table.Column<Guid>(type: "uuid", nullable: false),
                    FiscalPeriodId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Recognized = table.Column<bool>(type: "boolean", nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_PrepaidScheduleLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrepaidScheduleLines_FiscalPeriods_FiscalPeriodId",
                        column: x => x.FiscalPeriodId,
                        principalSchema: "billing",
                        principalTable: "FiscalPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrepaidScheduleLines_PrepaidSchedules_PrepaidScheduleId",
                        column: x => x.PrepaidScheduleId,
                        principalSchema: "billing",
                        principalTable: "PrepaidSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Accruals_AccrualAccountId",
                schema: "billing",
                table: "Accruals",
                column: "AccrualAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Accruals_Number",
                schema: "billing",
                table: "Accruals",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accruals_RecognitionAccountId",
                schema: "billing",
                table: "Accruals",
                column: "RecognitionAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PrepaidScheduleLines_FiscalPeriodId",
                schema: "billing",
                table: "PrepaidScheduleLines",
                column: "FiscalPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_PrepaidScheduleLines_PrepaidScheduleId_FiscalPeriodId",
                schema: "billing",
                table: "PrepaidScheduleLines",
                columns: new[] { "PrepaidScheduleId", "FiscalPeriodId" });

            migrationBuilder.CreateIndex(
                name: "IX_PrepaidSchedules_Number",
                schema: "billing",
                table: "PrepaidSchedules",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PrepaidSchedules_PrepaidAccountId",
                schema: "billing",
                table: "PrepaidSchedules",
                column: "PrepaidAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PrepaidSchedules_RecognitionAccountId",
                schema: "billing",
                table: "PrepaidSchedules",
                column: "RecognitionAccountId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Accruals",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PrepaidScheduleLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PrepaidSchedules",
                schema: "billing");
        }
    }
}
