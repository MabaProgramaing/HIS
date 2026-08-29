using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddItemClassification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ItemClassifications",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Abc = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: true),
                    Ved = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    AnnualConsumptionValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    CumulativeValuePercent = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true),
                    AbcCalculatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AbcPeriodStart = table.Column<DateOnly>(type: "date", nullable: true),
                    AbcPeriodEnd = table.Column<DateOnly>(type: "date", nullable: true),
                    VedSetByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    VedSetAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    VedRationale = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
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
                    table.PrimaryKey("PK_ItemClassifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItemClassifications_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ItemClassifications_Abc",
                schema: "inventory",
                table: "ItemClassifications",
                column: "Abc");

            migrationBuilder.CreateIndex(
                name: "IX_ItemClassifications_ItemId",
                schema: "inventory",
                table: "ItemClassifications",
                column: "ItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ItemClassifications_Ved",
                schema: "inventory",
                table: "ItemClassifications",
                column: "Ved");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ItemClassifications",
                schema: "inventory");
        }
    }
}
