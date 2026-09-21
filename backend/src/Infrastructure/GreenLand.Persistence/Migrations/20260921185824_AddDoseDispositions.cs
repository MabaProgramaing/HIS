using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDoseDispositions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DoseDispositions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationAdministrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScheduledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AdministrationStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ActionAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ActionByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyReturnId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_DoseDispositions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DoseDispositions_AppUsers_ActionByUserId",
                        column: x => x.ActionByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DoseDispositions_ClinicalCatalogItems_ReasonItemId",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DoseDispositions_MedicationAdministrations_MedicationAdmini~",
                        column: x => x.MedicationAdministrationId,
                        principalSchema: "emr",
                        principalTable: "MedicationAdministrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DoseDispositions_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DoseDispositions_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DoseDispositions_PharmacyReturns_PharmacyReturnId",
                        column: x => x.PharmacyReturnId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DoseDispositions_Action",
                schema: "pharmacy",
                table: "DoseDispositions",
                column: "Action");

            migrationBuilder.CreateIndex(
                name: "IX_DoseDispositions_ActionByUserId",
                schema: "pharmacy",
                table: "DoseDispositions",
                column: "ActionByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DoseDispositions_MedicationAdministrationId",
                schema: "pharmacy",
                table: "DoseDispositions",
                column: "MedicationAdministrationId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DoseDispositions_PatientId",
                schema: "pharmacy",
                table: "DoseDispositions",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_DoseDispositions_PharmacyOrderId_ScheduledAt",
                schema: "pharmacy",
                table: "DoseDispositions",
                columns: new[] { "PharmacyOrderId", "ScheduledAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DoseDispositions_PharmacyReturnId",
                schema: "pharmacy",
                table: "DoseDispositions",
                column: "PharmacyReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_DoseDispositions_ReasonItemId",
                schema: "pharmacy",
                table: "DoseDispositions",
                column: "ReasonItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DoseDispositions",
                schema: "pharmacy");
        }
    }
}
