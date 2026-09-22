using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTherapeuticInterchangeProtocol : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DoseConversionFactor",
                schema: "pharmacy",
                table: "MedicationAlternatives",
                type: "numeric",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InterchangeConditions",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationAlternativeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConditionType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NumericValue = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("PK_InterchangeConditions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InterchangeConditions_MedicationAlternatives_MedicationAlte~",
                        column: x => x.MedicationAlternativeId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationAlternatives",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InterchangeDoseMappings",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationAlternativeId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderedDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    OrderedDoseUnitItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    AlternativeDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    AlternativeDoseUnitItemId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_InterchangeDoseMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InterchangeDoseMappings_ClinicalCatalogItems_AlternativeDos~",
                        column: x => x.AlternativeDoseUnitItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterchangeDoseMappings_ClinicalCatalogItems_OrderedDoseUni~",
                        column: x => x.OrderedDoseUnitItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterchangeDoseMappings_MedicationAlternatives_MedicationAl~",
                        column: x => x.MedicationAlternativeId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationAlternatives",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InterchangeApplications",
                schema: "pharmacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PharmacyOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderedConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    DispensedConceptId = table.Column<Guid>(type: "uuid", nullable: false),
                    MedicationAlternativeId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderedDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    OrderedDoseUnitItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    MappedDose = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    MappedDoseUnitItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    InterchangeDoseMappingId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    SubstitutionAcknowledgementId = table.Column<Guid>(type: "uuid", nullable: true),
                    WasOutsideProtocol = table.Column<bool>(type: "boolean", nullable: false),
                    OutsideProtocolReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AppliedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_InterchangeApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InterchangeApplications_AppUsers_AppliedByUserId",
                        column: x => x.AppliedByUserId,
                        principalSchema: "shared",
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterchangeApplications_ClinicalCatalogItems_ReasonItemId",
                        column: x => x.ReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterchangeApplications_InterchangeDoseMappings_Interchange~",
                        column: x => x.InterchangeDoseMappingId,
                        principalSchema: "pharmacy",
                        principalTable: "InterchangeDoseMappings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterchangeApplications_MedicationAlternatives_MedicationAl~",
                        column: x => x.MedicationAlternativeId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationAlternatives",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterchangeApplications_MedicationConcepts_DispensedConcept~",
                        column: x => x.DispensedConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterchangeApplications_MedicationConcepts_OrderedConceptId",
                        column: x => x.OrderedConceptId,
                        principalSchema: "pharmacy",
                        principalTable: "MedicationConcepts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterchangeApplications_PharmacyOrders_PharmacyOrderId",
                        column: x => x.PharmacyOrderId,
                        principalSchema: "pharmacy",
                        principalTable: "PharmacyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterchangeApplications_SubstitutionAcknowledgements_Substi~",
                        column: x => x.SubstitutionAcknowledgementId,
                        principalSchema: "pharmacy",
                        principalTable: "SubstitutionAcknowledgements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeApplications_AppliedByUserId",
                schema: "pharmacy",
                table: "InterchangeApplications",
                column: "AppliedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeApplications_DispensedConceptId",
                schema: "pharmacy",
                table: "InterchangeApplications",
                column: "DispensedConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeApplications_InterchangeDoseMappingId",
                schema: "pharmacy",
                table: "InterchangeApplications",
                column: "InterchangeDoseMappingId");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeApplications_MedicationAlternativeId",
                schema: "pharmacy",
                table: "InterchangeApplications",
                column: "MedicationAlternativeId");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeApplications_OrderedConceptId",
                schema: "pharmacy",
                table: "InterchangeApplications",
                column: "OrderedConceptId");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeApplications_PharmacyOrderId",
                schema: "pharmacy",
                table: "InterchangeApplications",
                column: "PharmacyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeApplications_ReasonItemId",
                schema: "pharmacy",
                table: "InterchangeApplications",
                column: "ReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeApplications_SubstitutionAcknowledgementId",
                schema: "pharmacy",
                table: "InterchangeApplications",
                column: "SubstitutionAcknowledgementId");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeApplications_WasOutsideProtocol",
                schema: "pharmacy",
                table: "InterchangeApplications",
                column: "WasOutsideProtocol");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeConditions_MedicationAlternativeId_ConditionType",
                schema: "pharmacy",
                table: "InterchangeConditions",
                columns: new[] { "MedicationAlternativeId", "ConditionType" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeDoseMappings_AlternativeDoseUnitItemId",
                schema: "pharmacy",
                table: "InterchangeDoseMappings",
                column: "AlternativeDoseUnitItemId");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeDoseMappings_MedicationAlternativeId_OrderedDose~",
                schema: "pharmacy",
                table: "InterchangeDoseMappings",
                columns: new[] { "MedicationAlternativeId", "OrderedDose", "OrderedDoseUnitItemId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_InterchangeDoseMappings_OrderedDoseUnitItemId",
                schema: "pharmacy",
                table: "InterchangeDoseMappings",
                column: "OrderedDoseUnitItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InterchangeApplications",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "InterchangeConditions",
                schema: "pharmacy");

            migrationBuilder.DropTable(
                name: "InterchangeDoseMappings",
                schema: "pharmacy");

            migrationBuilder.DropColumn(
                name: "DoseConversionFactor",
                schema: "pharmacy",
                table: "MedicationAlternatives");
        }
    }
}
