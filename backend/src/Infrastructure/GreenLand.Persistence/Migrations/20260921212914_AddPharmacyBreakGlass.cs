using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyBreakGlass : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PharmacyBreakGlassAccesses",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AppUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    OpenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewOutcome = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    ReviewNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_PharmacyBreakGlassAccesses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyBreakGlassAccesses_AppUsers_AppUserId",
                        column: x => x.AppUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyBreakGlassAccesses_AppUsers_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyBreakGlassAccesses_ClinicalCatalogItems_ReasonItemId",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyBreakGlassAccesses_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyBreakGlassAccesses_AppUserId_PatientId_ExpiresAt",
                schema: "pharmacy",
                table: "PharmacyBreakGlassAccesses",
                columns: new[] { "AppUserId", "PatientId", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyBreakGlassAccesses_PatientId",
                schema: "pharmacy",
                table: "PharmacyBreakGlassAccesses",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyBreakGlassAccesses_ReasonItemId",
                schema: "pharmacy",
                table: "PharmacyBreakGlassAccesses",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyBreakGlassAccesses_ReviewedAt",
                schema: "pharmacy",
                table: "PharmacyBreakGlassAccesses",
                column: "ReviewedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyBreakGlassAccesses_ReviewedByUserId",
                schema: "pharmacy",
                table: "PharmacyBreakGlassAccesses",
                column: "ReviewedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PharmacyBreakGlassAccesses",
                schema: "pharmacy");
        }
    }
}
