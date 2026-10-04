using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    /// <summary>
    /// PR #94 (billing financial core domain model) as one step from main's schema. The branch's own nine
    /// migrations (20260927090003 .. 20260927213011) were written before main's 20260930 billing
    /// migrations and re-created SalesReturns that main had already created, so on a production
    /// database they failed with 'relation "SalesReturns" already exists'. This is the EF diff from
    /// main's snapshot to the branch's model, plus the two data backfills those migrations carried.
    /// </summary>
    public partial class BillingFinancialCoreDomainModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalesReturnLines_Accounts_RevenueAccountId",
                schema: "billing",
                table: "SalesReturnLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesReturnLines_SalesInvoiceLines_SalesInvoiceLineId",
                schema: "billing",
                table: "SalesReturnLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesReturns_FiscalPeriods_FiscalPeriodId",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesReturns_JournalEntries_JournalEntryId",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturns_FiscalPeriodId",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturns_JournalEntryId",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturnLines_RevenueAccountId",
                schema: "billing",
                table: "SalesReturnLines");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturnLines_SalesReturnId_LineNumber",
                schema: "billing",
                table: "SalesReturnLines");

            migrationBuilder.DropIndex(
                name: "IX_ExchangeRates_CurrencyCode_EffectiveDate",
                schema: "billing",
                table: "ExchangeRates");

            migrationBuilder.DropIndex(
                name: "IX_CurrencyRevaluationEntries_AccountId_CurrencyCode_PeriodEnd~",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.DropColumn(
                name: "FiscalPeriodId",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropColumn(
                name: "JournalEntryId",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropColumn(
                name: "NetAmount",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropColumn(
                name: "NetAmount",
                schema: "billing",
                table: "SalesReturnLines");

            migrationBuilder.DropColumn(
                name: "Restocked",
                schema: "billing",
                table: "SalesReturnLines");

            migrationBuilder.DropColumn(
                name: "RevenueAccountId",
                schema: "billing",
                table: "SalesReturnLines");

            migrationBuilder.RenameColumn(
                name: "TaxAmount",
                schema: "billing",
                table: "SalesReturns",
                newName: "CreditAmount");

            migrationBuilder.RenameColumn(
                name: "Notes",
                schema: "billing",
                table: "SalesReturns",
                newName: "Reason");

            migrationBuilder.RenameColumn(
                name: "TaxAmount",
                schema: "billing",
                table: "SalesReturnLines",
                newName: "UnitCost");

            migrationBuilder.RenameColumn(
                name: "SalesInvoiceLineId",
                schema: "billing",
                table: "SalesReturnLines",
                newName: "DeliveryNoteLineId");

            migrationBuilder.RenameIndex(
                name: "IX_SalesReturnLines_SalesInvoiceLineId",
                schema: "billing",
                table: "SalesReturnLines",
                newName: "IX_SalesReturnLines_DeliveryNoteLineId");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "TaxTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "SupplierPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "SupplierPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "SupplierPayments",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "SupplierPayments",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "SupplierPayments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "SupplierPayments",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RealizedExchangeDifference",
                schema: "billing",
                table: "SupplierPayments",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "SupplierPaymentAllocations",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "SupplierDebitNotes",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AlterColumn<Guid>(
                name: "WarehouseId",
                schema: "billing",
                table: "SalesReturns",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "DeliveryNoteId",
                schema: "billing",
                table: "SalesReturns",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CustomerCreditNoteId",
                schema: "billing",
                table: "SalesReturns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "ItemId",
                schema: "billing",
                table: "SalesReturnLines",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "SalesOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "SalesOrders",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "SalesOrders",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmountSettled",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "SalesInvoices",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "SalesInvoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "SalesInvoices",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CashRoundingIncrement",
                schema: "billing",
                table: "RoundingPolicies",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "Quotations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "Quotations",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "Quotations",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmountSettled",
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
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LandedCostAllocationId",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "PrepaidSchedules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "PettyCashFunds",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PurchaseInvoiceId",
                schema: "billing",
                table: "LandedCostCharges",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "LandedCostAllocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalJournalEntryId",
                schema: "billing",
                table: "LandedCostAllocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReversedAt",
                schema: "billing",
                table: "LandedCostAllocations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "JournalEntryLines",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,6)",
                oldPrecision: 18,
                oldScale: 6);

            migrationBuilder.AddColumn<Guid>(
                name: "IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "FixedAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RateType",
                schema: "billing",
                table: "ExchangeRates",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "ReturnedQuantity",
                schema: "billing",
                table: "DeliveryNoteLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "Customers",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "billing",
                table: "CustomerPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CashRoundingDifference",
                schema: "billing",
                table: "CustomerPayments",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "CustomerPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "CustomerPayments",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "CustomerPayments",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "CustomerPayments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "CustomerPayments",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RealizedExchangeDifference",
                schema: "billing",
                table: "CustomerPayments",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "CustomerPaymentAllocations",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                schema: "billing",
                table: "CustomerCreditNotes",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReportingCurrencyCode",
                schema: "billing",
                table: "Companies",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "BillingSuppliers",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "BankAccounts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                schema: "billing",
                table: "BankAccounts",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                schema: "billing",
                table: "Accruals",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BillingDataScopes",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_BillingDataScopes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingDataScopes_Branches_BranchId",
                        column: x => x.BranchId,
                        principalSchema: "billing",
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingDataScopes_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "billing",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IntercompanyTransactions",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FromCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    TransactionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FiscalPeriodId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    FromAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    DueFromAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    DueToAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    VoidJournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_IntercompanyTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Accounts_DueFromAccountId",
                        column: x => x.DueFromAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Accounts_DueToAccountId",
                        column: x => x.DueToAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Accounts_FromAccountId",
                        column: x => x.FromAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Accounts_ToAccountId",
                        column: x => x.ToAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Companies_FromCompanyId",
                        column: x => x.FromCompanyId,
                        principalSchema: "billing",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_Companies_ToCompanyId",
                        column: x => x.ToCompanyId,
                        principalSchema: "billing",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_FiscalPeriods_FiscalPeriodId",
                        column: x => x.FiscalPeriodId,
                        principalSchema: "billing",
                        principalTable: "FiscalPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalSchema: "billing",
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntercompanyTransactions_JournalEntries_VoidJournalEntryId",
                        column: x => x.VoidJournalEntryId,
                        principalSchema: "billing",
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ItemSalesControls",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    MinimumPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    IsRestricted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_ItemSalesControls", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItemSalesControls_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringSalesInvoices",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: true),
                    Frequency = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    IntervalCount = table.Column<int>(type: "integer", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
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
                    table.PrimaryKey("PK_RecurringSalesInvoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurringSalesInvoices_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "billing",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringSalesInvoices_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "billing",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesControlApprovals",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Breaches = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    BreachSignature = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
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
                    table.PrimaryKey("PK_SalesControlApprovals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesControlApprovals_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "billing",
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesControlPolicies",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MinimumMarginPercent = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true),
                    MaximumDiscountPercent = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true),
                    ManualDiscountApprovalPercent = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true),
                    FlagLossMakingSales = table.Column<bool>(type: "boolean", nullable: false),
                    Action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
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
                    table.PrimaryKey("PK_SalesControlPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WarehouseCompanies",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_WarehouseCompanies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WarehouseCompanies_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "billing",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WarehouseCompanies_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringSalesInvoiceLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RecurringSalesInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    DiscountValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxGroupId = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_RecurringSalesInvoiceLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurringSalesInvoiceLines_Accounts_RevenueAccountId",
                        column: x => x.RevenueAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringSalesInvoiceLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringSalesInvoiceLines_RecurringSalesInvoices_Recurring~",
                        column: x => x.RecurringSalesInvoiceId,
                        principalSchema: "billing",
                        principalTable: "RecurringSalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RecurringSalesInvoiceLines_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalSchema: "billing",
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringSalesInvoiceLines_TaxGroups_TaxGroupId",
                        column: x => x.TaxGroupId,
                        principalSchema: "billing",
                        principalTable: "TaxGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringSalesInvoiceRuns",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RecurringSalesInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurrenceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SalesInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_RecurringSalesInvoiceRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurringSalesInvoiceRuns_RecurringSalesInvoices_RecurringS~",
                        column: x => x.RecurringSalesInvoiceId,
                        principalSchema: "billing",
                        principalTable: "RecurringSalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringSalesInvoiceRuns_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalSchema: "billing",
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaxTransactions_CompanyId",
                schema: "billing",
                table: "TaxTransactions",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_BranchId",
                schema: "billing",
                table: "SupplierPayments",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_CompanyId",
                schema: "billing",
                table: "SupplierPayments",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_CustomerCreditNoteId",
                schema: "billing",
                table: "SalesReturns",
                column: "CustomerCreditNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnLines_SalesReturnId",
                schema: "billing",
                table: "SalesReturnLines",
                column: "SalesReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CompanyId",
                schema: "billing",
                table: "SalesOrders",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_BranchId",
                schema: "billing",
                table: "SalesInvoices",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_CompanyId",
                schema: "billing",
                table: "SalesInvoices",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringJournalTemplateLines_CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_CompanyId",
                schema: "billing",
                table: "Quotations",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_BranchId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_CompanyId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_LandedCostAllocationId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "LandedCostAllocationId");

            migrationBuilder.CreateIndex(
                name: "IX_PrepaidSchedules_CompanyId",
                schema: "billing",
                table: "PrepaidSchedules",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PettyCashFunds_CompanyId",
                schema: "billing",
                table: "PettyCashFunds",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostCharges_PurchaseInvoiceId",
                schema: "billing",
                table: "LandedCostCharges",
                column: "PurchaseInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostAllocations_CompanyId",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_LandedCostAllocations_ReversalJournalEntryId",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "ReversalJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "IntercompanyPartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_FixedAssets_CompanyId",
                schema: "billing",
                table: "FixedAssets",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_CurrencyCode_EffectiveDate_RateType",
                schema: "billing",
                table: "ExchangeRates",
                columns: new[] { "CurrencyCode", "EffectiveDate", "RateType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_BranchId",
                schema: "billing",
                table: "CustomerPayments",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_CompanyId",
                schema: "billing",
                table: "CustomerPayments",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_CurrencyRevaluationEntries_AccountId_CurrencyCode_PeriodEnd~",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                columns: new[] { "AccountId", "CurrencyCode", "PeriodEndDate", "CompanyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurrencyRevaluationEntries_CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccounts_CompanyId",
                schema: "billing",
                table: "BankAccounts",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Accruals_CompanyId",
                schema: "billing",
                table: "Accruals",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingDataScopes_BranchId",
                schema: "billing",
                table: "BillingDataScopes",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingDataScopes_CompanyId",
                schema: "billing",
                table: "BillingDataScopes",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingDataScopes_UserId",
                schema: "billing",
                table: "BillingDataScopes",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_DueFromAccountId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "DueFromAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_DueToAccountId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "DueToAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_FiscalPeriodId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "FiscalPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_FromAccountId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "FromAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_FromCompanyId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "FromCompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_JournalEntryId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_Number",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_ToAccountId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "ToAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_ToCompanyId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "ToCompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_IntercompanyTransactions_VoidJournalEntryId",
                schema: "billing",
                table: "IntercompanyTransactions",
                column: "VoidJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_ItemSalesControls_ItemId",
                schema: "billing",
                table: "ItemSalesControls",
                column: "ItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoiceLines_ItemId",
                schema: "billing",
                table: "RecurringSalesInvoiceLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoiceLines_RecurringSalesInvoiceId_LineNumb~",
                schema: "billing",
                table: "RecurringSalesInvoiceLines",
                columns: new[] { "RecurringSalesInvoiceId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoiceLines_RevenueAccountId",
                schema: "billing",
                table: "RecurringSalesInvoiceLines",
                column: "RevenueAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoiceLines_TaxCodeId",
                schema: "billing",
                table: "RecurringSalesInvoiceLines",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoiceLines_TaxGroupId",
                schema: "billing",
                table: "RecurringSalesInvoiceLines",
                column: "TaxGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoiceRuns_RecurringSalesInvoiceId_Occurrenc~",
                schema: "billing",
                table: "RecurringSalesInvoiceRuns",
                columns: new[] { "RecurringSalesInvoiceId", "OccurrenceDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoiceRuns_SalesInvoiceId",
                schema: "billing",
                table: "RecurringSalesInvoiceRuns",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoices_Code",
                schema: "billing",
                table: "RecurringSalesInvoices",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoices_CompanyId",
                schema: "billing",
                table: "RecurringSalesInvoices",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoices_CustomerId",
                schema: "billing",
                table: "RecurringSalesInvoices",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringSalesInvoices_Status_NextRunDate",
                schema: "billing",
                table: "RecurringSalesInvoices",
                columns: new[] { "Status", "NextRunDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesControlApprovals_CustomerId",
                schema: "billing",
                table: "SalesControlApprovals",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesControlApprovals_DocumentType_DocumentId",
                schema: "billing",
                table: "SalesControlApprovals",
                columns: new[] { "DocumentType", "DocumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesControlApprovals_Status",
                schema: "billing",
                table: "SalesControlApprovals",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseCompanies_CompanyId",
                schema: "billing",
                table: "WarehouseCompanies",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseCompanies_WarehouseId",
                schema: "billing",
                table: "WarehouseCompanies",
                column: "WarehouseId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Accruals_Companies_CompanyId",
                schema: "billing",
                table: "Accruals",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BankAccounts_Companies_CompanyId",
                schema: "billing",
                table: "BankAccounts",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CurrencyRevaluationEntries_Companies_CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPayments_Branches_BranchId",
                schema: "billing",
                table: "CustomerPayments",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPayments_Companies_CompanyId",
                schema: "billing",
                table: "CustomerPayments",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FixedAssets_Companies_CompanyId",
                schema: "billing",
                table: "FixedAssets",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_JournalEntryLines_Companies_IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines",
                column: "IntercompanyPartnerId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LandedCostAllocations_Companies_CompanyId",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LandedCostAllocations_JournalEntries_ReversalJournalEntryId",
                schema: "billing",
                table: "LandedCostAllocations",
                column: "ReversalJournalEntryId",
                principalSchema: "billing",
                principalTable: "JournalEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LandedCostCharges_PurchaseInvoices_PurchaseInvoiceId",
                schema: "billing",
                table: "LandedCostCharges",
                column: "PurchaseInvoiceId",
                principalSchema: "billing",
                principalTable: "PurchaseInvoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PettyCashFunds_Companies_CompanyId",
                schema: "billing",
                table: "PettyCashFunds",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PrepaidSchedules_Companies_CompanyId",
                schema: "billing",
                table: "PrepaidSchedules",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_Branches_BranchId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_Companies_CompanyId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoices_LandedCostAllocations_LandedCostAllocation~",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "LandedCostAllocationId",
                principalSchema: "billing",
                principalTable: "LandedCostAllocations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Companies_CompanyId",
                schema: "billing",
                table: "Quotations",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RecurringJournalTemplateLines_Companies_CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_Branches_BranchId",
                schema: "billing",
                table: "SalesInvoices",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_Companies_CompanyId",
                schema: "billing",
                table: "SalesInvoices",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Companies_CompanyId",
                schema: "billing",
                table: "SalesOrders",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesReturnLines_DeliveryNoteLines_DeliveryNoteLineId",
                schema: "billing",
                table: "SalesReturnLines",
                column: "DeliveryNoteLineId",
                principalSchema: "billing",
                principalTable: "DeliveryNoteLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesReturns_CustomerCreditNotes_CustomerCreditNoteId",
                schema: "billing",
                table: "SalesReturns",
                column: "CustomerCreditNoteId",
                principalSchema: "billing",
                principalTable: "CustomerCreditNotes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_Branches_BranchId",
                schema: "billing",
                table: "SupplierPayments",
                column: "BranchId",
                principalSchema: "billing",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_Companies_CompanyId",
                schema: "billing",
                table: "SupplierPayments",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TaxTransactions_Companies_CompanyId",
                schema: "billing",
                table: "TaxTransactions",
                column: "CompanyId",
                principalSchema: "billing",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Carried from 20260927090003_AddMultiCurrencyDocuments (data backfill; the generated migration cannot express it).
            // Everything recorded before this was in the base currency: stamp it with the base currency's code, book every
            // posted invoice at its own amount, and count what payments and notes already cleared as settled at rate 1.
            migrationBuilder.Sql("""
                UPDATE billing."SalesInvoices"
                SET "CurrencyCode" = (SELECT "Code" FROM billing."Currencies" WHERE "IsBaseCurrency" AND NOT "IsDeleted" LIMIT 1),
                    "BaseAmount" = CASE WHEN "JournalEntryId" IS NULL THEN 0 ELSE "Amount" END,
                    "BaseAmountSettled" = "AmountPaid" + "AmountCredited";

                UPDATE billing."PurchaseInvoices"
                SET "CurrencyCode" = (SELECT "Code" FROM billing."Currencies" WHERE "IsBaseCurrency" AND NOT "IsDeleted" LIMIT 1),
                    "BaseAmount" = CASE WHEN "JournalEntryId" IS NULL THEN 0 ELSE "Amount" END,
                    "BaseAmountSettled" = "AmountPaid" + "AmountCredited";

                UPDATE billing."CustomerPayments"
                SET "CurrencyCode" = (SELECT "Code" FROM billing."Currencies" WHERE "IsBaseCurrency" AND NOT "IsDeleted" LIMIT 1);

                UPDATE billing."SupplierPayments"
                SET "CurrencyCode" = (SELECT "Code" FROM billing."Currencies" WHERE "IsBaseCurrency" AND NOT "IsDeleted" LIMIT 1);

                UPDATE billing."CustomerPaymentAllocations" SET "BaseAmount" = "Amount";
                UPDATE billing."SupplierPaymentAllocations" SET "BaseAmount" = "Amount";
                UPDATE billing."CustomerCreditNotes" SET "BaseAmount" = "Amount";
                UPDATE billing."SupplierDebitNotes" SET "BaseAmount" = "Amount";
                """);

            // Carried from 20260927110804_AddIntercompanyAndConsolidation (data backfill; the generated migration cannot express it).
            // Reversals used to copy only cost/profit centre, so an undone entry left its company, branch, project... figures
            // standing. Give each reversal line the dimensions of the original line it mirrors -- matched on the entry pair,
            // account, swapped amounts, currency, cost/profit centre and position -- and only where it has none yet.
            migrationBuilder.Sql("""
                WITH o AS (
                    SELECT l.*, row_number() OVER (PARTITION BY l."JournalEntryId", l."AccountId", l."DebitAmount", l."CreditAmount", l."CurrencyCode",
                                                   l."CostCenterId", l."ProfitCenterId" ORDER BY l."Id") AS rn
                    FROM billing."JournalEntryLines" l),
                r AS (
                    SELECT l.*, e."ReversalOfJournalEntryId",
                           row_number() OVER (PARTITION BY l."JournalEntryId", l."AccountId", l."DebitAmount", l."CreditAmount", l."CurrencyCode",
                                              l."CostCenterId", l."ProfitCenterId" ORDER BY l."Id") AS rn
                    FROM billing."JournalEntryLines" l
                    JOIN billing."JournalEntries" e ON e."Id" = l."JournalEntryId"
                    WHERE e."ReversalOfJournalEntryId" IS NOT NULL)
                UPDATE billing."JournalEntryLines" AS t
                SET "CompanyId" = o."CompanyId", "BranchId" = o."BranchId", "DepartmentId" = o."DepartmentId", "ProjectId" = o."ProjectId",
                    "BusinessUnitId" = o."BusinessUnitId", "EmployeeId" = o."EmployeeId", "SalesChannelId" = o."SalesChannelId",
                    "RegionId" = o."RegionId", "ContractId" = o."ContractId", "CustomDimensionId" = o."CustomDimensionId"
                FROM r JOIN o ON o."JournalEntryId" = r."ReversalOfJournalEntryId"
                    AND o."AccountId" = r."AccountId" AND o."DebitAmount" = r."CreditAmount" AND o."CreditAmount" = r."DebitAmount"
                    AND o."CurrencyCode" = r."CurrencyCode"
                    AND o."CostCenterId" IS NOT DISTINCT FROM r."CostCenterId" AND o."ProfitCenterId" IS NOT DISTINCT FROM r."ProfitCenterId"
                    AND o.rn = r.rn
                WHERE t."Id" = r."Id"
                  AND COALESCE(t."CompanyId", t."BranchId", t."DepartmentId", t."ProjectId", t."BusinessUnitId", t."EmployeeId",
                               t."SalesChannelId", t."RegionId", t."ContractId", t."CustomDimensionId") IS NULL
                  AND COALESCE(o."CompanyId", o."BranchId", o."DepartmentId", o."ProjectId", o."BusinessUnitId", o."EmployeeId",
                               o."SalesChannelId", o."RegionId", o."ContractId", o."CustomDimensionId") IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accruals_Companies_CompanyId",
                schema: "billing",
                table: "Accruals");

            migrationBuilder.DropForeignKey(
                name: "FK_BankAccounts_Companies_CompanyId",
                schema: "billing",
                table: "BankAccounts");

            migrationBuilder.DropForeignKey(
                name: "FK_CurrencyRevaluationEntries_Companies_CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPayments_Branches_BranchId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPayments_Companies_CompanyId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_FixedAssets_Companies_CompanyId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropForeignKey(
                name: "FK_JournalEntryLines_Companies_IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropForeignKey(
                name: "FK_LandedCostAllocations_Companies_CompanyId",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropForeignKey(
                name: "FK_LandedCostAllocations_JournalEntries_ReversalJournalEntryId",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropForeignKey(
                name: "FK_LandedCostCharges_PurchaseInvoices_PurchaseInvoiceId",
                schema: "billing",
                table: "LandedCostCharges");

            migrationBuilder.DropForeignKey(
                name: "FK_PettyCashFunds_Companies_CompanyId",
                schema: "billing",
                table: "PettyCashFunds");

            migrationBuilder.DropForeignKey(
                name: "FK_PrepaidSchedules_Companies_CompanyId",
                schema: "billing",
                table: "PrepaidSchedules");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_Branches_BranchId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_Companies_CompanyId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_LandedCostAllocations_LandedCostAllocation~",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Companies_CompanyId",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_RecurringJournalTemplateLines_Companies_CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Branches_BranchId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Companies_CompanyId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Companies_CompanyId",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesReturnLines_DeliveryNoteLines_DeliveryNoteLineId",
                schema: "billing",
                table: "SalesReturnLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesReturns_CustomerCreditNotes_CustomerCreditNoteId",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_Branches_BranchId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_Companies_CompanyId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_TaxTransactions_Companies_CompanyId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropTable(
                name: "BillingDataScopes",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "IntercompanyTransactions",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "ItemSalesControls",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "RecurringSalesInvoiceLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "RecurringSalesInvoiceRuns",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SalesControlApprovals",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SalesControlPolicies",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "WarehouseCompanies",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "RecurringSalesInvoices",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_TaxTransactions_CompanyId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_BranchId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_CompanyId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturns_CustomerCreditNoteId",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturnLines_SalesReturnId",
                schema: "billing",
                table: "SalesReturnLines");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_CompanyId",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_BranchId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_CompanyId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_RecurringJournalTemplateLines_CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_CompanyId",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_BranchId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_CompanyId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_LandedCostAllocationId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PrepaidSchedules_CompanyId",
                schema: "billing",
                table: "PrepaidSchedules");

            migrationBuilder.DropIndex(
                name: "IX_PettyCashFunds_CompanyId",
                schema: "billing",
                table: "PettyCashFunds");

            migrationBuilder.DropIndex(
                name: "IX_LandedCostCharges_PurchaseInvoiceId",
                schema: "billing",
                table: "LandedCostCharges");

            migrationBuilder.DropIndex(
                name: "IX_LandedCostAllocations_CompanyId",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropIndex(
                name: "IX_LandedCostAllocations_ReversalJournalEntryId",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_FixedAssets_CompanyId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropIndex(
                name: "IX_ExchangeRates_CurrencyCode_EffectiveDate_RateType",
                schema: "billing",
                table: "ExchangeRates");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_BranchId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_CompanyId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropIndex(
                name: "IX_CurrencyRevaluationEntries_AccountId_CurrencyCode_PeriodEnd~",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.DropIndex(
                name: "IX_CurrencyRevaluationEntries_CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.DropIndex(
                name: "IX_BankAccounts_CompanyId",
                schema: "billing",
                table: "BankAccounts");

            migrationBuilder.DropIndex(
                name: "IX_Accruals_CompanyId",
                schema: "billing",
                table: "Accruals");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "RealizedExchangeDifference",
                schema: "billing",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "SupplierPaymentAllocations");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "SupplierDebitNotes");

            migrationBuilder.DropColumn(
                name: "CustomerCreditNoteId",
                schema: "billing",
                table: "SalesReturns");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "BaseAmountSettled",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "CashRoundingIncrement",
                schema: "billing",
                table: "RoundingPolicies");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "RecurringJournalTemplateLines");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "BaseAmountSettled",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "LandedCostAllocationId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "PrepaidSchedules");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "PettyCashFunds");

            migrationBuilder.DropColumn(
                name: "PurchaseInvoiceId",
                schema: "billing",
                table: "LandedCostCharges");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropColumn(
                name: "ReversalJournalEntryId",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                schema: "billing",
                table: "LandedCostAllocations");

            migrationBuilder.DropColumn(
                name: "IntercompanyPartnerId",
                schema: "billing",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "FixedAssets");

            migrationBuilder.DropColumn(
                name: "RateType",
                schema: "billing",
                table: "ExchangeRates");

            migrationBuilder.DropColumn(
                name: "ReturnedQuantity",
                schema: "billing",
                table: "DeliveryNoteLines");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "CashRoundingDifference",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDate",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSource",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "RealizedExchangeDifference",
                schema: "billing",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "CustomerPaymentAllocations");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                schema: "billing",
                table: "CustomerCreditNotes");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "CurrencyRevaluationEntries");

            migrationBuilder.DropColumn(
                name: "ReportingCurrencyCode",
                schema: "billing",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "BillingSuppliers");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "BankAccounts");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                schema: "billing",
                table: "BankAccounts");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "billing",
                table: "Accruals");

            migrationBuilder.RenameColumn(
                name: "Reason",
                schema: "billing",
                table: "SalesReturns",
                newName: "Notes");

            migrationBuilder.RenameColumn(
                name: "CreditAmount",
                schema: "billing",
                table: "SalesReturns",
                newName: "TaxAmount");

            migrationBuilder.RenameColumn(
                name: "UnitCost",
                schema: "billing",
                table: "SalesReturnLines",
                newName: "TaxAmount");

            migrationBuilder.RenameColumn(
                name: "DeliveryNoteLineId",
                schema: "billing",
                table: "SalesReturnLines",
                newName: "SalesInvoiceLineId");

            migrationBuilder.RenameIndex(
                name: "IX_SalesReturnLines_DeliveryNoteLineId",
                schema: "billing",
                table: "SalesReturnLines",
                newName: "IX_SalesReturnLines_SalesInvoiceLineId");

            migrationBuilder.AlterColumn<Guid>(
                name: "WarehouseId",
                schema: "billing",
                table: "SalesReturns",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "DeliveryNoteId",
                schema: "billing",
                table: "SalesReturns",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "FiscalPeriodId",
                schema: "billing",
                table: "SalesReturns",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "JournalEntryId",
                schema: "billing",
                table: "SalesReturns",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<decimal>(
                name: "NetAmount",
                schema: "billing",
                table: "SalesReturns",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AlterColumn<Guid>(
                name: "ItemId",
                schema: "billing",
                table: "SalesReturnLines",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<decimal>(
                name: "NetAmount",
                schema: "billing",
                table: "SalesReturnLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "Restocked",
                schema: "billing",
                table: "SalesReturnLines",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "RevenueAccountId",
                schema: "billing",
                table: "SalesReturnLines",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AlterColumn<decimal>(
                name: "ExchangeRate",
                schema: "billing",
                table: "JournalEntryLines",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,8)",
                oldPrecision: 18,
                oldScale: 8);

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_FiscalPeriodId",
                schema: "billing",
                table: "SalesReturns",
                column: "FiscalPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_JournalEntryId",
                schema: "billing",
                table: "SalesReturns",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnLines_RevenueAccountId",
                schema: "billing",
                table: "SalesReturnLines",
                column: "RevenueAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnLines_SalesReturnId_LineNumber",
                schema: "billing",
                table: "SalesReturnLines",
                columns: new[] { "SalesReturnId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_CurrencyCode_EffectiveDate",
                schema: "billing",
                table: "ExchangeRates",
                columns: new[] { "CurrencyCode", "EffectiveDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurrencyRevaluationEntries_AccountId_CurrencyCode_PeriodEnd~",
                schema: "billing",
                table: "CurrencyRevaluationEntries",
                columns: new[] { "AccountId", "CurrencyCode", "PeriodEndDate" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesReturnLines_Accounts_RevenueAccountId",
                schema: "billing",
                table: "SalesReturnLines",
                column: "RevenueAccountId",
                principalSchema: "billing",
                principalTable: "Accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesReturnLines_SalesInvoiceLines_SalesInvoiceLineId",
                schema: "billing",
                table: "SalesReturnLines",
                column: "SalesInvoiceLineId",
                principalSchema: "billing",
                principalTable: "SalesInvoiceLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesReturns_FiscalPeriods_FiscalPeriodId",
                schema: "billing",
                table: "SalesReturns",
                column: "FiscalPeriodId",
                principalSchema: "billing",
                principalTable: "FiscalPeriods",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesReturns_JournalEntries_JournalEntryId",
                schema: "billing",
                table: "SalesReturns",
                column: "JournalEntryId",
                principalSchema: "billing",
                principalTable: "JournalEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
