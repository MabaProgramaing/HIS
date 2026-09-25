using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRoundingPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RoundingPolicies",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PriceDecimals = table.Column<int>(type: "integer", nullable: false),
                    PriceMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    LineDecimals = table.Column<int>(type: "integer", nullable: false),
                    LineMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    InvoiceDecimals = table.Column<int>(type: "integer", nullable: false),
                    InvoiceMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    TaxDecimals = table.Column<int>(type: "integer", nullable: false),
                    TaxMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ExchangeRateDecimals = table.Column<int>(type: "integer", nullable: false),
                    ExchangeRateMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    CurrencyMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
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
                    table.PrimaryKey("PK_RoundingPolicies", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoundingPolicies",
                schema: "billing");
        }
    }
}
