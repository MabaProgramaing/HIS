using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMedicationProductUnitsAndPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.AddColumn<decimal>(
                name: "StockQuantity",
                schema: "pharmacy",
                table: "PharmacyReturnLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AdministrationUnitOfMeasureId",
                schema: "pharmacy",
                table: "MedicationProducts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AdministrationUnitsPerDispensingUnit",
                schema: "pharmacy",
                table: "MedicationProducts",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubstitutionGroupId",
                schema: "pharmacy",
                table: "MedicationProducts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "QuantityUnitOfMeasureId",
                schema: "pharmacy",
                table: "DispenseLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "StockQuantity",
                schema: "pharmacy",
                table: "DispenseLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MedicationProductFacilityPreferences",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationProductId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_MedicationProductFacilityPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationProductFacilityPreferences_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "hr",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MedicationProductFacilityPreferences_MedicationConcepts_Med~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MedicationProductFacilityPreferences_MedicationProducts_Med~",
                        column: x => x.MedicationProductId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MedicationSubstitutionGroups",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_MedicationSubstitutionGroups", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_AdministrationUnitOfMeasureId",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "AdministrationUnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_SubstitutionGroupId",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "SubstitutionGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProductFacilityPreferences_FacilityId",
                schema: "pharmacy",
                table: "MedicationProductFacilityPreferences",
                column: "FacilityId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProductFacilityPreferences_MedicationConceptId_Fa~",
                schema: "pharmacy",
                table: "MedicationProductFacilityPreferences",
                columns: new[] { "MedicationConceptId", "FacilityId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProductFacilityPreferences_MedicationProductId",
                schema: "pharmacy",
                table: "MedicationProductFacilityPreferences",
                column: "MedicationProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationSubstitutionGroups_Code",
                schema: "pharmacy",
                table: "MedicationSubstitutionGroups",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            // HIS-071: the free-text substitution code becomes reference data. Each distinct code
            // becomes a group named after itself (the pharmacy renames it in the UI), every product
            // is pointed at its group, and only then does the code column go.
            migrationBuilder.Sql("""
                INSERT INTO pharmacy."MedicationSubstitutionGroups"
                    ("Id", "Code", "NameEn", "NameAr", "IsActive", "CreatedAt", "CreatedBy", "IsDeleted", "RowVersion")
                SELECT gen_random_uuid(), codes."Code", codes."Code", NULL, TRUE, now(), 'migration:HIS-071', FALSE, '\x00'::bytea
                FROM (
                    SELECT DISTINCT upper(trim("SubstitutionGroupCode")) AS "Code"
                    FROM pharmacy."MedicationProducts"
                    WHERE "SubstitutionGroupCode" IS NOT NULL AND trim("SubstitutionGroupCode") <> ''
                ) AS codes
                WHERE NOT EXISTS (
                    SELECT 1 FROM pharmacy."MedicationSubstitutionGroups" g WHERE g."Code" = codes."Code" AND g."IsDeleted" = FALSE
                );

                UPDATE pharmacy."MedicationProducts" p
                SET "SubstitutionGroupId" = g."Id"
                FROM pharmacy."MedicationSubstitutionGroups" g
                WHERE p."SubstitutionGroupCode" IS NOT NULL
                  AND g."Code" = upper(trim(p."SubstitutionGroupCode"))
                  AND g."IsDeleted" = FALSE;
                """);

            migrationBuilder.DropIndex(
                name: "IX_MedicationProducts_SubstitutionGroupCode",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.DropColumn(
                name: "SubstitutionGroupCode",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.AddForeignKey(
                name: "FK_MedicationProducts_MedicationSubstitutionGroups_Substitutio~",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "SubstitutionGroupId",
                principalSchema: "pharmacy",
                principalTable: "MedicationSubstitutionGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MedicationProducts_UnitsOfMeasure_AdministrationUnitOfMeasu~",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "AdministrationUnitOfMeasureId",
                principalSchema: "inventory",
                principalTable: "UnitsOfMeasure",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // HIS-071: the medication picker searches lower(name) LIKE '%term%' over concepts, brands
            // and synonyms; pg_trgm GIN indexes on the same expressions keep that indexed as the
            // catalogue grows (spec §7). Expression indexes are outside the EF model, hence raw SQL.
            migrationBuilder.Sql("""
                CREATE INDEX IF NOT EXISTS "IX_MedicationConcepts_GenericNameEn_trgm" ON pharmacy."MedicationConcepts" USING gin (lower("GenericNameEn") gin_trgm_ops);
                CREATE INDEX IF NOT EXISTS "IX_MedicationConcepts_GenericNameAr_trgm" ON pharmacy."MedicationConcepts" USING gin (lower("GenericNameAr") gin_trgm_ops);
                CREATE INDEX IF NOT EXISTS "IX_MedicationConcepts_Code_trgm" ON pharmacy."MedicationConcepts" USING gin (lower("Code") gin_trgm_ops);
                CREATE INDEX IF NOT EXISTS "IX_MedicationSynonyms_Term_trgm" ON pharmacy."MedicationSynonyms" USING gin (lower("Term") gin_trgm_ops);
                CREATE INDEX IF NOT EXISTS "IX_MedicationProducts_BrandNameEn_trgm" ON pharmacy."MedicationProducts" USING gin (lower("BrandNameEn") gin_trgm_ops);
                CREATE INDEX IF NOT EXISTS "IX_MedicationProducts_BrandNameAr_trgm" ON pharmacy."MedicationProducts" USING gin (lower("BrandNameAr") gin_trgm_ops);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS pharmacy."IX_MedicationConcepts_GenericNameEn_trgm";
                DROP INDEX IF EXISTS pharmacy."IX_MedicationConcepts_GenericNameAr_trgm";
                DROP INDEX IF EXISTS pharmacy."IX_MedicationConcepts_Code_trgm";
                DROP INDEX IF EXISTS pharmacy."IX_MedicationSynonyms_Term_trgm";
                DROP INDEX IF EXISTS pharmacy."IX_MedicationProducts_BrandNameEn_trgm";
                DROP INDEX IF EXISTS pharmacy."IX_MedicationProducts_BrandNameAr_trgm";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_MedicationProducts_MedicationSubstitutionGroups_Substitutio~",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.DropForeignKey(
                name: "FK_MedicationProducts_UnitsOfMeasure_AdministrationUnitOfMeasu~",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.AddColumn<string>(
                name: "SubstitutionGroupCode",
                schema: "pharmacy",
                table: "MedicationProducts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE pharmacy."MedicationProducts" p
                SET "SubstitutionGroupCode" = g."Code"
                FROM pharmacy."MedicationSubstitutionGroups" g
                WHERE p."SubstitutionGroupId" = g."Id";
                """);

            migrationBuilder.DropTable(
                name: "MedicationProductFacilityPreferences",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationSubstitutionGroups",
                schema: "pharmacy");

            migrationBuilder.DropIndex(
                name: "IX_MedicationProducts_AdministrationUnitOfMeasureId",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.DropIndex(
                name: "IX_MedicationProducts_SubstitutionGroupId",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.DropColumn(
                name: "StockQuantity",
                schema: "pharmacy",
                table: "PharmacyReturnLines");

            migrationBuilder.DropColumn(
                name: "AdministrationUnitOfMeasureId",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.DropColumn(
                name: "AdministrationUnitsPerDispensingUnit",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.DropColumn(
                name: "SubstitutionGroupId",
                schema: "pharmacy",
                table: "MedicationProducts");

            migrationBuilder.DropColumn(
                name: "QuantityUnitOfMeasureId",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.DropColumn(
                name: "StockQuantity",
                schema: "pharmacy",
                table: "DispenseLines");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_SubstitutionGroupCode",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "SubstitutionGroupCode");
        }
    }
}
