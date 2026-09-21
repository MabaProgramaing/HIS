using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyCredentialGating : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PharmacyPermissionSuspensions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AppUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    CredentialId = table.Column<Guid>(type: "uuid", nullable: true),
                    EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LiftedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LiftedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    LiftNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_PharmacyPermissionSuspensions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyPermissionSuspensions_AppUsers_AppUserId",
                        column: x => x.AppUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyPermissionSuspensions_AppUsers_LiftedByUserId",
                        column: x => x.LiftedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyPermissionSuspensions_Credentials_CredentialId",
                        column: x => x.CredentialId,
                        principalSchema: "hr",
                        principalTable: "Credentials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyPermissionSuspensions_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "hr",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyPermissionSuspensions_AppUserId_LiftedAt_EffectiveF~",
                schema: "pharmacy",
                table: "PharmacyPermissionSuspensions",
                columns: new[] { "AppUserId", "LiftedAt", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyPermissionSuspensions_CredentialId",
                schema: "pharmacy",
                table: "PharmacyPermissionSuspensions",
                column: "CredentialId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyPermissionSuspensions_EmployeeId",
                schema: "pharmacy",
                table: "PharmacyPermissionSuspensions",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyPermissionSuspensions_LiftedByUserId",
                schema: "pharmacy",
                table: "PharmacyPermissionSuspensions",
                column: "LiftedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PharmacyPermissionSuspensions",
                schema: "pharmacy");
        }
    }
}
