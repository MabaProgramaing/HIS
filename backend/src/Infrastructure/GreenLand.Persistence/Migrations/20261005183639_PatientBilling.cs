using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PatientBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PatientId",
                schema: "billing",
                table: "Customers",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BillableServices",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DepartmentItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_BillableServices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillableServices_Accounts_RevenueAccountId",
                        column: x => x.RevenueAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillableServices_ClinicalCatalogItems_DepartmentItemId",
                        column: x => x.DepartmentItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PatientCharges",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncounterId = table.Column<Guid>(type: "uuid", nullable: true),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    BillableServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SourceKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ChargedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SalesInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    VoidReasonItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    VoidReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    VoidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PatientCharges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatientCharges_Appointments_AppointmentId",
                        column: x => x.AppointmentId,
                        principalSchema: "emr",
                        principalTable: "Appointments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientCharges_BillableServices_BillableServiceId",
                        column: x => x.BillableServiceId,
                        principalSchema: "billing",
                        principalTable: "BillableServices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientCharges_ClinicalCatalogItems_VoidReasonItemId",
                        column: x => x.VoidReasonItemId,
                        principalSchema: "emr",
                        principalTable: "ClinicalCatalogItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientCharges_Encounters_EncounterId",
                        column: x => x.EncounterId,
                        principalSchema: "emr",
                        principalTable: "Encounters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientCharges_Patients_PatientId",
                        column: x => x.PatientId,
                        principalSchema: "emr",
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PatientCharges_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalSchema: "billing",
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_PatientId",
                schema: "billing",
                table: "Customers",
                column: "PatientId",
                unique: true,
                filter: "\"PatientId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BillableServices_ActiveConsultationPerDepartment",
                schema: "billing",
                table: "BillableServices",
                column: "DepartmentItemId",
                unique: true,
                filter: "\"DepartmentItemId\" IS NOT NULL AND \"IsActive\" = true AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_BillableServices_Code",
                schema: "billing",
                table: "BillableServices",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_BillableServices_IsDeleted",
                schema: "billing",
                table: "BillableServices",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_BillableServices_RevenueAccountId",
                schema: "billing",
                table: "BillableServices",
                column: "RevenueAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_AppointmentId",
                schema: "billing",
                table: "PatientCharges",
                column: "AppointmentId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_BillableServiceId",
                schema: "billing",
                table: "PatientCharges",
                column: "BillableServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_EncounterId",
                schema: "billing",
                table: "PatientCharges",
                column: "EncounterId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_IsDeleted",
                schema: "billing",
                table: "PatientCharges",
                column: "IsDeleted",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_PatientId_Status",
                schema: "billing",
                table: "PatientCharges",
                columns: new[] { "PatientId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_SalesInvoiceId",
                schema: "billing",
                table: "PatientCharges",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_SourceKey",
                schema: "billing",
                table: "PatientCharges",
                column: "SourceKey",
                unique: true,
                filter: "\"SourceKey\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_PatientCharges_VoidReasonItemId",
                schema: "billing",
                table: "PatientCharges",
                column: "VoidReasonItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Patients_PatientId",
                schema: "billing",
                table: "Customers",
                column: "PatientId",
                principalSchema: "emr",
                principalTable: "Patients",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Customers_Patients_PatientId",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropTable(
                name: "PatientCharges",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "BillableServices",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_Customers_PatientId",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "PatientId",
                schema: "billing",
                table: "Customers");
        }
    }
}
