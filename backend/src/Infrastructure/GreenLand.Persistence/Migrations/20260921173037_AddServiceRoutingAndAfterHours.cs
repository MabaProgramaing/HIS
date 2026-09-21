using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddServiceRoutingAndAfterHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RoutedAt",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoutingReason",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RoutingRuleId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AfterHoursFallbackLocationId",
                schema: "pharmacy",
                table: "PharmacyLocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresAfterHoursOverrideReason",
                schema: "pharmacy",
                table: "PharmacyLocations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AfterHoursEvents",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                    OverrideReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    HoursSummary = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_AfterHoursEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AfterHoursEvents_AppUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AfterHoursEvents_ClinicalCatalogItems_OverrideReasonItemId",
                        column: x => x.OverrideReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AfterHoursEvents_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AfterHoursEvents_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AfterHoursEvents_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyLocationHours",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OpensAt = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    ClosesAt = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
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
                    table.PrimaryKey("PK_PharmacyLocationHours", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyLocationHours_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RoutingRules",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EncounterType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    MedicationClass = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    WardId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetPharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequiresTargetOpen = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_RoutingRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoutingRules_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RoutingRules_PharmacyLocations_TargetPharmacyLocationId",
                        column: x => x.TargetPharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoutingRules_Wards_WardId",
                        column: x => x.WardId,
                        principalSchema: "emr",
                        principalTable: "Wards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLocations_AfterHoursFallbackLocationId",
                schema: "pharmacy",
                table: "PharmacyLocations",
                column: "AfterHoursFallbackLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_AfterHoursEvents_OverrideReasonItemId",
                schema: "pharmacy",
                table: "AfterHoursEvents",
                column: "OverrideReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_AfterHoursEvents_PatientId",
                schema: "pharmacy",
                table: "AfterHoursEvents",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_AfterHoursEvents_PharmacyLocationId_OccurredAt",
                schema: "pharmacy",
                table: "AfterHoursEvents",
                columns: new[] { "PharmacyLocationId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AfterHoursEvents_PharmacyOrderId",
                schema: "pharmacy",
                table: "AfterHoursEvents",
                column: "PharmacyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_AfterHoursEvents_UserId",
                schema: "pharmacy",
                table: "AfterHoursEvents",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLocationHours_PharmacyLocationId_Day",
                schema: "pharmacy",
                table: "PharmacyLocationHours",
                columns: new[] { "PharmacyLocationId", "Day" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RoutingRules_FacilityId",
                schema: "pharmacy",
                table: "RoutingRules",
                column: "FacilityId");

            migrationBuilder.CreateIndex(
                name: "IX_RoutingRules_IsActive_Sequence",
                schema: "pharmacy",
                table: "RoutingRules",
                columns: new[] { "IsActive", "Sequence" });

            migrationBuilder.CreateIndex(
                name: "IX_RoutingRules_TargetPharmacyLocationId",
                schema: "pharmacy",
                table: "RoutingRules",
                column: "TargetPharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_RoutingRules_WardId",
                schema: "pharmacy",
                table: "RoutingRules",
                column: "WardId");

            migrationBuilder.AddForeignKey(
                name: "FK_PharmacyLocations_PharmacyLocations_AfterHoursFallbackLocat~",
                schema: "pharmacy",
                table: "PharmacyLocations",
                column: "AfterHoursFallbackLocationId",
                principalSchema: "pharmacy",
                principalTable: "PharmacyLocations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PharmacyLocations_PharmacyLocations_AfterHoursFallbackLocat~",
                schema: "pharmacy",
                table: "PharmacyLocations");

            migrationBuilder.DropTable(
                name: "AfterHoursEvents",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyLocationHours",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "RoutingRules",
                schema: "pharmacy");

            migrationBuilder.DropIndex(
                name: "IX_PharmacyLocations_AfterHoursFallbackLocationId",
                schema: "pharmacy",
                table: "PharmacyLocations");

            migrationBuilder.DropColumn(
                name: "RoutedAt",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "RoutingReason",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "RoutingRuleId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "AfterHoursFallbackLocationId",
                schema: "pharmacy",
                table: "PharmacyLocations");

            migrationBuilder.DropColumn(
                name: "RequiresAfterHoursOverrideReason",
                schema: "pharmacy",
                table: "PharmacyLocations");
        }
    }
}
