using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFirstDoseTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FirstDoseTrackings",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Stage = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DispensedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeliveredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AdministeredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MedicationAdministrationId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastEvaluatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    BreachedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EscalatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClosureReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_FirstDoseTrackings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FirstDoseTrackings_MedicationAdministrations_MedicationAdmi~",
                        column: x => x.MedicationAdministrationId,
                        principalSchema: "emr",
                        principalTable: "MedicationAdministrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FirstDoseTrackings_MedicationOrders_MedicationOrderId",
                        column: x => x.MedicationOrderId,
                        principalSchema: "emr",
                        principalTable: "MedicationOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FirstDoseTrackings_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FirstDoseTrackings_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FirstDoseTrackings_MedicationAdministrationId",
                schema: "pharmacy",
                table: "FirstDoseTrackings",
                column: "MedicationAdministrationId");

            migrationBuilder.CreateIndex(
                name: "IX_FirstDoseTrackings_MedicationOrderId",
                schema: "pharmacy",
                table: "FirstDoseTrackings",
                column: "MedicationOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_FirstDoseTrackings_PatientId",
                schema: "pharmacy",
                table: "FirstDoseTrackings",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_FirstDoseTrackings_PharmacyOrderId",
                schema: "pharmacy",
                table: "FirstDoseTrackings",
                column: "PharmacyOrderId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_FirstDoseTrackings_ResolvedAt_VerifiedAt",
                schema: "pharmacy",
                table: "FirstDoseTrackings",
                columns: new[] { "ResolvedAt", "VerifiedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_FirstDoseTrackings_Stage",
                schema: "pharmacy",
                table: "FirstDoseTrackings",
                column: "Stage");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FirstDoseTrackings",
                schema: "pharmacy");
        }
    }
}
