using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDiscountEngine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ContractId",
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
                name: "DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InvoiceDiscountAmount",
                schema: "billing",
                table: "SalesInvoiceLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "InvoiceDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ItemDiscountAmount",
                schema: "billing",
                table: "SalesInvoiceLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "ItemDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LineDiscountAmount",
                schema: "billing",
                table: "SalesInvoiceLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "LineDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxableAmount",
                schema: "billing",
                table: "SalesInvoiceLines",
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

            migrationBuilder.AddColumn<Guid>(
                name: "DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InvoiceDiscountAmount",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "InvoiceDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ItemDiscountAmount",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "ItemDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LineDiscountAmount",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "LineDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxableAmount",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "CustomerGroupId",
                schema: "billing",
                table: "Customers",
                type: "uuid",
                nullable: true);

            // Every existing line was priced before the engine: its only discount was the manual one, which
            // is exactly the Line stage, and tax was always charged on the net. Without this, posting an
            // existing draft would re-price it, find the stage amounts at zero, and refuse it.
            migrationBuilder.Sql("""
                UPDATE billing."SalesInvoiceLines" SET "LineDiscountAmount" = "DiscountAmount", "TaxableAmount" = "NetAmount";
                UPDATE billing."PurchaseInvoiceLines" SET "LineDiscountAmount" = "DiscountAmount", "TaxableAmount" = "NetAmount";
                """);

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

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_ContractId",
                schema: "billing",
                table: "SalesInvoices",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices",
                column: "DiscountRuleSetId");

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
                name: "IX_SalesInvoiceLines_LineDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "LineDiscountRuleId");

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
                name: "IX_PurchaseInvoiceLines_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "DiscountRuleSetId");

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
                name: "IX_PurchaseInvoiceLines_LineDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "LineDiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_CustomerGroupId",
                schema: "billing",
                table: "Customers",
                column: "CustomerGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerGroups_Code",
                schema: "billing",
                table: "CustomerGroups",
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
                name: "FK_PurchaseInvoiceLines_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "DiscountRuleSetId",
                principalSchema: "billing",
                principalTable: "DiscountRuleSets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoiceLines_DiscountRules_InvoiceDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "InvoiceDiscountRuleId",
                principalSchema: "billing",
                principalTable: "DiscountRules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoiceLines_DiscountRules_ItemDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "ItemDiscountRuleId",
                principalSchema: "billing",
                principalTable: "DiscountRules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseInvoiceLines_DiscountRules_LineDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "LineDiscountRuleId",
                principalSchema: "billing",
                principalTable: "DiscountRules",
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
                name: "FK_SalesInvoiceLines_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "DiscountRuleSetId",
                principalSchema: "billing",
                principalTable: "DiscountRuleSets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoiceLines_DiscountRules_InvoiceDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "InvoiceDiscountRuleId",
                principalSchema: "billing",
                principalTable: "DiscountRules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoiceLines_DiscountRules_ItemDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "ItemDiscountRuleId",
                principalSchema: "billing",
                principalTable: "DiscountRules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoiceLines_DiscountRules_LineDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "LineDiscountRuleId",
                principalSchema: "billing",
                principalTable: "DiscountRules",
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
                name: "FK_SalesInvoices_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices",
                column: "DiscountRuleSetId",
                principalSchema: "billing",
                principalTable: "DiscountRuleSets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Customers_CustomerGroups_CustomerGroupId",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoiceLines_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoiceLines_DiscountRules_InvoiceDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoiceLines_DiscountRules_ItemDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoiceLines_DiscountRules_LineDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_Contracts_ContractId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoiceLines_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoiceLines_DiscountRules_InvoiceDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoiceLines_DiscountRules_ItemDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoiceLines_DiscountRules_LineDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Contracts_ContractId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_DiscountRuleSets_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropTable(
                name: "DiscountCalculationPolicies",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "DiscountRules",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "DiscountRuleSets",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "CustomerGroups",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_ContractId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoiceLines_DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoiceLines_InvoiceDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoiceLines_ItemDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoiceLines_LineDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_ContractId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoiceLines_DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoiceLines_InvoiceDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoiceLines_ItemDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoiceLines_LineDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_Customers_CustomerGroupId",
                schema: "billing",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "ContractId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "DiscountRuleSetId",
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
                name: "DiscountRuleSetId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "InvoiceDiscountAmount",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "InvoiceDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "ItemDiscountAmount",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "ItemDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "LineDiscountAmount",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "LineDiscountRuleId",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "TaxableAmount",
                schema: "billing",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "ContractId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "DiscountRuleSetId",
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
                name: "DiscountRuleSetId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "InvoiceDiscountAmount",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "InvoiceDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "ItemDiscountAmount",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "ItemDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "LineDiscountAmount",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "LineDiscountRuleId",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "TaxableAmount",
                schema: "billing",
                table: "PurchaseInvoiceLines");

            migrationBuilder.DropColumn(
                name: "CustomerGroupId",
                schema: "billing",
                table: "Customers");
        }
    }
}
