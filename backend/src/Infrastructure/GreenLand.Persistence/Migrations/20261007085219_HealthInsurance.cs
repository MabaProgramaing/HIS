using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HealthInsurance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovalNumber",
                schema: "billing",
                table: "PatientCharges",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimBatchId",
                schema: "billing",
                table: "PatientCharges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ClaimRejectedAmount",
                schema: "billing",
                table: "PatientCharges",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "ClaimRejectionReason",
                schema: "billing",
                table: "PatientCharges",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimRejectionReasonItemId",
                schema: "billing",
                table: "PatientCharges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CopayAmount",
                schema: "billing",
                table: "PatientCharges",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "InsurancePayerId",
                schema: "billing",
                table: "PatientCharges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InsurerShare",
                schema: "billing",
                table: "PatientCharges",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "PatientInsuranceId",
                schema: "billing",
                table: "PatientCharges",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InsurancePayers",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_InsurancePayers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InsurancePayers_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "billing",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InsuranceClaimBatches",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PeriodFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodTo = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ClaimedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RejectedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SalesInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SettledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_InsuranceClaimBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InsuranceClaimBatches_InsurancePayers_PayerId",
                        column: x => x.PayerId,
                        principalSchema: "billing",
                        principalTable: "InsurancePayers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InsuranceClaimBatches_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalSchema: "billing",
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayerPlans",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    VisitCopay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AnnualCap = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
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
                    table.PrimaryKey("PK_PayerPlans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayerPlans_InsurancePayers_PayerId",
                        column: x => x.PayerId,
                        principalSchema: "billing",
                        principalTable: "InsurancePayers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PatientInsurances",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    PayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_PatientInsurances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientInsurances_InsurancePayers_PayerId",
                        column: x => x.PayerId,
                        principalSchema: "billing",
                        principalTable: "InsurancePayers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientInsurances_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientInsurances_PayerPlans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "billing",
                        principalTable: "PayerPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayerPlanCoverages",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CoveragePercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    RequiresApproval = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_PayerPlanCoverages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayerPlanCoverages_PayerPlans_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "billing",
                        principalTable: "PayerPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_ClaimBatchId",
                schema: "billing",
                table: "PatientCharges",
                column: "ClaimBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_ClaimRejectionReasonItemId",
                schema: "billing",
                table: "PatientCharges",
                column: "ClaimRejectionReasonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_InsurancePayerId_ClaimBatchId",
                schema: "billing",
                table: "PatientCharges",
                columns: new[] { "InsurancePayerId", "ClaimBatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_PatientInsuranceId",
                schema: "billing",
                table: "PatientCharges",
                column: "PatientInsuranceId");

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceClaimBatches_IsDeleted",
                schema: "billing",
                table: "InsuranceClaimBatches",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceClaimBatches_Number",
                schema: "billing",
                table: "InsuranceClaimBatches",
                column: "Number",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceClaimBatches_PayerId_Status",
                schema: "billing",
                table: "InsuranceClaimBatches",
                columns: new[] { "PayerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceClaimBatches_SalesInvoiceId",
                schema: "billing",
                table: "InsuranceClaimBatches",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_InsurancePayers_Code",
                schema: "billing",
                table: "InsurancePayers",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_InsurancePayers_CustomerId",
                schema: "billing",
                table: "InsurancePayers",
                column: "CustomerId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InsurancePayers_IsDeleted",
                schema: "billing",
                table: "InsurancePayers",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientInsurances_ActivePerPatient",
                schema: "billing",
                table: "PatientInsurances",
                column: "PatientId",
                unique: true,
                filter: "\"IsActive\" = true AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientInsurances_IsDeleted",
                schema: "billing",
                table: "PatientInsurances",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientInsurances_PayerId",
                schema: "billing",
                table: "PatientInsurances",
                column: "PayerId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientInsurances_PlanId",
                schema: "billing",
                table: "PatientInsurances",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_PayerPlanCoverages_PlanId_Category",
                schema: "billing",
                table: "PayerPlanCoverages",
                columns: new[] { "PlanId", "Category" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PayerPlans_Code",
                schema: "billing",
                table: "PayerPlans",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PayerPlans_IsDeleted",
                schema: "billing",
                table: "PayerPlans",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PayerPlans_PayerId",
                schema: "billing",
                table: "PayerPlans",
                column: "PayerId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientCharges_ClinicalCatalogItems_ClaimRejectionReasonIte~",
                schema: "billing",
                table: "PatientCharges",
                column: "ClaimRejectionReasonItemId",
                principalSchema: "emr",
                principalTable: "ClinicalCatalogItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PatientCharges_InsuranceClaimBatches_ClaimBatchId",
                schema: "billing",
                table: "PatientCharges",
                column: "ClaimBatchId",
                principalSchema: "billing",
                principalTable: "InsuranceClaimBatches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PatientCharges_InsurancePayers_InsurancePayerId",
                schema: "billing",
                table: "PatientCharges",
                column: "InsurancePayerId",
                principalSchema: "billing",
                principalTable: "InsurancePayers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PatientCharges_PatientInsurances_PatientInsuranceId",
                schema: "billing",
                table: "PatientCharges",
                column: "PatientInsuranceId",
                principalSchema: "billing",
                principalTable: "PatientInsurances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PatientCharges_ClinicalCatalogItems_ClaimRejectionReasonIte~",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientCharges_InsuranceClaimBatches_ClaimBatchId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientCharges_InsurancePayers_InsurancePayerId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientCharges_PatientInsurances_PatientInsuranceId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropTable(
                name: "InsuranceClaimBatches",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PatientInsurances",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PayerPlanCoverages",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PayerPlans",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "InsurancePayers",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_PatientCharges_ClaimBatchId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropIndex(
                name: "IX_PatientCharges_ClaimRejectionReasonItemId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropIndex(
                name: "IX_PatientCharges_InsurancePayerId_ClaimBatchId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropIndex(
                name: "IX_PatientCharges_PatientInsuranceId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "ApprovalNumber",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "ClaimBatchId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "ClaimRejectedAmount",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "ClaimRejectionReason",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "ClaimRejectionReasonItemId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "CopayAmount",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "InsurancePayerId",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "InsurerShare",
                schema: "billing",
                table: "PatientCharges");

            migrationBuilder.DropColumn(
                name: "PatientInsuranceId",
                schema: "billing",
                table: "PatientCharges");
        }
    }
}
