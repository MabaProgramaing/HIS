using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalespeople : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SalespersonId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Salespeople",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    CommissionPercentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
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
                    table.PrimaryKey("PK_Salespeople", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_SalespersonId",
                schema: "billing",
                table: "SalesInvoices",
                column: "SalespersonId");

            migrationBuilder.CreateIndex(
                name: "IX_Salespeople_Code",
                schema: "billing",
                table: "Salespeople",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_Salespeople_SalespersonId",
                schema: "billing",
                table: "SalesInvoices",
                column: "SalespersonId",
                principalSchema: "billing",
                principalTable: "Salespeople",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Salespeople_SalespersonId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropTable(
                name: "Salespeople",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_SalespersonId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "SalespersonId",
                schema: "billing",
                table: "SalesInvoices");
        }
    }
}
