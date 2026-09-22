using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyQuantityUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "QuantityUnitOfMeasureId",
                schema: "pharmacy",
                table: "PharmacyOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "QuantityUnitOfMeasureId",
                schema: "pharmacy",
                table: "CompoundingIngredientUses",
                type: "uuid",
                nullable: true);

            // INFER THE CONVENTION (HIS-110). Every existing quantity already means something; the
            // column only records what. Nothing is converted and no number changes -- a row whose
            // unit cannot be inferred is left null and behaves exactly as it did, which is what the
            // unmapped-quantity report exists to list.

            // An ingredient use goes straight to a stock issue, so its number has always been the
            // item's base unit. This is a statement of fact about rows that already exist.
            migrationBuilder.Sql("""
                UPDATE pharmacy."CompoundingIngredientUses" u
                SET "QuantityUnitOfMeasureId" = i."BaseUomId"
                FROM inventory."Items" i
                WHERE i."Id" = u."InventoryItemId"
                  AND u."QuantityUnitOfMeasureId" IS NULL;
                """);

            // An order's quantity is in the dispensing unit of the preferred product for its
            // medication -- the unit ProductUnitProfile.DefaultUnitOfMeasureId would have chosen.
            // Only where exactly one preferred active product exists and it names a dispensing unit;
            // anything ambiguous is left for a person.
            migrationBuilder.Sql("""
                UPDATE pharmacy."PharmacyOrders" o
                SET "QuantityUnitOfMeasureId" = p."DispensingUnitOfMeasureId"
                FROM pharmacy."MedicationProducts" p
                WHERE p."MedicationConceptId" = o."MedicationConceptId"
                  AND p."IsPreferred" = TRUE
                  AND p."IsActive" = TRUE
                  AND p."IsDeleted" = FALSE
                  AND p."DispensingUnitOfMeasureId" IS NOT NULL
                  AND o."RequestedQuantity" IS NOT NULL
                  AND o."QuantityUnitOfMeasureId" IS NULL
                  AND (
                      SELECT COUNT(*) FROM pharmacy."MedicationProducts" q
                      WHERE q."MedicationConceptId" = o."MedicationConceptId"
                        AND q."IsPreferred" = TRUE AND q."IsActive" = TRUE AND q."IsDeleted" = FALSE
                  ) = 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "QuantityUnitOfMeasureId",
                schema: "pharmacy",
                table: "PharmacyOrders");

            migrationBuilder.DropColumn(
                name: "QuantityUnitOfMeasureId",
                schema: "pharmacy",
                table: "CompoundingIngredientUses");
        }
    }
}
