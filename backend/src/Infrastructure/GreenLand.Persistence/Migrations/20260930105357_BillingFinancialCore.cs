using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BillingFinancialCore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_SupplierId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntries_SourceType_SourceId",
                schema: "billing",
                table: "JournalEntries");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_CustomerId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_CostCenterId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.EnsureSchema(
                name: "integration");

            migrationBuilder.AddColumn<Guid>(
                name: "ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceLineNumber",
                schema: "billing",
                table: "TaxTransactions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TaxAccountId",
                schema: "billing",
                table: "TaxTransactions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                schema: "billing",
                table: "SupplierPayments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReferenceKey",
                schema: "billing",
                table: "SupplierPayments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxAmount",
                schema: "billing",
                table: "SupplierDebitNotes",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "ContractId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeliveryNoteId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountTotal",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "HeaderDiscountType",
                schema: "billing",
                table: "SalesInvoices",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HeaderDiscountValue",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesOrderId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Subtotal",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "TaxAccountId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxTotal",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "ContractId",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountTotal",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "HeaderDiscountType",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HeaderDiscountValue",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "MatchOverriddenAt",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MatchOverriddenBy",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MatchOverrideReason",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Subtotal",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "SupplierInvoiceKey",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierInvoiceNumber",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TaxAccountId",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxTotal",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BusinessUnitId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ContractId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CustomDimensionId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EmployeeId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RegionId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesChannelId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LandedCostPerUnit",
                schema: "inventory",
                table: "GoodsReceiptLines",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "AssetCategoryId",
                schema: "billing",
                table: "FixedAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AssetClassId",
                schema: "billing",
                table: "FixedAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalExpectedUnits",
                schema: "billing",
                table: "FixedAssets",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Units",
                schema: "billing",
                table: "DepreciationEntries",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreditAction",
                schema: "billing",
                table: "Customers",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CustomerGroupId",
                schema: "billing",
                table: "Customers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                schema: "billing",
                table: "CustomerPayments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReferenceKey",
                schema: "billing",
                table: "CustomerPayments",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxAmount",
                schema: "billing",
                table: "CustomerCreditNotes",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceBudgetId",
                schema: "billing",
                table: "Budgets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "BudgetLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "billing",
                table: "BudgetLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                schema: "billing",
                table: "BudgetLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProcurementStatus",
                schema: "billing",
                table: "BillingSuppliers",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ProcurementStatusChangedAt",
                schema: "billing",
                table: "BillingSuppliers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProcurementStatusReason",
                schema: "billing",
                table: "BillingSuppliers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PurchaseLimit",
                schema: "billing",
                table: "BillingSuppliers",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AssetCategories",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_AssetCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BillingNotificationPreferences",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AppUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AlertType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_BillingNotificationPreferences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BillingNotificationProfiles",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AppUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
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
                    table.PrimaryKey("PK_BillingNotificationProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BillingNotifications",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AppUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AlertType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Severity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    DedupeKey = table.Column<string>(type: "character varying(96)", maxLength: 96, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    StatusDetail = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_BillingNotifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BillingNumberingSequences",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentType = table.Column<int>(type: "integer", nullable: false),
                    FiscalYearId = table.Column<Guid>(type: "uuid", nullable: false),
                    YearLabel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Prefix = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    NextValue = table.Column<int>(type: "integer", nullable: false),
                    Padding = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_BillingNumberingSequences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingNumberingSequences_FiscalYears_FiscalYearId",
                        column: x => x.FiscalYearId,
                        principalSchema: "billing",
                        principalTable: "FiscalYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Branches",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_Branches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BusinessUnits",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_BusinessUnits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClientApplications",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    ScopeList = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    AllowedIpRangeList = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false, defaultValue: ""),
                    RateLimitPerMinute = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("PK_ClientApplications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Companies",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_Companies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Contracts",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_Contracts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CreditControlPolicies",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LimitAction = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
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
                    table.PrimaryKey("PK_CreditControlPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CreditLimitApprovals",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ExposureAtRequest = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CreditLimitAtRequest = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    WorkflowInstanceId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_CreditLimitApprovals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CreditLimitApprovals_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "billing",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CurrencyRevaluationEntries",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    PeriodEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ForeignBalance = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    RateUsed = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    AdjustmentAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_CurrencyRevaluationEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CurrencyRevaluationEntries_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurrencyRevaluationEntries_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalSchema: "billing",
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomDimensions",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_CustomDimensions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CustomerGroups",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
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
                    table.PrimaryKey("PK_CustomerGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Departments",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_Departments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DimensionEmployees",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_DimensionEmployees", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiscountCalculationPolicies",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    FirstStage = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SecondStage = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ThirdStage = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    TaxBase = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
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
                    table.PrimaryKey("PK_DiscountCalculationPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IntegrationAuditEntries",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientApplicationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApiKeyId = table.Column<Guid>(type: "uuid", nullable: true),
                    Event = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Detail = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Actor = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_IntegrationAuditEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LandedCostAllocations",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AllocationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    PostedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_LandedCostAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LandedCostAllocations_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalSchema: "billing",
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PeriodClosingChecklists",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FiscalPeriodId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_PeriodClosingChecklists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PeriodClosingChecklists_FiscalPeriods_FiscalPeriodId",
                        column: x => x.FiscalPeriodId,
                        principalSchema: "billing",
                        principalTable: "FiscalPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PostingRules",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Event = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DebitAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreditAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxAccountId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_PostingRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PostingRules_Accounts_CreditAccountId",
                        column: x => x.CreditAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PostingRules_Accounts_DebitAccountId",
                        column: x => x.DebitAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PostingRules_Accounts_TaxAccountId",
                        column: x => x.TaxAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Projects",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_Projects", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecurringJournalTemplates",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Frequency = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    IntervalCount = table.Column<int>(type: "integer", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    MaxOccurrences = table.Column<int>(type: "integer", nullable: true),
                    OccurrencesGenerated = table.Column<int>(type: "integer", nullable: false),
                    NextRunDate = table.Column<DateOnly>(type: "date", nullable: true),
                    LastRunDate = table.Column<DateOnly>(type: "date", nullable: true),
                    AutoPost = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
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
                    table.PrimaryKey("PK_RecurringJournalTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Regions",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_Regions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoundingPolicies",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PriceDecimals = table.Column<int>(type: "integer", nullable: false),
                    PriceMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    LineDecimals = table.Column<int>(type: "integer", nullable: false),
                    LineMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    InvoiceDecimals = table.Column<int>(type: "integer", nullable: false),
                    InvoiceMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    TaxDecimals = table.Column<int>(type: "integer", nullable: false),
                    TaxMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ExchangeRateDecimals = table.Column<int>(type: "integer", nullable: false),
                    ExchangeRateMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    CurrencyMethod = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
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
                    table.PrimaryKey("PK_RoundingPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SalesChannels",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_SalesChannels", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TaxGroups",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_TaxGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AssetClasses",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AssetCategoryId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_AssetClasses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetClasses_AssetCategories_AssetCategoryId",
                        column: x => x.AssetCategoryId,
                        principalSchema: "billing",
                        principalTable: "AssetCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApiKeys",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    KeyPrefix = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    KeyHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevokedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    RevokedReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LastUsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_ApiKeys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApiKeys_ClientApplications_ClientApplicationId",
                        column: x => x.ClientApplicationId,
                        principalSchema: "integration",
                        principalTable: "ClientApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WebhookSubscriptions",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    EventTypeList = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    SecretVersion = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_WebhookSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WebhookSubscriptions_ClientApplications_ClientApplicationId",
                        column: x => x.ClientApplicationId,
                        principalSchema: "integration",
                        principalTable: "ClientApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DiscountRuleSets",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Application = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CustomerGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: true),
                    ContractId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_DiscountRuleSets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountRuleSets_BillingSuppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "billing",
                        principalTable: "BillingSuppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiscountRuleSets_Contracts_ContractId",
                        column: x => x.ContractId,
                        principalSchema: "billing",
                        principalTable: "Contracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiscountRuleSets_CustomerGroups_CustomerGroupId",
                        column: x => x.CustomerGroupId,
                        principalSchema: "billing",
                        principalTable: "CustomerGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiscountRuleSets_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "billing",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LandedCostCharges",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LandedCostAllocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ChargeType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Treatment = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    AllocationBasis = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Payee = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxRate = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    IsTaxRecoverable = table.Column<bool>(type: "boolean", nullable: false),
                    ExpenseAccountId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_LandedCostCharges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LandedCostCharges_Accounts_ExpenseAccountId",
                        column: x => x.ExpenseAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostCharges_BillingSuppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "billing",
                        principalTable: "BillingSuppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostCharges_LandedCostAllocations_LandedCostAllocatio~",
                        column: x => x.LandedCostAllocationId,
                        principalSchema: "billing",
                        principalTable: "LandedCostAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostCharges_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalSchema: "billing",
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LandedCostReceiptLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LandedCostAllocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptId = table.Column<Guid>(type: "uuid", nullable: false),
                    GoodsReceiptLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitCost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    WeightKg = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    VolumeCubicMetres = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    CustomFactor = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AllocatedAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CapitalizedAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_LandedCostReceiptLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_GoodsReceiptLines_GoodsReceiptLineId",
                        column: x => x.GoodsReceiptLineId,
                        principalSchema: "inventory",
                        principalTable: "GoodsReceiptLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_GoodsReceipts_GoodsReceiptId",
                        column: x => x.GoodsReceiptId,
                        principalSchema: "inventory",
                        principalTable: "GoodsReceipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_LandedCostAllocations_LandedCostAllo~",
                        column: x => x.LandedCostAllocationId,
                        principalSchema: "billing",
                        principalTable: "LandedCostAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandedCostReceiptLines_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PeriodClosingChecklistItems",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PeriodClosingChecklistId = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskType = table.Column<int>(type: "integer", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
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
                    table.PrimaryKey("PK_PeriodClosingChecklistItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PeriodClosingChecklistItems_PeriodClosingChecklists_PeriodC~",
                        column: x => x.PeriodClosingChecklistId,
                        principalSchema: "billing",
                        principalTable: "PeriodClosingChecklists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringJournalRuns",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurrenceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    GeneratedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_RecurringJournalRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurringJournalRuns_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalSchema: "billing",
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringJournalRuns_RecurringJournalTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalSchema: "billing",
                        principalTable: "RecurringJournalTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringJournalTemplateLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Debit = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Credit = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CostCenterId = table.Column<Guid>(type: "uuid", nullable: true),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_RecurringJournalTemplateLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurringJournalTemplateLines_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringJournalTemplateLines_RecurringJournalTemplates_Tem~",
                        column: x => x.TemplateId,
                        principalSchema: "billing",
                        principalTable: "RecurringJournalTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TaxGroupMembers",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TaxGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsCompound = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_TaxGroupMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaxGroupMembers_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalSchema: "billing",
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxGroupMembers_TaxGroups_TaxGroupId",
                        column: x => x.TaxGroupId,
                        principalSchema: "billing",
                        principalTable: "TaxGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WebhookDeliveries",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WebhookSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeliveredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastStatusCode = table.Column<int>(type: "integer", nullable: true),
                    LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_WebhookDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WebhookDeliveries_WebhookSubscriptions_WebhookSubscriptionId",
                        column: x => x.WebhookSubscriptionId,
                        principalSchema: "integration",
                        principalTable: "WebhookSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DiscountRules",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DiscountRuleSetId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Stage = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ValueType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    ItemCategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    MinimumQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    MinimumAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_DiscountRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountRules_DiscountRuleSets_DiscountRuleSetId",
                        column: x => x.DiscountRuleSetId,
                        principalSchema: "billing",
                        principalTable: "DiscountRuleSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiscountRules_ItemCategories_ItemCategoryId",
                        column: x => x.ItemCategoryId,
                        principalSchema: "inventory",
                        principalTable: "ItemCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiscountRules_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseInvoiceLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchaseInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    DiscountValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountRuleSetId = table.Column<Guid>(type: "uuid", nullable: true),
                    LineDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    LineDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    ItemDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ItemDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    InvoiceDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    InvoiceDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxableAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ExpenseAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_PurchaseInvoiceLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceLines_Accounts_ExpenseAccountId",
                        column: x => x.ExpenseAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceLines_DiscountRuleSets_DiscountRuleSetId",
                        column: x => x.DiscountRuleSetId,
                        principalSchema: "billing",
                        principalTable: "DiscountRuleSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceLines_DiscountRules_InvoiceDiscountRuleId",
                        column: x => x.InvoiceDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceLines_DiscountRules_ItemDiscountRuleId",
                        column: x => x.ItemDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceLines_DiscountRules_LineDiscountRuleId",
                        column: x => x.LineDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceLines_PurchaseInvoices_PurchaseInvoiceId",
                        column: x => x.PurchaseInvoiceId,
                        principalSchema: "billing",
                        principalTable: "PurchaseInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceLines_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalSchema: "billing",
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceLines_TaxGroups_TaxGroupId",
                        column: x => x.TaxGroupId,
                        principalSchema: "billing",
                        principalTable: "TaxGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryNoteLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DeliveryNoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    SalesOrderLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_DeliveryNoteLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeliveryNoteLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryNotes",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SalesOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeliveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SalesInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_DeliveryNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeliveryNotes_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "billing",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryNotes_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalSchema: "billing",
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryNotes_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QuotationLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    QuotationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    DiscountValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountRuleSetId = table.Column<Guid>(type: "uuid", nullable: true),
                    LineDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    LineDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    ItemDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ItemDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    InvoiceDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    InvoiceDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxableAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuotationLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuotationLines_Accounts_RevenueAccountId",
                        column: x => x.RevenueAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuotationLines_DiscountRuleSets_DiscountRuleSetId",
                        column: x => x.DiscountRuleSetId,
                        principalSchema: "billing",
                        principalTable: "DiscountRuleSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuotationLines_DiscountRules_InvoiceDiscountRuleId",
                        column: x => x.InvoiceDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuotationLines_DiscountRules_ItemDiscountRuleId",
                        column: x => x.ItemDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuotationLines_DiscountRules_LineDiscountRuleId",
                        column: x => x.LineDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuotationLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuotationLines_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalSchema: "billing",
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuotationLines_TaxGroups_TaxGroupId",
                        column: x => x.TaxGroupId,
                        principalSchema: "billing",
                        principalTable: "TaxGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Quotations",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    PreviousRevisionId = table.Column<Guid>(type: "uuid", nullable: true),
                    QuotationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidUntil = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SalesOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContractId = table.Column<Guid>(type: "uuid", nullable: true),
                    SalespersonId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DiscountRuleSetId = table.Column<Guid>(type: "uuid", nullable: true),
                    HeaderDiscountType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    HeaderDiscountValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Subtotal = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountTotal = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxTotal = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quotations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Quotations_Contracts_ContractId",
                        column: x => x.ContractId,
                        principalSchema: "billing",
                        principalTable: "Contracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quotations_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "billing",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quotations_DiscountRuleSets_DiscountRuleSetId",
                        column: x => x.DiscountRuleSetId,
                        principalSchema: "billing",
                        principalTable: "DiscountRuleSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quotations_Quotations_PreviousRevisionId",
                        column: x => x.PreviousRevisionId,
                        principalSchema: "billing",
                        principalTable: "Quotations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quotations_Salespeople_SalespersonId",
                        column: x => x.SalespersonId,
                        principalSchema: "billing",
                        principalTable: "Salespeople",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesOrders",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OrderDate = table.Column<DateOnly>(type: "date", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestedDeliveryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SourceQuotationId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContractId = table.Column<Guid>(type: "uuid", nullable: true),
                    SalespersonId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DiscountRuleSetId = table.Column<Guid>(type: "uuid", nullable: true),
                    HeaderDiscountType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    HeaderDiscountValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Subtotal = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountTotal = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxTotal = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesOrders_Contracts_ContractId",
                        column: x => x.ContractId,
                        principalSchema: "billing",
                        principalTable: "Contracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrders_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "billing",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrders_DiscountRuleSets_DiscountRuleSetId",
                        column: x => x.DiscountRuleSetId,
                        principalSchema: "billing",
                        principalTable: "DiscountRuleSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrders_Quotations_SourceQuotationId",
                        column: x => x.SourceQuotationId,
                        principalSchema: "billing",
                        principalTable: "Quotations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrders_Salespeople_SalespersonId",
                        column: x => x.SalespersonId,
                        principalSchema: "billing",
                        principalTable: "Salespeople",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrders_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesOrderLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReservedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DeliveredQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    InvoicedQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    DiscountValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountRuleSetId = table.Column<Guid>(type: "uuid", nullable: true),
                    LineDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    LineDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    ItemDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ItemDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    InvoiceDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    InvoiceDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxableAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_Accounts_RevenueAccountId",
                        column: x => x.RevenueAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_DiscountRuleSets_DiscountRuleSetId",
                        column: x => x.DiscountRuleSetId,
                        principalSchema: "billing",
                        principalTable: "DiscountRuleSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_DiscountRules_InvoiceDiscountRuleId",
                        column: x => x.InvoiceDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_DiscountRules_ItemDiscountRuleId",
                        column: x => x.ItemDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_DiscountRules_LineDiscountRuleId",
                        column: x => x.LineDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_SalesOrders_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalSchema: "billing",
                        principalTable: "SalesOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalSchema: "billing",
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_TaxGroups_TaxGroupId",
                        column: x => x.TaxGroupId,
                        principalSchema: "billing",
                        principalTable: "TaxGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesInvoiceLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesOrderLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    DiscountValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountRuleSetId = table.Column<Guid>(type: "uuid", nullable: true),
                    LineDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    LineDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    ItemDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ItemDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    InvoiceDiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    InvoiceDiscountRuleId = table.Column<Guid>(type: "uuid", nullable: true),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxableAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesInvoiceLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_Accounts_RevenueAccountId",
                        column: x => x.RevenueAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_DiscountRuleSets_DiscountRuleSetId",
                        column: x => x.DiscountRuleSetId,
                        principalSchema: "billing",
                        principalTable: "DiscountRuleSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_DiscountRules_InvoiceDiscountRuleId",
                        column: x => x.InvoiceDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_DiscountRules_ItemDiscountRuleId",
                        column: x => x.ItemDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_DiscountRules_LineDiscountRuleId",
                        column: x => x.LineDiscountRuleId,
                        principalSchema: "billing",
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalSchema: "billing",
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_SalesOrderLines_SalesOrderLineId",
                        column: x => x.SalesOrderLineId,
                        principalSchema: "billing",
                        principalTable: "SalesOrderLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalSchema: "billing",
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_TaxGroups_TaxGroupId",
                        column: x => x.TaxGroupId,
                        principalSchema: "billing",
                        principalTable: "TaxGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // ---- Data carried over from the 26 pre-squash billing migrations this one replaces ----------
            //
            // These ran as separate steps on the billing branch (AddSalesPurchaseInvoiceLines, AddDiscountEngine,
            // AddTaxAwareNotes). The branch's migrations all sorted before Baseline5 once main squashed, so a fresh
            // database would have run them before the schema they alter existed; they were regenerated as this one
            // migration after it. The backfills are the originals, placed after every table and column exists and
            // BEFORE the indexes and foreign keys below -- the order the originals ran in, and the one that
            // matters: TaxAccountId is added NOT NULL with an empty-GUID default, so its FK can only be created
            // once every existing tax transaction has been given its real account. Folded where a later step's
            // NOT NULL column now exists at CreateTable time rather than being added with a default afterwards.

            // Each tax transaction's GL account, recovered from its journal entry's credit line (Output) or
            // debit line (Input) -- the same inference the tax reconciliation made before the account was stored.
            migrationBuilder.Sql("""
                UPDATE billing."TaxTransactions" t
                SET "TaxAccountId" = (
                    SELECT l."AccountId" FROM billing."JournalEntryLines" l
                    WHERE l."JournalEntryId" = t."JournalEntryId"
                      AND ((t."Direction" = 'Output' AND l."CreditAmount" > 0) OR (t."Direction" = 'Input' AND l."DebitAmount" > 0))
                    LIMIT 1);
                """);

            // Existing invoices were single-amount documents: each becomes one untaxed line for its amount on its
            // own revenue/expense account, so posted ones still reconcile to their entry. The discount-stage and
            // taxable columns (AddDiscountEngine) take the values that step's own backfill gave them: no discount
            // at any stage, and tax always charged on the net.
            migrationBuilder.Sql("""
                UPDATE billing."SalesInvoices" SET "Subtotal" = "Amount";
                UPDATE billing."PurchaseInvoices" SET "Subtotal" = "Amount";

                INSERT INTO billing."SalesInvoiceLines"
                    ("Id", "SalesInvoiceId", "LineNumber", "ItemId", "Description", "Quantity", "UnitPrice", "DiscountType",
                     "DiscountValue", "LineDiscountAmount", "ItemDiscountAmount", "InvoiceDiscountAmount", "DiscountAmount",
                     "NetAmount", "TaxableAmount", "RevenueAccountId", "TaxCodeId", "TaxGroupId", "TaxAmount",
                     "CreatedAt", "CreatedBy", "IsDeleted", "RowVersion")
                SELECT gen_random_uuid(), i."Id", 1, NULL, COALESCE(NULLIF(LEFT(i."Description", 500), ''), 'Invoice amount'), 1, i."Amount", NULL,
                       0, 0, 0, 0, 0,
                       i."Amount", i."Amount", i."RevenueAccountId", NULL, NULL, 0,
                       i."CreatedAt", i."CreatedBy", i."IsDeleted", ''::bytea
                FROM billing."SalesInvoices" i;

                INSERT INTO billing."PurchaseInvoiceLines"
                    ("Id", "PurchaseInvoiceId", "LineNumber", "ItemId", "Description", "Quantity", "UnitPrice", "DiscountType",
                     "DiscountValue", "LineDiscountAmount", "ItemDiscountAmount", "InvoiceDiscountAmount", "DiscountAmount",
                     "NetAmount", "TaxableAmount", "ExpenseAccountId", "TaxCodeId", "TaxGroupId", "TaxAmount",
                     "CreatedAt", "CreatedBy", "IsDeleted", "RowVersion")
                SELECT gen_random_uuid(), i."Id", 1, NULL, COALESCE(NULLIF(LEFT(i."Description", 500), ''), 'Invoice amount'), 1, i."Amount", NULL,
                       0, 0, 0, 0, 0,
                       i."Amount", i."Amount", i."ExpenseAccountId", NULL, NULL, 0,
                       i."CreatedAt", i."CreatedBy", i."IsDeleted", ''::bytea
                FROM billing."PurchaseInvoices" i;
                """);

            // Invoice postings always described their tax transactions as "<number> line <n>", so the line each
            // one was charged on can be recovered for invoices posted before it was stored; returns need it.
            migrationBuilder.Sql("""
                UPDATE billing."TaxTransactions" AS t
                SET "SourceLineNumber" = CAST(substring(t."Description" from ' line ([0-9]+)$') AS integer)
                FROM billing."JournalEntries" AS e
                WHERE e."Id" = t."JournalEntryId"
                  AND e."SourceType" IN ('SalesInvoice', 'PurchaseInvoice')
                  AND t."Description" ~ ' line [0-9]+$';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_TaxTransactions_ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions",
                column: "ReversesTaxTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxTransactions_TaxAccountId",
                schema: "billing",
                table: "TaxTransactions",
                column: "TaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_SupplierId_PaymentReferenceKey",
                schema: "billing",
                table: "SupplierPayments",
                columns: new[] { "SupplierId", "PaymentReferenceKey" },
                unique: true,
                filter: "\"PaymentReferenceKey\" IS NOT NULL AND \"Status\" <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_ContractId",
                schema: "billing",
                table: "SalesInvoices",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_DeliveryNoteId",
                schema: "billing",
                table: "SalesInvoices",
                column: "DeliveryNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices",
                column: "DiscountRuleSetId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_SalesOrderId",
                schema: "billing",
                table: "SalesInvoices",
                column: "SalesOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_TaxAccountId",
                schema: "billing",
                table: "SalesInvoices",
                column: "TaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_ContractId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "DiscountRuleSetId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_SupplierId_SupplierInvoiceKey",
                schema: "billing",
                table: "PurchaseInvoices",
                columns: new[] { "SupplierId", "SupplierInvoiceKey" },
                unique: true,
                filter: "\"SupplierInvoiceKey\" IS NOT NULL AND \"Status\" NOT IN ('Cancelled', 'Voided')");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_TaxAccountId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "TaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_BranchId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_BusinessUnitId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "BusinessUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_CompanyId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_ContractId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_CustomDimensionId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "CustomDimensionId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_DepartmentId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_EmployeeId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_ProjectId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_RegionId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "RegionId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_SalesChannelId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "SalesChannelId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_SourceType_SourceId",
                schema: "billing",
                table: "JournalEntries",
                columns: new[] { "SourceType", "SourceId" },
                unique: true,
                filter: "\"SourceType\" = 'inventory' AND \"ReversalOfJournalEntryId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCostLayers_GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers",
                column: "GoodsReceiptLineId");

            migrationBuilder.CreateIndex(
                name: "IX_FixedAssets_AssetCategoryId",
                schema: "billing",
                table: "FixedAssets",
                column: "AssetCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_FixedAssets_AssetClassId",
                schema: "billing",
                table: "FixedAssets",
                column: "AssetClassId");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_CustomerGroupId",
                schema: "billing",
                table: "Customers",
                column: "CustomerGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CustomerId_PaymentReferenceKey",
                schema: "billing",
                table: "CustomerPayments",
                columns: new[] { "CustomerId", "PaymentReferenceKey" },
                unique: true,
                filter: "\"PaymentReferenceKey\" IS NOT NULL AND \"Status\" <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_SourceBudgetId",
                schema: "billing",
                table: "Budgets",
                column: "SourceBudgetId");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_BranchId",
                schema: "billing",
                table: "BudgetLines",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines",
                columns: new[] { "BudgetId", "AccountId", "FiscalPeriodId" });

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_DepartmentId",
                schema: "billing",
                table: "BudgetLines",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_ProjectId",
                schema: "billing",
                table: "BudgetLines",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_ClientApplicationId",
                schema: "integration",
                table: "ApiKeys",
                column: "ClientApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_KeyPrefix",
                schema: "integration",
                table: "ApiKeys",
                column: "KeyPrefix",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetCategories_Code",
                schema: "billing",
                table: "AssetCategories",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetClasses_AssetCategoryId",
                schema: "billing",
                table: "AssetClasses",
                column: "AssetCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_AssetClasses_Code",
                schema: "billing",
                table: "AssetClasses",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingNotificationPreferences_AppUserId_AlertType_Channel",
                schema: "billing",
                table: "BillingNotificationPreferences",
                columns: new[] { "AppUserId", "AlertType", "Channel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingNotificationProfiles_AppUserId",
                schema: "billing",
                table: "BillingNotificationProfiles",
                column: "AppUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingNotifications_AppUserId_Channel_DedupeKey",
                schema: "billing",
                table: "BillingNotifications",
                columns: new[] { "AppUserId", "Channel", "DedupeKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingNotifications_AppUserId_Channel_ReadAt",
                schema: "billing",
                table: "BillingNotifications",
                columns: new[] { "AppUserId", "Channel", "ReadAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BillingNumberingSequences_DocumentType_FiscalYearId",
                schema: "billing",
                table: "BillingNumberingSequences",
                columns: new[] { "DocumentType", "FiscalYearId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingNumberingSequences_FiscalYearId",
                schema: "billing",
                table: "BillingNumberingSequences",
                column: "FiscalYearId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_Code",
                schema: "billing",
                table: "Branches",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_Code",
                schema: "billing",
                table: "BusinessUnits",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClientApplications_Name",
                schema: "integration",
                table: "ClientApplications",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Companies_Code",
                schema: "billing",
                table: "Companies",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_Code",
                schema: "billing",
                table: "Contracts",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CreditLimitApprovals_CustomerId",
                schema: "billing",
                table: "CreditLimitApprovals",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_CreditLimitApprovals_DocumentType_DocumentId",
                schema: "billing",
                table: "CreditLimitApprovals",
                columns: new[] { "DocumentType", "DocumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_CreditLimitApprovals_Status",
                schema: "billing",
                table: "CreditLimitApprovals",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CurrencyRevaluationEntries_AccountId_CurrencyCode_PeriodEnd~",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                columns: new[] { "AccountId", "CurrencyCode", "PeriodEndDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurrencyRevaluationEntries_JournalEntryId",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomDimensions_Code",
                schema: "billing",
                table: "CustomDimensions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerGroups_Code",
                schema: "billing",
                table: "CustomerGroups",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNoteLines_DeliveryNoteId_LineNumber",
                schema: "billing",
                table: "DeliveryNoteLines",
                columns: new[] { "DeliveryNoteId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNoteLines_ItemId",
                schema: "billing",
                table: "DeliveryNoteLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNoteLines_SalesOrderLineId",
                schema: "billing",
                table: "DeliveryNoteLines",
                column: "SalesOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNotes_CustomerId",
                schema: "billing",
                table: "DeliveryNotes",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNotes_Number",
                schema: "billing",
                table: "DeliveryNotes",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNotes_SalesInvoiceId",
                schema: "billing",
                table: "DeliveryNotes",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNotes_SalesOrderId",
                schema: "billing",
                table: "DeliveryNotes",
                column: "SalesOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryNotes_WarehouseId",
                schema: "billing",
                table: "DeliveryNotes",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_Code",
                schema: "billing",
                table: "Departments",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DimensionEmployees_Code",
                schema: "billing",
                table: "DimensionEmployees",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountCalculationPolicies_Direction",
                schema: "billing",
                table: "DiscountCalculationPolicies",
                column: "Direction",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRules_DiscountRuleSetId_SortOrder",
                schema: "billing",
                table: "DiscountRules",
                columns: new[] { "DiscountRuleSetId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRules_ItemCategoryId",
                schema: "billing",
                table: "DiscountRules",
                column: "ItemCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRules_ItemId",
                schema: "billing",
                table: "DiscountRules",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleSets_Code",
                schema: "billing",
                table: "DiscountRuleSets",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleSets_ContractId",
                schema: "billing",
                table: "DiscountRuleSets",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleSets_CustomerGroupId",
                schema: "billing",
                table: "DiscountRuleSets",
                column: "CustomerGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleSets_CustomerId",
                schema: "billing",
                table: "DiscountRuleSets",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleSets_Direction_Application_IsActive",
                schema: "billing",
                table: "DiscountRuleSets",
                columns: new[] { "Direction", "Application", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleSets_SupplierId",
                schema: "billing",
                table: "DiscountRuleSets",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationAuditEntries_ClientApplicationId_OccurredAt",
                schema: "integration",
                table: "IntegrationAuditEntries",
                columns: new[] { "ClientApplicationId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostAllocations_JournalEntryId",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostAllocations_Number",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostAllocations_Status_AllocationDate",
                schema: "billing",
                table: "LandedCostAllocations",
                columns: new[] { "Status", "AllocationDate" });

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostCharges_ExpenseAccountId",
                schema: "billing",
                table: "LandedCostCharges",
                column: "ExpenseAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostCharges_LandedCostAllocationId_LineNumber",
                schema: "billing",
                table: "LandedCostCharges",
                columns: new[] { "LandedCostAllocationId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostCharges_SupplierId",
                schema: "billing",
                table: "LandedCostCharges",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostCharges_TaxCodeId",
                schema: "billing",
                table: "LandedCostCharges",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_GoodsReceiptId",
                schema: "billing",
                table: "LandedCostReceiptLines",
                column: "GoodsReceiptId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_GoodsReceiptLineId",
                schema: "billing",
                table: "LandedCostReceiptLines",
                column: "GoodsReceiptLineId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_ItemId",
                schema: "billing",
                table: "LandedCostReceiptLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_LandedCostAllocationId_GoodsReceiptL~",
                schema: "billing",
                table: "LandedCostReceiptLines",
                columns: new[] { "LandedCostAllocationId", "GoodsReceiptLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostReceiptLines_WarehouseId",
                schema: "billing",
                table: "LandedCostReceiptLines",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_PeriodClosingChecklistItems_PeriodClosingChecklistId_TaskTy~",
                schema: "billing",
                table: "PeriodClosingChecklistItems",
                columns: new[] { "PeriodClosingChecklistId", "TaskType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PeriodClosingChecklists_FiscalPeriodId",
                schema: "billing",
                table: "PeriodClosingChecklists",
                column: "FiscalPeriodId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PostingRules_CreditAccountId",
                schema: "billing",
                table: "PostingRules",
                column: "CreditAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PostingRules_DebitAccountId",
                schema: "billing",
                table: "PostingRules",
                column: "DebitAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PostingRules_Event",
                schema: "billing",
                table: "PostingRules",
                column: "Event",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PostingRules_TaxAccountId",
                schema: "billing",
                table: "PostingRules",
                column: "TaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Projects_Code",
                schema: "billing",
                table: "Projects",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "DiscountRuleSetId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_ExpenseAccountId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "ExpenseAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_InvoiceDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "InvoiceDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_ItemDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "ItemDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_ItemId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_LineDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "LineDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_PurchaseInvoiceId_LineNumber",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                columns: new[] { "PurchaseInvoiceId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_TaxCodeId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_TaxGroupId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "TaxGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_DiscountRuleSetId",
                schema: "billing",
                table: "QuotationLines",
                column: "DiscountRuleSetId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_InvoiceDiscountRuleId",
                schema: "billing",
                table: "QuotationLines",
                column: "InvoiceDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_ItemDiscountRuleId",
                schema: "billing",
                table: "QuotationLines",
                column: "ItemDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_ItemId",
                schema: "billing",
                table: "QuotationLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_LineDiscountRuleId",
                schema: "billing",
                table: "QuotationLines",
                column: "LineDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_QuotationId_LineNumber",
                schema: "billing",
                table: "QuotationLines",
                columns: new[] { "QuotationId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_RevenueAccountId",
                schema: "billing",
                table: "QuotationLines",
                column: "RevenueAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_TaxCodeId",
                schema: "billing",
                table: "QuotationLines",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_TaxGroupId",
                schema: "billing",
                table: "QuotationLines",
                column: "TaxGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_ContractId",
                schema: "billing",
                table: "Quotations",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_CustomerId",
                schema: "billing",
                table: "Quotations",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_DiscountRuleSetId",
                schema: "billing",
                table: "Quotations",
                column: "DiscountRuleSetId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_Number_Revision",
                schema: "billing",
                table: "Quotations",
                columns: new[] { "Number", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_PreviousRevisionId",
                schema: "billing",
                table: "Quotations",
                column: "PreviousRevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_SalesOrderId",
                schema: "billing",
                table: "Quotations",
                column: "SalesOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_SalespersonId",
                schema: "billing",
                table: "Quotations",
                column: "SalespersonId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_Status",
                schema: "billing",
                table: "Quotations",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringJournalRuns_JournalEntryId",
                schema: "billing",
                table: "RecurringJournalRuns",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringJournalRuns_TemplateId_OccurrenceDate",
                schema: "billing",
                table: "RecurringJournalRuns",
                columns: new[] { "TemplateId", "OccurrenceDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringJournalTemplateLines_AccountId",
                schema: "billing",
                table: "RecurringJournalTemplateLines",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringJournalTemplateLines_TemplateId_LineNumber",
                schema: "billing",
                table: "RecurringJournalTemplateLines",
                columns: new[] { "TemplateId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringJournalTemplates_Code",
                schema: "billing",
                table: "RecurringJournalTemplates",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringJournalTemplates_Status_NextRunDate",
                schema: "billing",
                table: "RecurringJournalTemplates",
                columns: new[] { "Status", "NextRunDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Regions_Code",
                schema: "billing",
                table: "Regions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesChannels_Code",
                schema: "billing",
                table: "SalesChannels",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "DiscountRuleSetId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_InvoiceDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "InvoiceDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_ItemDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "ItemDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_ItemId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_LineDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "LineDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_RevenueAccountId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "RevenueAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_SalesInvoiceId_LineNumber",
                schema: "billing",
                table: "SalesInvoiceLines",
                columns: new[] { "SalesInvoiceId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_SalesOrderLineId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "SalesOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_TaxCodeId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_TaxGroupId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "TaxGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_DiscountRuleSetId",
                schema: "billing",
                table: "SalesOrderLines",
                column: "DiscountRuleSetId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_InvoiceDiscountRuleId",
                schema: "billing",
                table: "SalesOrderLines",
                column: "InvoiceDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_ItemDiscountRuleId",
                schema: "billing",
                table: "SalesOrderLines",
                column: "ItemDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_ItemId",
                schema: "billing",
                table: "SalesOrderLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_LineDiscountRuleId",
                schema: "billing",
                table: "SalesOrderLines",
                column: "LineDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_RevenueAccountId",
                schema: "billing",
                table: "SalesOrderLines",
                column: "RevenueAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_SalesOrderId_LineNumber",
                schema: "billing",
                table: "SalesOrderLines",
                columns: new[] { "SalesOrderId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_TaxCodeId",
                schema: "billing",
                table: "SalesOrderLines",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_TaxGroupId",
                schema: "billing",
                table: "SalesOrderLines",
                column: "TaxGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_ContractId",
                schema: "billing",
                table: "SalesOrders",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CustomerId",
                schema: "billing",
                table: "SalesOrders",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_DiscountRuleSetId",
                schema: "billing",
                table: "SalesOrders",
                column: "DiscountRuleSetId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_Number",
                schema: "billing",
                table: "SalesOrders",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_SalespersonId",
                schema: "billing",
                table: "SalesOrders",
                column: "SalespersonId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_SourceQuotationId",
                schema: "billing",
                table: "SalesOrders",
                column: "SourceQuotationId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_Status",
                schema: "billing",
                table: "SalesOrders",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_WarehouseId",
                schema: "billing",
                table: "SalesOrders",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxGroupMembers_TaxCodeId",
                schema: "billing",
                table: "TaxGroupMembers",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxGroupMembers_TaxGroupId_TaxCodeId",
                schema: "billing",
                table: "TaxGroupMembers",
                columns: new[] { "TaxGroupId", "TaxCodeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxGroups_Code",
                schema: "billing",
                table: "TaxGroups",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveries_Status_NextAttemptAt",
                schema: "integration",
                table: "WebhookDeliveries",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveries_WebhookSubscriptionId_EventId",
                schema: "integration",
                table: "WebhookDeliveries",
                columns: new[] { "WebhookSubscriptionId", "EventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_ClientApplicationId",
                schema: "integration",
                table: "WebhookSubscriptions",
                column: "ClientApplicationId");

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetLines_Branches_BranchId",
                schema: "billing",
                table: "BudgetLines",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetLines_Departments_DepartmentId",
                schema: "billing",
                table: "BudgetLines",
                column: "DepartmentId",
                principalSchema: "billing",
                principalTable: "Departments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BudgetLines_Projects_ProjectId",
                schema: "billing",
                table: "BudgetLines",
                column: "ProjectId",
                principalSchema: "billing",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Budgets_Budgets_SourceBudgetId",
                schema: "billing",
                table: "Budgets",
                column: "SourceBudgetId",
                principalSchema: "billing",
                principalTable: "Budgets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_CustomerGroups_CustomerGroupId",
                schema: "billing",
                table: "Customers",
                column: "CustomerGroupId",
                principalSchema: "billing",
                principalTable: "CustomerGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FixedAssets_AssetCategories_AssetCategoryId",
                schema: "billing",
                table: "FixedAssets",
                column: "AssetCategoryId",
                principalSchema: "billing",
                principalTable: "AssetCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FixedAssets_AssetClasses_AssetClassId",
                schema: "billing",
                table: "FixedAssets",
                column: "AssetClassId",
                principalSchema: "billing",
                principalTable: "AssetClasses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryCostLayers_GoodsReceiptLines_GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers",
                column: "GoodsReceiptLineId",
                principalSchema: "inventory",
                principalTable: "GoodsReceiptLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_Branches_BranchId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_BusinessUnits_BusinessUnitId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "BusinessUnitId",
                principalSchema: "billing",
                principalTable: "BusinessUnits",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_Companies_CompanyId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_Contracts_ContractId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "ContractId",
                principalSchema: "billing",
                principalTable: "Contracts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_CustomDimensions_CustomDimensionId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "CustomDimensionId",
                principalSchema: "billing",
                principalTable: "CustomDimensions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_Departments_DepartmentId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "DepartmentId",
                principalSchema: "billing",
                principalTable: "Departments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_DimensionEmployees_EmployeeId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "EmployeeId",
                principalSchema: "billing",
                principalTable: "DimensionEmployees",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_Projects_ProjectId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "ProjectId",
                principalSchema: "billing",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_Regions_RegionId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "RegionId",
                principalSchema: "billing",
                principalTable: "Regions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_SalesChannels_SalesChannelId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "SalesChannelId",
                principalSchema: "billing",
                principalTable: "SalesChannels",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_Accounts_TaxAccountId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "TaxAccountId",
                principalSchema: "billing",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_Contracts_ContractId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "ContractId",
                principalSchema: "billing",
                principalTable: "Contracts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "DiscountRuleSetId",
                principalSchema: "billing",
                principalTable: "DiscountRuleSets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_Accounts_TaxAccountId",
                schema: "billing",
                table: "SalesInvoices",
                column: "TaxAccountId",
                principalSchema: "billing",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_Contracts_ContractId",
                schema: "billing",
                table: "SalesInvoices",
                column: "ContractId",
                principalSchema: "billing",
                principalTable: "Contracts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_DeliveryNotes_DeliveryNoteId",
                schema: "billing",
                table: "SalesInvoices",
                column: "DeliveryNoteId",
                principalSchema: "billing",
                principalTable: "DeliveryNotes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices",
                column: "DiscountRuleSetId",
                principalSchema: "billing",
                principalTable: "DiscountRuleSets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_SalesOrders_SalesOrderId",
                schema: "billing",
                table: "SalesInvoices",
                column: "SalesOrderId",
                principalSchema: "billing",
                principalTable: "SalesOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TaxTransactions_Accounts_TaxAccountId",
                schema: "billing",
                table: "TaxTransactions",
                column: "TaxAccountId",
                principalSchema: "billing",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TaxTransactions_TaxTransactions_ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions",
                column: "ReversesTaxTransactionId",
                principalSchema: "billing",
                principalTable: "TaxTransactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DeliveryNoteLines_DeliveryNotes_DeliveryNoteId",
                schema: "billing",
                table: "DeliveryNoteLines",
                column: "DeliveryNoteId",
                principalSchema: "billing",
                principalTable: "DeliveryNotes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DeliveryNoteLines_SalesOrderLines_SalesOrderLineId",
                schema: "billing",
                table: "DeliveryNoteLines",
                column: "SalesOrderLineId",
                principalSchema: "billing",
                principalTable: "SalesOrderLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DeliveryNotes_SalesOrders_SalesOrderId",
                schema: "billing",
                table: "DeliveryNotes",
                column: "SalesOrderId",
                principalSchema: "billing",
                principalTable: "SalesOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_QuotationLines_Quotations_QuotationId",
                schema: "billing",
                table: "QuotationLines",
                column: "QuotationId",
                principalSchema: "billing",
                principalTable: "Quotations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_SalesOrders_SalesOrderId",
                schema: "billing",
                table: "Quotations",
                column: "SalesOrderId",
                principalSchema: "billing",
                principalTable: "SalesOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BudgetLines_Branches_BranchId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetLines_Departments_DepartmentId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropForeignKey(
                name: "FK_BudgetLines_Projects_ProjectId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropForeignKey(
                name: "FK_Budgets_Budgets_SourceBudgetId",
                schema: "billing",
                table: "Budgets");

            migrationBuilder.DropForeignKey(
                name: "FK_Customers_CustomerGroups_CustomerGroupId",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropForeignKey(
                name: "FK_FixedAssets_AssetCategories_AssetCategoryId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropForeignKey(
                name: "FK_FixedAssets_AssetClasses_AssetClassId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryCostLayers_GoodsReceiptLines_GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_Branches_BranchId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_BusinessUnits_BusinessUnitId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_Companies_CompanyId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_Contracts_ContractId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_CustomDimensions_CustomDimensionId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_Departments_DepartmentId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_DimensionEmployees_EmployeeId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_Projects_ProjectId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_Regions_RegionId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_SalesChannels_SalesChannelId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_Accounts_TaxAccountId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_Contracts_ContractId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Accounts_TaxAccountId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Contracts_ContractId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_DeliveryNotes_DeliveryNoteId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_SalesOrders_SalesOrderId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_TaxTransactions_Accounts_TaxAccountId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_TaxTransactions_TaxTransactions_ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_SalesOrders_SalesOrderId",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropTable(
                name: "ApiKeys",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "AssetClasses",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "BillingNotificationPreferences",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "BillingNotificationProfiles",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "BillingNotifications",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "BillingNumberingSequences",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Branches",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "BusinessUnits",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Companies",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "CreditControlPolicies",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "CreditLimitApprovals",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "CurrencyRevaluationEntries",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "CustomDimensions",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "DeliveryNoteLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Departments",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "DimensionEmployees",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "DiscountCalculationPolicies",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "IntegrationAuditEntries",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "LandedCostCharges",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "LandedCostReceiptLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PeriodClosingChecklistItems",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PostingRules",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Projects",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PurchaseInvoiceLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "QuotationLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "RecurringJournalRuns",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "RecurringJournalTemplateLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Regions",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "RoundingPolicies",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SalesChannels",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SalesInvoiceLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "TaxGroupMembers",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "WebhookDeliveries",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "AssetCategories",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "DeliveryNotes",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "LandedCostAllocations",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PeriodClosingChecklists",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "RecurringJournalTemplates",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SalesOrderLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "WebhookSubscriptions",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "DiscountRules",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "TaxGroups",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "ClientApplications",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "SalesOrders",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Quotations",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "DiscountRuleSets",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Contracts",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "CustomerGroups",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_TaxTransactions_ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropIndex(
                name: "IX_TaxTransactions_TaxAccountId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_SupplierId_PaymentReferenceKey",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_ContractId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_DeliveryNoteId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_SalesOrderId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_TaxAccountId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_ContractId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_SupplierId_SupplierInvoiceKey",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_TaxAccountId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_BranchId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_BusinessUnitId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_CompanyId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_ContractId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_CustomDimensionId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_DepartmentId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_EmployeeId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_ProjectId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_RegionId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_SalesChannelId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntries_SourceType_SourceId",
                schema: "billing",
                table: "JournalEntries");

            migrationBuilder.DropIndex(
                name: "IX_InventoryCostLayers_GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers");

            migrationBuilder.DropIndex(
                name: "IX_FixedAssets_AssetCategoryId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropIndex(
                name: "IX_FixedAssets_AssetClassId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropIndex(
                name: "IX_Customers_CustomerGroupId",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_CustomerId_PaymentReferenceKey",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropIndex(
                name: "IX_Budgets_SourceBudgetId",
                schema: "billing",
                table: "Budgets");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_BranchId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_DepartmentId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropIndex(
                name: "IX_BudgetLines_ProjectId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropColumn(
                name: "ReversesTaxTransactionId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropColumn(
                name: "SourceLineNumber",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropColumn(
                name: "TaxAccountId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "PaymentReferenceKey",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "TaxAmount",
                schema: "billing",
                table: "SupplierDebitNotes");

            migrationBuilder.DropColumn(
                name: "ContractId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "DeliveryNoteId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "DiscountTotal",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "HeaderDiscountType",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "HeaderDiscountValue",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "SalesOrderId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "Subtotal",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "TaxAccountId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "TaxTotal",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ContractId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "DiscountTotal",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "HeaderDiscountType",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "HeaderDiscountValue",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "MatchOverriddenAt",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "MatchOverriddenBy",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "MatchOverrideReason",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "Subtotal",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "SupplierInvoiceKey",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "SupplierInvoiceNumber",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "TaxAccountId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "TaxTotal",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "BusinessUnitId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "ContractId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "CustomDimensionId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "EmployeeId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "RegionId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "SalesChannelId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "GoodsReceiptLineId",
                schema: "inventory",
                table: "InventoryCostLayers");

            migrationBuilder.DropColumn(
                name: "LandedCostPerUnit",
                schema: "inventory",
                table: "GoodsReceiptLines");

            migrationBuilder.DropColumn(
                name: "AssetCategoryId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropColumn(
                name: "AssetClassId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropColumn(
                name: "TotalExpectedUnits",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropColumn(
                name: "Units",
                schema: "billing",
                table: "DepreciationEntries");

            migrationBuilder.DropColumn(
                name: "CreditAction",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CustomerGroupId",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "PaymentReferenceKey",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "TaxAmount",
                schema: "billing",
                table: "CustomerCreditNotes");

            migrationBuilder.DropColumn(
                name: "SourceBudgetId",
                schema: "billing",
                table: "Budgets");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                schema: "billing",
                table: "BudgetLines");

            migrationBuilder.DropColumn(
                name: "ProcurementStatus",
                schema: "billing",
                table: "BillingSuppliers");

            migrationBuilder.DropColumn(
                name: "ProcurementStatusChangedAt",
                schema: "billing",
                table: "BillingSuppliers");

            migrationBuilder.DropColumn(
                name: "ProcurementStatusReason",
                schema: "billing",
                table: "BillingSuppliers");

            migrationBuilder.DropColumn(
                name: "PurchaseLimit",
                schema: "billing",
                table: "BillingSuppliers");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_SupplierId",
                schema: "billing",
                table: "SupplierPayments",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_SourceType_SourceId",
                schema: "billing",
                table: "JournalEntries",
                columns: new[] { "SourceType", "SourceId" },
                unique: true,
                filter: "\"SourceType\" IS NOT NULL AND \"ReversalOfJournalEntryId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CustomerId",
                schema: "billing",
                table: "CustomerPayments",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_CostCenterId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines",
                columns: new[] { "BudgetId", "AccountId", "CostCenterId", "FiscalPeriodId" },
                unique: true,
                filter: "\"CostCenterId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLines_BudgetId_AccountId_FiscalPeriodId",
                schema: "billing",
                table: "BudgetLines",
                columns: new[] { "BudgetId", "AccountId", "FiscalPeriodId" },
                unique: true,
                filter: "\"CostCenterId\" IS NULL");
        }
    }
}
