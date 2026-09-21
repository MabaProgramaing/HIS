using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyAuthorizationRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PharmacyAuthorizationRequests",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ClinicalRationaleItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    RationaleNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RequestedFormularyStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    RequestVersion = table.Column<int>(type: "integer", nullable: false),
                    WorkflowInstanceId = table.Column<Guid>(type: "uuid", nullable: true),
                    WorkflowTaskId = table.Column<Guid>(type: "uuid", nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    WorkflowRequestVersion = table.Column<int>(type: "integer", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecisionReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    WasEmergencyOverride = table.Column<bool>(type: "boolean", nullable: false),
                    OverriddenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    OverriddenByUserId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_PharmacyAuthorizationRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyAuthorizationRequests_AppUsers_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAuthorizationRequests_AppUsers_OverriddenByUserId",
                        column: x => x.OverriddenByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAuthorizationRequests_AppUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAuthorizationRequests_ClinicalCatalogItems_Clinical~",
                        column: x => x.ClinicalRationaleItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAuthorizationRequests_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAuthorizationRequests_MedicationConcepts_Medication~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAuthorizationRequests_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAuthorizationRequests_PharmacyLocations_PharmacyLoc~",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyAuthorizationRequests_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_ClinicalRationaleItemId",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                column: "ClinicalRationaleItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_DecidedByUserId",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_EncounterId",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_Kind_Status",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                columns: new[] { "Kind", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_MedicationConceptId",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_OverriddenByUserId",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                column: "OverriddenByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_PatientId",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_PharmacyLocationId",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_PharmacyOrderId_Status",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                columns: new[] { "PharmacyOrderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_RequestedByUserId",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyAuthorizationRequests_WorkflowInstanceId",
                schema: "pharmacy",
                table: "PharmacyAuthorizationRequests",
                column: "WorkflowInstanceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PharmacyAuthorizationRequests",
                schema: "pharmacy");
        }
    }
}
