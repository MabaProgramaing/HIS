using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLotSelectionPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LotSelectionRule",
                schema: "pharmacy",
                table: "MedicationConcepts",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                // Existing concepts follow the spec default (§10: FEFO unless a medication-specific rule says otherwise).
                defaultValue: "Fefo");

            migrationBuilder.AddColumn<string>(
                name: "LotOverrideComment",
                schema: "pharmacy",
                table: "DispenseLines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LotSelectionPolicies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    ShelfLifeMarginDays = table.Column<int>(type: "integer", nullable: false),
                    AllowLotOverride = table.Column<bool>(type: "boolean", nullable: false),
                    AllowShortShelfLifeOverride = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_LotSelectionPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LotSelectionPolicies_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LotSelectionPolicies_FacilityId",
                schema: "pharmacy",
                table: "LotSelectionPolicies",
                column: "FacilityId",
                unique: true,
                filter: "\"IsDeleted\" = false AND \"FacilityId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LotSelectionPolicies",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "LotSelectionRule",
                schema: "pharmacy",
                table: "MedicationConcepts");

            migrationBuilder.DropColumn(
                name: "LotOverrideComment",
                schema: "pharmacy",
                table: "DispenseLines");
        }
    }
}
