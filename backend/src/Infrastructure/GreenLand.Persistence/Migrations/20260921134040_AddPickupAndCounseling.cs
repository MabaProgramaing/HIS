using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPickupAndCounseling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CounselingPolicies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequireForControlled = table.Column<bool>(type: "boolean", nullable: false),
                    RequireForHighAlert = table.Column<bool>(type: "boolean", nullable: false),
                    RequireForHazardous = table.Column<bool>(type: "boolean", nullable: false),
                    RequireForFirstFill = table.Column<bool>(type: "boolean", nullable: false),
                    BlocksHandover = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_CounselingPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CounselingPolicies_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CounselingRecords",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacistUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Language = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    CounseledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_CounselingRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CounselingRecords_AppUsers_PharmacistUserId",
                        column: x => x.PharmacistUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CounselingRecords_ClinicalCatalogItems_ReasonItemId",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CounselingRecords_Dispenses_DispenseId",
                        column: x => x.DispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CounselingRecords_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DispenseHandovers",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientKind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    RecipientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IdentificationTypeItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    IdentificationReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RelationshipItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    SignatureDocumentReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    HandedOverAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    HandedOverByUserId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_DispenseHandovers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DispenseHandovers_AppUsers_HandedOverByUserId",
                        column: x => x.HandedOverByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseHandovers_ClinicalCatalogItems_IdentificationTypeIt~",
                        column: x => x.IdentificationTypeItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseHandovers_ClinicalCatalogItems_RelationshipItemId",
                        column: x => x.RelationshipItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseHandovers_Dispenses_DispenseId",
                        column: x => x.DispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DispenseHandovers_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PickupTickets",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    IssuedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    DailyOrdinal = table.Column<int>(type: "integer", nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CalledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CollectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PickupTickets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PickupTickets_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickupTickets_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CounselingTopicsCovered",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CounselingRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    TopicItemId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_CounselingTopicsCovered", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CounselingTopicsCovered_ClinicalCatalogItems_TopicItemId",
                        column: x => x.TopicItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CounselingTopicsCovered_CounselingRecords_CounselingRecordId",
                        column: x => x.CounselingRecordId,
                        principalSchema: "pharmacy",
                        principalTable: "CounselingRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CounselingPolicies_FacilityId",
                schema: "pharmacy",
                table: "CounselingPolicies",
                column: "FacilityId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CounselingRecords_DispenseId",
                schema: "pharmacy",
                table: "CounselingRecords",
                column: "DispenseId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CounselingRecords_PatientId_CounseledAt",
                schema: "pharmacy",
                table: "CounselingRecords",
                columns: new[] { "PatientId", "CounseledAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CounselingRecords_PharmacistUserId",
                schema: "pharmacy",
                table: "CounselingRecords",
                column: "PharmacistUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CounselingRecords_ReasonItemId",
                schema: "pharmacy",
                table: "CounselingRecords",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_CounselingRecords_Status",
                schema: "pharmacy",
                table: "CounselingRecords",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CounselingTopicsCovered_CounselingRecordId_TopicItemId",
                schema: "pharmacy",
                table: "CounselingTopicsCovered",
                columns: new[] { "CounselingRecordId", "TopicItemId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_CounselingTopicsCovered_TopicItemId",
                schema: "pharmacy",
                table: "CounselingTopicsCovered",
                column: "TopicItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseHandovers_DispenseId",
                schema: "pharmacy",
                table: "DispenseHandovers",
                column: "DispenseId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseHandovers_HandedOverByUserId",
                schema: "pharmacy",
                table: "DispenseHandovers",
                column: "HandedOverByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseHandovers_IdentificationTypeItemId",
                schema: "pharmacy",
                table: "DispenseHandovers",
                column: "IdentificationTypeItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DispenseHandovers_PatientId_HandedOverAt",
                schema: "pharmacy",
                table: "DispenseHandovers",
                columns: new[] { "PatientId", "HandedOverAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DispenseHandovers_RelationshipItemId",
                schema: "pharmacy",
                table: "DispenseHandovers",
                column: "RelationshipItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PickupTickets_PharmacyLocationId_IssuedOn_CollectedAt",
                schema: "pharmacy",
                table: "PickupTickets",
                columns: new[] { "PharmacyLocationId", "IssuedOn", "CollectedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PickupTickets_PharmacyLocationId_IssuedOn_DailyOrdinal",
                schema: "pharmacy",
                table: "PickupTickets",
                columns: new[] { "PharmacyLocationId", "IssuedOn", "DailyOrdinal" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PickupTickets_PharmacyOrderId",
                schema: "pharmacy",
                table: "PickupTickets",
                column: "PharmacyOrderId",
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CounselingPolicies",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CounselingTopicsCovered",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "DispenseHandovers",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PickupTickets",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "CounselingRecords",
                schema: "pharmacy");
        }
    }
}
