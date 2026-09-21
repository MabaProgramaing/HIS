using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHighAlertAndLasaGovernance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HighAlertOverrides",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationClass = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Control = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    OverriddenByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OverriddenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_HighAlertOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HighAlertOverrides_AppUsers_OverriddenByUserId",
                        column: x => x.OverriddenByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HighAlertOverrides_ClinicalCatalogItems_ReasonItemId",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HighAlertOverrides_Dispenses_DispenseId",
                        column: x => x.DispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HighAlertOverrides_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HighAlertOverrides_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HighAlertPolicies",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationClass = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Control = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AllowOverride = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_HighAlertPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HighAlertPolicies_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LasaGroups",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_LasaGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LasaGroups_AppUsers_ApprovedByUserId",
                        column: x => x.ApprovedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LasaGroups_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LasaGroupMembers",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LasaGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    TallManName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_LasaGroupMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LasaGroupMembers_LasaGroups_LasaGroupId",
                        column: x => x.LasaGroupId,
                        principalSchema: "pharmacy",
                        principalTable: "LasaGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LasaGroupMembers_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HighAlertOverrides_DispenseId",
                schema: "pharmacy",
                table: "HighAlertOverrides",
                column: "DispenseId");

            migrationBuilder.CreateIndex(
                name: "IX_HighAlertOverrides_MedicationConceptId",
                schema: "pharmacy",
                table: "HighAlertOverrides",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_HighAlertOverrides_OverriddenAt",
                schema: "pharmacy",
                table: "HighAlertOverrides",
                column: "OverriddenAt");

            migrationBuilder.CreateIndex(
                name: "IX_HighAlertOverrides_OverriddenByUserId",
                schema: "pharmacy",
                table: "HighAlertOverrides",
                column: "OverriddenByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HighAlertOverrides_PharmacyLocationId_MedicationClass",
                schema: "pharmacy",
                table: "HighAlertOverrides",
                columns: new[] { "PharmacyLocationId", "MedicationClass" });

            migrationBuilder.CreateIndex(
                name: "IX_HighAlertOverrides_ReasonItemId",
                schema: "pharmacy",
                table: "HighAlertOverrides",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_HighAlertPolicies_FacilityId_MedicationClass",
                schema: "pharmacy",
                table: "HighAlertPolicies",
                columns: new[] { "FacilityId", "MedicationClass" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_LasaGroupMembers_LasaGroupId_MedicationConceptId",
                schema: "pharmacy",
                table: "LasaGroupMembers",
                columns: new[] { "LasaGroupId", "MedicationConceptId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_LasaGroupMembers_MedicationConceptId",
                schema: "pharmacy",
                table: "LasaGroupMembers",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_LasaGroups_ApprovedByUserId",
                schema: "pharmacy",
                table: "LasaGroups",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LasaGroups_Code_FacilityId",
                schema: "pharmacy",
                table: "LasaGroups",
                columns: new[] { "Code", "FacilityId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_LasaGroups_FacilityId_IsActive",
                schema: "pharmacy",
                table: "LasaGroups",
                columns: new[] { "FacilityId", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HighAlertOverrides",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "HighAlertPolicies",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "LasaGroupMembers",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "LasaGroups",
                schema: "pharmacy");
        }
    }
}
