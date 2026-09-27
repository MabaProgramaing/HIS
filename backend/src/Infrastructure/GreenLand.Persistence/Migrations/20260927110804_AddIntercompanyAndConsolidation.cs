using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIntercompanyAndConsolidation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "IntercompanyTransactions",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FromCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    TransactionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FiscalPeriodId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    FromAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    DueFromAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    DueToAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    VoidJournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_IntercompanyTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Accounts_DueFromAccountId",
                        column: x => x.DueFromAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Accounts_DueToAccountId",
                        column: x => x.DueToAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Accounts_FromAccountId",
                        column: x => x.FromAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Accounts_ToAccountId",
                        column: x => x.ToAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Companies_FromCompanyId",
                        column: x => x.FromCompanyId,
                        principalSchema: "billing",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Companies_ToCompanyId",
                        column: x => x.ToCompanyId,
                        principalSchema: "billing",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_FiscalPeriods_FiscalPeriodId",
                        column: x => x.FiscalPeriodId,
                        principalSchema: "billing",
                        principalTable: "FiscalPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalSchema: "billing",
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_JournalEntries_VoidJournalEntryId",
                        column: x => x.VoidJournalEntryId,
                        principalSchema: "billing",
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "IntercompanyPartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_DueFromAccountId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "DueFromAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_DueToAccountId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "DueToAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_FiscalPeriodId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "FiscalPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_FromAccountId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "FromAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_FromCompanyId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "FromCompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_JournalEntryId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_Number",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_ToAccountId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "ToAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_ToCompanyId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "ToCompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_VoidJournalEntryId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "VoidJournalEntryId");

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_Companies_IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "IntercompanyPartnerId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Reversals used to copy only cost/profit centre, so an undone entry left its company, branch, project... figures
            // standing. Give each reversal line the dimensions of the original line it mirrors -- matched on the entry pair,
            // account, swapped amounts, currency, cost/profit centre and position -- and only where it has none yet.
            migrationBuilder.Sql("""
                WITH o AS (
                    SELECT l.*, row_number() OVER (PARTITION BY l."JournalEntryId", l."AccountId", l."DebitAmount", l."CreditAmount", l."CurrencyCode",
                                                   l."CostCenterId", l."ProfitCenterId" ORDER BY l."Id") AS rn
                    FROM billing."JournalEntryLines" l),
                r AS (
                    SELECT l.*, e."ReversalOfJournalEntryId",
                           row_number() OVER (PARTITION BY l."JournalEntryId", l."AccountId", l."DebitAmount", l."CreditAmount", l."CurrencyCode",
                                              l."CostCenterId", l."ProfitCenterId" ORDER BY l."Id") AS rn
                    FROM billing."JournalEntryLines" l
                    JOIN billing."JournalEntries" e ON e."Id" = l."JournalEntryId"
                    WHERE e."ReversalOfJournalEntryId" IS NOT NULL)
                UPDATE billing."JournalEntryLines" AS t
                SET "CompanyId" = o."CompanyId", "BranchId" = o."BranchId", "DepartmentId" = o."DepartmentId", "ProjectId" = o."ProjectId",
                    "BusinessUnitId" = o."BusinessUnitId", "EmployeeId" = o."EmployeeId", "SalesChannelId" = o."SalesChannelId",
                    "RegionId" = o."RegionId", "ContractId" = o."ContractId", "CustomDimensionId" = o."CustomDimensionId"
                FROM r JOIN o ON o."JournalEntryId" = r."ReversalOfJournalEntryId"
                    AND o."AccountId" = r."AccountId" AND o."DebitAmount" = r."CreditAmount" AND o."CreditAmount" = r."DebitAmount"
                    AND o."CurrencyCode" = r."CurrencyCode"
                    AND o."CostCenterId" IS NOT DISTINCT FROM r."CostCenterId" AND o."ProfitCenterId" IS NOT DISTINCT FROM r."ProfitCenterId"
                    AND o.rn = r.rn
                WHERE t."Id" = r."Id"
                  AND COALESCE(t."CompanyId", t."BranchId", t."DepartmentId", t."ProjectId", t."BusinessUnitId", t."EmployeeId",
                               t."SalesChannelId", t."RegionId", t."ContractId", t."CustomDimensionId") IS NULL
                  AND COALESCE(o."CompanyId", o."BranchId", o."DepartmentId", o."ProjectId", o."BusinessUnitId", o."EmployeeId",
                               o."SalesChannelId", o."RegionId", o."ContractId", o."CustomDimensionId") IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_Companies_IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropTable(
                name: "IntercompanyTransactions",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines");
        }
    }
}
