using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClinicalReferenceFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClinicalCatalogs",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsSystem = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_ClinicalCatalogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiagnosisDefinitions",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Chapter = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SynonymsCsv = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    StandardCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CodingSystem = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CodingSystemVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_DiagnosisDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LabTestDefinitions",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Category = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SpecimenType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DefaultUnitCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ReferenceRangeLow = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ReferenceRangeHigh = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    SynonymsCsv = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    StandardCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CodingSystem = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_LabTestDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MedicationDefinitions",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    GenericName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    BrandName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Form = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Strength = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DefaultRouteCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DefaultDoseUnitCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IsHighAlert = table.Column<bool>(type: "boolean", nullable: false),
                    IsControlled = table.Column<bool>(type: "boolean", nullable: false),
                    SynonymsCsv = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    StandardCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CodingSystem = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_MedicationDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProcedureDefinitions",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Category = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Specialty = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DefaultDurationMinutes = table.Column<int>(type: "integer", nullable: true),
                    IsSurgical = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresAnesthesia = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresOperatingRoom = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresConsent = table.Column<bool>(type: "boolean", nullable: false),
                    SynonymsCsv = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    StandardCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CodingSystem = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_ProcedureDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RadiologyStudyDefinitions",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Modality = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BodyRegion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RequiresContrast = table.Column<bool>(type: "boolean", nullable: false),
                    SynonymsCsv = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    StandardCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CodingSystem = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_RadiologyStudyDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClinicalCatalogItems",
                schema: "emr",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CatalogId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    DescriptionEn = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DescriptionAr = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    SynonymsCsv = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    StandardCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CodingSystem = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_ClinicalCatalogItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClinicalCatalogItems_ClinicalCatalogItems_ParentId",
                        column: x => x.ParentId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClinicalCatalogItems_ClinicalCatalogs_CatalogId",
                        column: x => x.CatalogId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalCatalogItems_CatalogId_Code",
                schema: "emr",
                table: "ClinicalCatalogItems",
                columns: new[] { "CatalogId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalCatalogItems_CatalogId_IsActive",
                schema: "emr",
                table: "ClinicalCatalogItems",
                columns: new[] { "CatalogId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalCatalogItems_IsDeleted",
                schema: "emr",
                table: "ClinicalCatalogItems",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalCatalogItems_ParentId",
                schema: "emr",
                table: "ClinicalCatalogItems",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalCatalogs_Code",
                schema: "emr",
                table: "ClinicalCatalogs",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalCatalogs_IsDeleted",
                schema: "emr",
                table: "ClinicalCatalogs",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosisDefinitions_Code",
                schema: "emr",
                table: "DiagnosisDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosisDefinitions_IsActive",
                schema: "emr",
                table: "DiagnosisDefinitions",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosisDefinitions_IsDeleted",
                schema: "emr",
                table: "DiagnosisDefinitions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_LabTestDefinitions_Code",
                schema: "emr",
                table: "LabTestDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LabTestDefinitions_IsActive",
                schema: "emr",
                table: "LabTestDefinitions",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_LabTestDefinitions_IsDeleted",
                schema: "emr",
                table: "LabTestDefinitions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationDefinitions_Code",
                schema: "emr",
                table: "MedicationDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MedicationDefinitions_IsActive",
                schema: "emr",
                table: "MedicationDefinitions",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationDefinitions_IsDeleted",
                schema: "emr",
                table: "MedicationDefinitions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureDefinitions_Code",
                schema: "emr",
                table: "ProcedureDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureDefinitions_IsActive",
                schema: "emr",
                table: "ProcedureDefinitions",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedureDefinitions_IsDeleted",
                schema: "emr",
                table: "ProcedureDefinitions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RadiologyStudyDefinitions_Code",
                schema: "emr",
                table: "RadiologyStudyDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RadiologyStudyDefinitions_IsDeleted",
                schema: "emr",
                table: "RadiologyStudyDefinitions",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_RadiologyStudyDefinitions_Modality_IsActive",
                schema: "emr",
                table: "RadiologyStudyDefinitions",
                columns: new[] { "Modality", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClinicalCatalogItems",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "DiagnosisDefinitions",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "LabTestDefinitions",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "MedicationDefinitions",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "ProcedureDefinitions",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "RadiologyStudyDefinitions",
                schema: "emr");

            migrationBuilder.DropTable(
                name: "ClinicalCatalogs",
                schema: "emr");
        }
    }
}
