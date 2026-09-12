using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFacilityScopedDocumentNumbering : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_DocumentSequences",
                schema: "shared",
                table: "DocumentSequences");

            migrationBuilder.AddColumn<Guid>(
                name: "FacilityId",
                schema: "shared",
                table: "DocumentSequences",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddPrimaryKey(
                name: "PK_DocumentSequences",
                schema: "shared",
                table: "DocumentSequences",
                columns: new[] { "DocumentTypeKey", "Year", "FacilityId" });

            migrationBuilder.CreateTable(
                name: "DocumentNumberPolicies",
                schema: "shared",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentTypeKey = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    Prefix = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IncludeYear = table.Column<bool>(type: "boolean", nullable: false),
                    Padding = table.Column<int>(type: "integer", nullable: false),
                    Separator = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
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
                    table.PrimaryKey("PK_DocumentNumberPolicies", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentNumberPolicies_DocumentTypeKey_FacilityId",
                schema: "shared",
                table: "DocumentNumberPolicies",
                columns: new[] { "DocumentTypeKey", "FacilityId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentNumberPolicies",
                schema: "shared");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DocumentSequences",
                schema: "shared",
                table: "DocumentSequences");

            migrationBuilder.DropColumn(
                name: "FacilityId",
                schema: "shared",
                table: "DocumentSequences");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DocumentSequences",
                schema: "shared",
                table: "DocumentSequences",
                columns: new[] { "DocumentTypeKey", "Year" });
        }
    }
}
