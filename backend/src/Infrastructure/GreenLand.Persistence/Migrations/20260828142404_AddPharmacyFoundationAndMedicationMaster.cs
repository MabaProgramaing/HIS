using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPharmacyFoundationAndMedicationMaster : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "pharmacy");

            migrationBuilder.CreateTable(
                name: "MedicationConcepts",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    GenericNameEn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    GenericNameAr = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    StrengthDisplay = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    DoseFormItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    DefaultRouteItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    TherapeuticClassItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    TherapeuticSubclassItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    DefaultDoseUnitItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    DispensingUnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsControlled = table.Column<bool>(type: "boolean", nullable: false),
                    ControlledCategoryItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsHighAlert = table.Column<bool>(type: "boolean", nullable: false),
                    LasaGroupItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    AntimicrobialLevel = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    IsHazardous = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresRefrigeration = table.Column<bool>(type: "boolean", nullable: false),
                    StorageConditionItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsPediatricApplicable = table.Column<bool>(type: "boolean", nullable: false),
                    IsNeonatalApplicable = table.Column<bool>(type: "boolean", nullable: false),
                    PregnancyCategoryItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequiresRenalAdjustment = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresHepaticAdjustment = table.Column<bool>(type: "boolean", nullable: false),
                    DosingNotes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    MedicationDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    StandardCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CodingSystem = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_MedicationConcepts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_ClinicalCatalogItems_ControlledCategoryI~",
                        column: x => x.ControlledCategoryItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_ClinicalCatalogItems_DefaultDoseUnitItem~",
                        column: x => x.DefaultDoseUnitItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_ClinicalCatalogItems_DefaultRouteItemId",
                        column: x => x.DefaultRouteItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_ClinicalCatalogItems_DoseFormItemId",
                        column: x => x.DoseFormItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_ClinicalCatalogItems_LasaGroupItemId",
                        column: x => x.LasaGroupItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_ClinicalCatalogItems_PregnancyCategoryIt~",
                        column: x => x.PregnancyCategoryItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_ClinicalCatalogItems_StorageConditionIte~",
                        column: x => x.StorageConditionItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_ClinicalCatalogItems_TherapeuticClassIte~",
                        column: x => x.TherapeuticClassItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_ClinicalCatalogItems_TherapeuticSubclass~",
                        column: x => x.TherapeuticSubclassItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_MedicationDefinitions_MedicationDefiniti~",
                        column: x => x.MedicationDefinitionId,
                        principalSchema: "emr",
                        principalTable: "MedicationDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConcepts_UnitsOfMeasure_DispensingUnitOfMeasureId",
                        column: x => x.DispensingUnitOfMeasureId,
                        principalSchema: "inventory",
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PharmacyLocations",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ServiceType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResponsiblePharmacistUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    OperatesAroundTheClock = table.Column<bool>(type: "boolean", nullable: false),
                    OpensAt = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    ClosesAt = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    AllowsControlledDrugs = table.Column<bool>(type: "boolean", nullable: false),
                    AllowsHazardous = table.Column<bool>(type: "boolean", nullable: false),
                    AllowsCompounding = table.Column<bool>(type: "boolean", nullable: false),
                    FulfillmentPriority = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_PharmacyLocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PharmacyLocations_AppUsers_ResponsiblePharmacistUserId",
                        column: x => x.ResponsiblePharmacistUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyLocations_WarehouseLocations_WarehouseLocationId",
                        column: x => x.WarehouseLocationId,
                        principalSchema: "inventory",
                        principalTable: "WarehouseLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PharmacyLocations_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FormularyEntries",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    SupersedesEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequiresApproval = table.Column<bool>(type: "boolean", nullable: false),
                    ReviewDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DecisionReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RationaleNotes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedOn = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_FormularyEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FormularyEntries_AppUsers_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormularyEntries_FormularyEntries_SupersedesEntryId",
                        column: x => x.SupersedesEntryId,
                        principalSchema: "pharmacy",
                        principalTable: "FormularyEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormularyEntries_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicationAlternatives",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    AlternativeConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    AlternativeType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Rank = table.Column<int>(type: "integer", nullable: false),
                    RequiresPrescriberApproval = table.Column<bool>(type: "boolean", nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_MedicationAlternatives", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationAlternatives_MedicationConcepts_AlternativeConcep~",
                        column: x => x.AlternativeConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationAlternatives_MedicationConcepts_MedicationConcept~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicationConceptIngredients",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    IngredientItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    StrengthValue = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    StrengthUnitItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActiveIngredient = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_MedicationConceptIngredients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationConceptIngredients_ClinicalCatalogItems_Ingredien~",
                        column: x => x.IngredientItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConceptIngredients_ClinicalCatalogItems_StrengthU~",
                        column: x => x.StrengthUnitItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConceptIngredients_MedicationConcepts_MedicationC~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MedicationConceptRoutes",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    RouteItemId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_MedicationConceptRoutes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationConceptRoutes_ClinicalCatalogItems_RouteItemId",
                        column: x => x.RouteItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationConceptRoutes_MedicationConcepts_MedicationConcep~",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MedicationProducts",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    BrandNameEn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    BrandNameAr = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ManufacturerId = table.Column<Guid>(type: "uuid", nullable: true),
                    InventoryItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitsPerPackage = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    PackageUnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: true),
                    DispensingUnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: true),
                    Barcode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    GlobalTradeItemNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ManufacturerProductCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    IsPreferred = table.Column<bool>(type: "boolean", nullable: false),
                    SubstitutionGroupCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    MarketAuthorizationNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    MarketAuthorizationExpiry = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_MedicationProducts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationProducts_Items_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationProducts_Manufacturers_ManufacturerId",
                        column: x => x.ManufacturerId,
                        principalSchema: "inventory",
                        principalTable: "Manufacturers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationProducts_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationProducts_UnitsOfMeasure_DispensingUnitOfMeasureId",
                        column: x => x.DispensingUnitOfMeasureId,
                        principalSchema: "inventory",
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MedicationProducts_UnitsOfMeasure_PackageUnitOfMeasureId",
                        column: x => x.PackageUnitOfMeasureId,
                        principalSchema: "inventory",
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicationSynonyms",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    Term = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    LanguageCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    IsPreferred = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_MedicationSynonyms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicationSynonyms_MedicationConcepts_MedicationConceptId",
                        column: x => x.MedicationConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FormularyRestrictions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FormularyEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    RestrictionType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SpecialtyItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    IndicationDiagnosisId = table.Column<Guid>(type: "uuid", nullable: true),
                    PharmacyLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequiredPrivilegeCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    PatientTypeItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    MinimumAgeYears = table.Column<int>(type: "integer", nullable: true),
                    MaximumAgeYears = table.Column<int>(type: "integer", nullable: true),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_FormularyRestrictions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FormularyRestrictions_ClinicalCatalogItems_PatientTypeItemId",
                        column: x => x.PatientTypeItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormularyRestrictions_ClinicalCatalogItems_SpecialtyItemId",
                        column: x => x.SpecialtyItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormularyRestrictions_DiagnosisDefinitions_IndicationDiagno~",
                        column: x => x.IndicationDiagnosisId,
                        principalSchema: "emr",
                        principalTable: "DiagnosisDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormularyRestrictions_FormularyEntries_FormularyEntryId",
                        column: x => x.FormularyEntryId,
                        principalSchema: "pharmacy",
                        principalTable: "FormularyEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FormularyRestrictions_PharmacyLocations_PharmacyLocationId",
                        column: x => x.PharmacyLocationId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FormularyEntries_DecidedByUserId",
                schema: "pharmacy",
                table: "FormularyEntries",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FormularyEntries_MedicationConceptId_EffectiveFrom",
                schema: "pharmacy",
                table: "FormularyEntries",
                columns: new[] { "MedicationConceptId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_FormularyEntries_MedicationConceptId_Version",
                schema: "pharmacy",
                table: "FormularyEntries",
                columns: new[] { "MedicationConceptId", "Version" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_FormularyEntries_Status",
                schema: "pharmacy",
                table: "FormularyEntries",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_FormularyEntries_SupersedesEntryId",
                schema: "pharmacy",
                table: "FormularyEntries",
                column: "SupersedesEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_FormularyRestrictions_FormularyEntryId",
                schema: "pharmacy",
                table: "FormularyRestrictions",
                column: "FormularyEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_FormularyRestrictions_IndicationDiagnosisId",
                schema: "pharmacy",
                table: "FormularyRestrictions",
                column: "IndicationDiagnosisId");

            migrationBuilder.CreateIndex(
                name: "IX_FormularyRestrictions_PatientTypeItemId",
                schema: "pharmacy",
                table: "FormularyRestrictions",
                column: "PatientTypeItemId");

            migrationBuilder.CreateIndex(
                name: "IX_FormularyRestrictions_PharmacyLocationId",
                schema: "pharmacy",
                table: "FormularyRestrictions",
                column: "PharmacyLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_FormularyRestrictions_SpecialtyItemId",
                schema: "pharmacy",
                table: "FormularyRestrictions",
                column: "SpecialtyItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationAlternatives_AlternativeConceptId",
                schema: "pharmacy",
                table: "MedicationAlternatives",
                column: "AlternativeConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationAlternatives_MedicationConceptId_AlternativeConce~",
                schema: "pharmacy",
                table: "MedicationAlternatives",
                columns: new[] { "MedicationConceptId", "AlternativeConceptId", "AlternativeType" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConceptIngredients_IngredientItemId",
                schema: "pharmacy",
                table: "MedicationConceptIngredients",
                column: "IngredientItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConceptIngredients_MedicationConceptId_Ingredient~",
                schema: "pharmacy",
                table: "MedicationConceptIngredients",
                columns: new[] { "MedicationConceptId", "IngredientItemId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConceptIngredients_StrengthUnitItemId",
                schema: "pharmacy",
                table: "MedicationConceptIngredients",
                column: "StrengthUnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConceptRoutes_MedicationConceptId_RouteItemId",
                schema: "pharmacy",
                table: "MedicationConceptRoutes",
                columns: new[] { "MedicationConceptId", "RouteItemId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConceptRoutes_RouteItemId",
                schema: "pharmacy",
                table: "MedicationConceptRoutes",
                column: "RouteItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_Code",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_ControlledCategoryItemId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "ControlledCategoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_DefaultDoseUnitItemId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "DefaultDoseUnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_DefaultRouteItemId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "DefaultRouteItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_DispensingUnitOfMeasureId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "DispensingUnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_DoseFormItemId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "DoseFormItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_GenericNameEn",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "GenericNameEn");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_IsActive_IsControlled",
                schema: "pharmacy",
                table: "MedicationConcepts",
                columns: new[] { "IsActive", "IsControlled" });

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_LasaGroupItemId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "LasaGroupItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_MedicationDefinitionId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "MedicationDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_PregnancyCategoryItemId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "PregnancyCategoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_StorageConditionItemId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "StorageConditionItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_TherapeuticClassItemId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "TherapeuticClassItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationConcepts_TherapeuticSubclassItemId",
                schema: "pharmacy",
                table: "MedicationConcepts",
                column: "TherapeuticSubclassItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_Barcode",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "Barcode");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_Code",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_DispensingUnitOfMeasureId",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "DispensingUnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_InventoryItemId",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_ManufacturerId",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "ManufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_MedicationConceptId",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "MedicationConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_PackageUnitOfMeasureId",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "PackageUnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationProducts_SubstitutionGroupCode",
                schema: "pharmacy",
                table: "MedicationProducts",
                column: "SubstitutionGroupCode");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationSynonyms_MedicationConceptId_Term",
                schema: "pharmacy",
                table: "MedicationSynonyms",
                columns: new[] { "MedicationConceptId", "Term" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MedicationSynonyms_Term",
                schema: "pharmacy",
                table: "MedicationSynonyms",
                column: "Term");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLocations_Code",
                schema: "pharmacy",
                table: "PharmacyLocations",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLocations_ResponsiblePharmacistUserId",
                schema: "pharmacy",
                table: "PharmacyLocations",
                column: "ResponsiblePharmacistUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLocations_ServiceType_IsActive",
                schema: "pharmacy",
                table: "PharmacyLocations",
                columns: new[] { "ServiceType", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLocations_WarehouseId",
                schema: "pharmacy",
                table: "PharmacyLocations",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_PharmacyLocations_WarehouseLocationId",
                schema: "pharmacy",
                table: "PharmacyLocations",
                column: "WarehouseLocationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FormularyRestrictions",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationAlternatives",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationConceptIngredients",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationConceptRoutes",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationProducts",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationSynonyms",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "FormularyEntries",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "PharmacyLocations",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "MedicationConcepts",
                schema: "pharmacy");
        }
    }
}
