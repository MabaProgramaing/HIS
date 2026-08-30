using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBankStatementLineMatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BankStatementLines_BankTransactions_MatchedBankTransactionId",
                schema: "billing",
                table: "BankStatementLines");

            migrationBuilder.DropIndex(
                name: "IX_BankStatementLines_MatchedBankTransactionId",
                schema: "billing",
                table: "BankStatementLines");

            migrationBuilder.CreateTable(
                name: "BankStatementLineMatches",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BankStatementLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    BankTransactionId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_BankStatementLineMatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankStatementLineMatches_BankStatementLines_BankStatementLi~",
                        column: x => x.BankStatementLineId,
                        principalSchema: "billing",
                        principalTable: "BankStatementLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BankStatementLineMatches_BankTransactions_BankTransactionId",
                        column: x => x.BankTransactionId,
                        principalSchema: "billing",
                        principalTable: "BankTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BankStatementLineMatches_BankStatementLineId",
                schema: "billing",
                table: "BankStatementLineMatches",
                column: "BankStatementLineId");

            migrationBuilder.CreateIndex(
                name: "IX_BankStatementLineMatches_BankTransactionId",
                schema: "billing",
                table: "BankStatementLineMatches",
                column: "BankTransactionId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            // Carry forward every match the old single-FK model already recorded before the column
            // that held it is dropped below -- this branch touches the live Cash/Bank slice's real
            // reconciliation data from earlier in this session, so nothing here may be silently lost.
            migrationBuilder.Sql(@"
                INSERT INTO billing.""BankStatementLineMatches"" (""Id"", ""BankStatementLineId"", ""BankTransactionId"", ""CreatedAt"", ""IsDeleted"", ""RowVersion"")
                SELECT gen_random_uuid(), ""Id"", ""MatchedBankTransactionId"", now(), false, '\x'::bytea
                FROM billing.""BankStatementLines""
                WHERE ""MatchedBankTransactionId"" IS NOT NULL;
            ");

            migrationBuilder.DropColumn(
                name: "MatchedBankTransactionId",
                schema: "billing",
                table: "BankStatementLines");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BankStatementLineMatches",
                schema: "billing");

            migrationBuilder.AddColumn<Guid>(
                name: "MatchedBankTransactionId",
                schema: "billing",
                table: "BankStatementLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankStatementLines_MatchedBankTransactionId",
                schema: "billing",
                table: "BankStatementLines",
                column: "MatchedBankTransactionId",
                unique: true,
                filter: "\"MatchedBankTransactionId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_BankStatementLines_BankTransactions_MatchedBankTransactionId",
                schema: "billing",
                table: "BankStatementLines",
                column: "MatchedBankTransactionId",
                principalSchema: "billing",
                principalTable: "BankTransactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
