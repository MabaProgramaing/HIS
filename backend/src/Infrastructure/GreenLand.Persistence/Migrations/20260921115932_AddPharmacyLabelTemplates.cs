using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyLabelTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PharmacyLabelTemplates",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    LabelClass = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: true),
                    WidthMm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    HeightMm = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    LanguageOrder = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IncludePatientIdentifiers = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeBarcode = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeLotAndExpiry = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeBeyondUseDate = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeStorageLine = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeHazardWarning = table.Column<bool>(type: "boolean", nullable: false),
                    IncludePharmacyIdentity = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeDirections = table.Column<bool>(type: "boolean", nullable: false),
                    IncludeCounselingLine = table.Column<bool>(type: "boolean", nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_PharmacyLabelTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyLabelTemplates_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LabelPrintRecords",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyLabelTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    LabelClass = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DispenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    DispenseLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Copies = table.Column<int>(type: "integer", nullable: false),
                    IsReprint = table.Column<bool>(type: "boolean", nullable: false),
                    ReprintReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReprintComment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PrintedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PrintedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_LabelPrintRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LabelPrintRecords_AppUsers_PrintedByUserId",
                        column: x => x.PrintedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LabelPrintRecords_ClinicalCatalogItems_ReprintReasonItemId",
                        column: x => x.ReprintReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LabelPrintRecords_DispenseLines_DispenseLineId",
                        column: x => x.DispenseLineId,
                        principalSchema: "pharmacy",
                        principalTable: "DispenseLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LabelPrintRecords_Dispenses_DispenseId",
                        column: x => x.DispenseId,
                        principalSchema: "pharmacy",
                        principalTable: "Dispenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LabelPrintRecords_PharmacyLabelTemplates_PharmacyLabelTempl~",
                        column: x => x.PharmacyLabelTemplateId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLabelTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LabelPrintRecords_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LabelPrintRecords_DispenseId",
                schema: "pharmacy",
                table: "LabelPrintRecords",
                column: "DispenseId");

            migrationBuilder.CreateIndex(
                name: "IX_LabelPrintRecords_DispenseLineId",
                schema: "pharmacy",
                table: "LabelPrintRecords",
                column: "DispenseLineId");

            migrationBuilder.CreateIndex(
                name: "IX_LabelPrintRecords_IsReprint_PrintedAt",
                schema: "pharmacy",
                table: "LabelPrintRecords",
                columns: new[] { "IsReprint", "PrintedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LabelPrintRecords_PharmacyLabelTemplateId",
                schema: "pharmacy",
                table: "LabelPrintRecords",
                column: "PharmacyLabelTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_LabelPrintRecords_PharmacyLocationId",
                schema: "pharmacy",
                table: "LabelPrintRecords",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_LabelPrintRecords_PrintedByUserId",
                schema: "pharmacy",
                table: "LabelPrintRecords",
                column: "PrintedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LabelPrintRecords_ReprintReasonItemId",
                schema: "pharmacy",
                table: "LabelPrintRecords",
                column: "ReprintReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLabelTemplates_Code",
                schema: "pharmacy",
                table: "PharmacyLabelTemplates",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLabelTemplates_FacilityId",
                schema: "pharmacy",
                table: "PharmacyLabelTemplates",
                column: "FacilityId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLabelTemplates_LabelClass_FacilityId_IsDefault",
                schema: "pharmacy",
                table: "PharmacyLabelTemplates",
                columns: new[] { "LabelClass", "FacilityId", "IsDefault" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LabelPrintRecords",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyLabelTemplates",
                schema: "pharmacy");
        }
    }
}
