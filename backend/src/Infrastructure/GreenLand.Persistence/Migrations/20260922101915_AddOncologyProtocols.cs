using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOncologyProtocols : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CycleNumber",
                schema: "pharmacy",
                table: "CompoundingOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OncologyProtocolVersionId",
                schema: "pharmacy",
                table: "CompoundingOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProtocolDayNumber",
                schema: "pharmacy",
                table: "CompoundingOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OncologyProtocols",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    TumourGroupItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    TreatmentIntentItemId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_OncologyProtocols", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OncologyProtocols_ClinicalCatalogItems_TreatmentIntentItemId",
                        column: x => x.TreatmentIntentItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OncologyProtocols_ClinicalCatalogItems_TumourGroupItemId",
                        column: x => x.TumourGroupItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OncologyProtocolVersions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OncologyProtocolId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CycleLengthDays = table.Column<int>(type: "integer", nullable: false),
                    NumberOfCycles = table.Column<int>(type: "integer", nullable: true),
                    Reference = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PublishedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RetiredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_OncologyProtocolVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OncologyProtocolVersions_AppUsers_PublishedByUserId",
                        column: x => x.PublishedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OncologyProtocolVersions_OncologyProtocols_OncologyProtocol~",
                        column: x => x.OncologyProtocolId,
                        principalSchema: "pharmacy",
                        principalTable: "OncologyProtocols",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OncologyProtocolDays",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OncologyProtocolVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    DayNumber = table.Column<int>(type: "integer", nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_OncologyProtocolDays", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OncologyProtocolDays_OncologyProtocolVersions_OncologyProto~",
                        column: x => x.OncologyProtocolVersionId,
                        principalSchema: "pharmacy",
                        principalTable: "OncologyProtocolVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OncologyProtocolDoseBands",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OncologyProtocolDayId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    Basis = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    PlannedDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    MinimumDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MaximumDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    DoseUnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: true),
                    RouteItemId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_OncologyProtocolDoseBands", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OncologyProtocolDoseBands_ClinicalCatalogItems_RouteItemId",
                        column: x => x.RouteItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OncologyProtocolDoseBands_MedicationConcepts_MedicationConc~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OncologyProtocolDoseBands_OncologyProtocolDays_OncologyProt~",
                        column: x => x.OncologyProtocolDayId,
                        principalSchema: "pharmacy",
                        principalTable: "OncologyProtocolDays",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OncologyProtocolDoseBands_UnitsOfMeasure_DoseUnitOfMeasureId",
                        column: x => x.DoseUnitOfMeasureId,
                        principalSchema: "inventory",
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OncologyDoseBandChecks",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompoundingOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OncologyProtocolDoseBandId = table.Column<Guid>(type: "uuid", nullable: true),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderedDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DoseUnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: true),
                    AllowedMinimum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AllowedMaximum = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Verdict = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    EvaluatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Explanation = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    OverrideReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    OverriddenByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    OverriddenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    OverrideNotes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    SecondCheckByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    SecondCheckAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_OncologyDoseBandChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OncologyDoseBandChecks_AppUsers_OverriddenByUserId",
                        column: x => x.OverriddenByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OncologyDoseBandChecks_AppUsers_SecondCheckByUserId",
                        column: x => x.SecondCheckByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OncologyDoseBandChecks_ClinicalCatalogItems_OverrideReasonI~",
                        column: x => x.OverrideReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OncologyDoseBandChecks_CompoundingOrders_CompoundingOrderId",
                        column: x => x.CompoundingOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "CompoundingOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OncologyDoseBandChecks_MedicationConcepts_MedicationConcept~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OncologyDoseBandChecks_OncologyProtocolDoseBands_OncologyPr~",
                        column: x => x.OncologyProtocolDoseBandId,
                        principalSchema: "pharmacy",
                        principalTable: "OncologyProtocolDoseBands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OncologyDoseBandChecks_UnitsOfMeasure_DoseUnitOfMeasureId",
                        column: x => x.DoseUnitOfMeasureId,
                        principalSchema: "inventory",
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OncologyDoseBandChecks_CompoundingOrderId_Verdict",
                schema: "pharmacy",
                table: "OncologyDoseBandChecks",
                columns: new[] { "CompoundingOrderId", "Verdict" });

            migrationBuilder.CreateIndex(
                name: "IX_OncologyDoseBandChecks_DoseUnitOfMeasureId",
                schema: "pharmacy",
                table: "OncologyDoseBandChecks",
                column: "DoseUnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyDoseBandChecks_MedicationConceptId",
                schema: "pharmacy",
                table: "OncologyDoseBandChecks",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyDoseBandChecks_OncologyProtocolDoseBandId",
                schema: "pharmacy",
                table: "OncologyDoseBandChecks",
                column: "OncologyProtocolDoseBandId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyDoseBandChecks_OverriddenByUserId",
                schema: "pharmacy",
                table: "OncologyDoseBandChecks",
                column: "OverriddenByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyDoseBandChecks_OverrideReasonItemId",
                schema: "pharmacy",
                table: "OncologyDoseBandChecks",
                column: "OverrideReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyDoseBandChecks_SecondCheckByUserId",
                schema: "pharmacy",
                table: "OncologyDoseBandChecks",
                column: "SecondCheckByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocolDays_OncologyProtocolVersionId_DayNumber",
                schema: "pharmacy",
                table: "OncologyProtocolDays",
                columns: new[] { "OncologyProtocolVersionId", "DayNumber" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocolDoseBands_DoseUnitOfMeasureId",
                schema: "pharmacy",
                table: "OncologyProtocolDoseBands",
                column: "DoseUnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocolDoseBands_MedicationConceptId",
                schema: "pharmacy",
                table: "OncologyProtocolDoseBands",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocolDoseBands_OncologyProtocolDayId_MedicationC~",
                schema: "pharmacy",
                table: "OncologyProtocolDoseBands",
                columns: new[] { "OncologyProtocolDayId", "MedicationConceptId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocolDoseBands_RouteItemId",
                schema: "pharmacy",
                table: "OncologyProtocolDoseBands",
                column: "RouteItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocols_Code",
                schema: "pharmacy",
                table: "OncologyProtocols",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocols_TreatmentIntentItemId",
                schema: "pharmacy",
                table: "OncologyProtocols",
                column: "TreatmentIntentItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocols_TumourGroupItemId",
                schema: "pharmacy",
                table: "OncologyProtocols",
                column: "TumourGroupItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocolVersions_OncologyProtocolId_Version",
                schema: "pharmacy",
                table: "OncologyProtocolVersions",
                columns: new[] { "OncologyProtocolId", "Version" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocolVersions_PublishedByUserId",
                schema: "pharmacy",
                table: "OncologyProtocolVersions",
                column: "PublishedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OncologyProtocolVersions_Status",
                schema: "pharmacy",
                table: "OncologyProtocolVersions",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OncologyDoseBandChecks",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "OncologyProtocolDoseBands",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "OncologyProtocolDays",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "OncologyProtocolVersions",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "OncologyProtocols",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "CycleNumber",
                schema: "pharmacy",
                table: "CompoundingOrders");

            migrationBuilder.DropColumn(
                name: "OncologyProtocolVersionId",
                schema: "pharmacy",
                table: "CompoundingOrders");

            migrationBuilder.DropColumn(
                name: "ProtocolDayNumber",
                schema: "pharmacy",
                table: "CompoundingOrders");
        }
    }
}
