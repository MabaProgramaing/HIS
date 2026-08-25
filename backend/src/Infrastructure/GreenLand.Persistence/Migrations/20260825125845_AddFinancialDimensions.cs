using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFinancialDimensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CostCenterId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProfitCenterId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BillingCostCenters",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ParentCostCenterId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_BillingCostCenters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingCostCenters_BillingCostCenters_ParentCostCenterId",
                        column: x => x.ParentCostCenterId,
                        principalSchema: "billing",
                        principalTable: "BillingCostCenters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProfitCenters",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_ProfitCenters", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_CostCenterId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "CostCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_ProfitCenterId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "ProfitCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingCostCenters_Code",
                schema: "billing",
                table: "BillingCostCenters",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingCostCenters_ParentCostCenterId",
                schema: "billing",
                table: "BillingCostCenters",
                column: "ParentCostCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_ProfitCenters_Code",
                schema: "billing",
                table: "ProfitCenters",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_BillingCostCenters_CostCenterId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "CostCenterId",
                principalSchema: "billing",
                principalTable: "BillingCostCenters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_ProfitCenters_ProfitCenterId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "ProfitCenterId",
                principalSchema: "billing",
                principalTable: "ProfitCenters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_BillingCostCenters_CostCenterId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_ProfitCenters_ProfitCenterId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropTable(
                name: "BillingCostCenters",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "ProfitCenters",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_CostCenterId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_ProfitCenterId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "CostCenterId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "ProfitCenterId",
                schema: "billing",
                table: "JournalEntryLines");
        }
    }
}
