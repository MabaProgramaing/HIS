using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesTerritories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SalesTerritoryId",
                schema: "billing",
                table: "Salespeople",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SalesTerritories",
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
                    table.PrimaryKey("PK_SalesTerritories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Salespeople_SalesTerritoryId",
                schema: "billing",
                table: "Salespeople",
                column: "SalesTerritoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesTerritories_Code",
                schema: "billing",
                table: "SalesTerritories",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Salespeople_SalesTerritories_SalesTerritoryId",
                schema: "billing",
                table: "Salespeople",
                column: "SalesTerritoryId",
                principalSchema: "billing",
                principalTable: "SalesTerritories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Salespeople_SalesTerritories_SalesTerritoryId",
                schema: "billing",
                table: "Salespeople");

            migrationBuilder.DropTable(
                name: "SalesTerritories",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_Salespeople_SalesTerritoryId",
                schema: "billing",
                table: "Salespeople");

            migrationBuilder.DropColumn(
                name: "SalesTerritoryId",
                schema: "billing",
                table: "Salespeople");
        }
    }
}
