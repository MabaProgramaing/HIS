using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrgUnitParentHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrgUnitParentHistories",
                schema: "hr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrgUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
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
                    table.PrimaryKey("PK_OrgUnitParentHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrgUnitParentHistories_OrgUnits_OrgUnitId",
                        column: x => x.OrgUnitId,
                        principalSchema: "hr",
                        principalTable: "OrgUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrgUnitParentHistories_OrgUnits_ParentId",
                        column: x => x.ParentId,
                        principalSchema: "hr",
                        principalTable: "OrgUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrgUnitParentHistories_IsDeleted",
                schema: "hr",
                table: "OrgUnitParentHistories",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OrgUnitParentHistories_OrgUnitId_EffectiveFrom",
                schema: "hr",
                table: "OrgUnitParentHistories",
                columns: new[] { "OrgUnitId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_OrgUnitParentHistories_ParentId",
                schema: "hr",
                table: "OrgUnitParentHistories",
                column: "ParentId");

            // Backfill one history row per pre-existing OrgUnit, using its current parent and its own
            // CreatedAt as the effective date -- the most honest available fact for "when did this unit
            // start reporting to this parent" for a row that predates this migration (this codebase's
            // standing backfill discipline), not an arbitrary placeholder.
            migrationBuilder.Sql(
                """
                INSERT INTO hr."OrgUnitParentHistories" ("Id", "OrgUnitId", "ParentId", "EffectiveFrom", "CreatedAt", "IsDeleted", "RowVersion")
                SELECT gen_random_uuid(), "Id", "ParentId", CAST("CreatedAt" AS date), "CreatedAt", false, '\x'::bytea
                FROM hr."OrgUnits";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrgUnitParentHistories",
                schema: "hr");
        }
    }
}
