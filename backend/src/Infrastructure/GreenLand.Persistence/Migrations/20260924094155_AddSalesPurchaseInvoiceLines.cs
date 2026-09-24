using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLand.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesPurchaseInvoiceLines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TaxAccountId",
                schema: "billing",
                table: "TaxTransactions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountTotal",
                schema: "billing",
                table: "SalesInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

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

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountTotal",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "Subtotal",
                schema: "billing",
                table: "PurchaseInvoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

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
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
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
                name: "SalesInvoiceLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesInvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    DiscountValue = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    RevenueAccountId = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_SalesInvoiceLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesInvoiceLines_Accounts_RevenueAccountId",
                        column: x => x.RevenueAccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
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

            // Every tax transaction recorded so far posted its own two-line entry, so its tax account is
            // that entry's credit line (Output) or debit line (Input) -- the same inference the tax
            // reconciliation made before the account was stored.
            migrationBuilder.Sql("""
                UPDATE billing."TaxTransactions" t
                SET "TaxAccountId" = (
                    SELECT l."AccountId" FROM billing."JournalEntryLines" l
                    WHERE l."JournalEntryId" = t."JournalEntryId"
                      AND ((t."Direction" = 'Output' AND l."CreditAmount" > 0) OR (t."Direction" = 'Input' AND l."DebitAmount" > 0))
                    LIMIT 1);
                """);

            // Existing invoices were single-amount documents: each becomes one untaxed line for its
            // amount on its own revenue/expense account, so posted ones still reconcile to their entry.
            migrationBuilder.Sql("""
                UPDATE billing."SalesInvoices" SET "Subtotal" = "Amount";
                UPDATE billing."PurchaseInvoices" SET "Subtotal" = "Amount";

                INSERT INTO billing."SalesInvoiceLines"
                    ("Id", "SalesInvoiceId", "LineNumber", "ItemId", "Description", "Quantity", "UnitPrice", "DiscountType",
                     "DiscountValue", "DiscountAmount", "NetAmount", "RevenueAccountId", "TaxCodeId", "TaxGroupId", "TaxAmount",
                     "CreatedAt", "CreatedBy", "IsDeleted", "RowVersion")
                SELECT gen_random_uuid(), i."Id", 1, NULL, COALESCE(NULLIF(LEFT(i."Description", 500), ''), 'Invoice amount'), 1, i."Amount", NULL,
                       0, 0, i."Amount", i."RevenueAccountId", NULL, NULL, 0,
                       i."CreatedAt", i."CreatedBy", i."IsDeleted", ''::bytea
                FROM billing."SalesInvoices" i;

                INSERT INTO billing."PurchaseInvoiceLines"
                    ("Id", "PurchaseInvoiceId", "LineNumber", "ItemId", "Description", "Quantity", "UnitPrice", "DiscountType",
                     "DiscountValue", "DiscountAmount", "NetAmount", "ExpenseAccountId", "TaxCodeId", "TaxGroupId", "TaxAmount",
                     "CreatedAt", "CreatedBy", "IsDeleted", "RowVersion")
                SELECT gen_random_uuid(), i."Id", 1, NULL, COALESCE(NULLIF(LEFT(i."Description", 500), ''), 'Invoice amount'), 1, i."Amount", NULL,
                       0, 0, i."Amount", i."ExpenseAccountId", NULL, NULL, 0,
                       i."CreatedAt", i."CreatedBy", i."IsDeleted", ''::bytea
                FROM billing."PurchaseInvoices" i;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_TaxTransactions_TaxAccountId",
                schema: "billing",
                table: "TaxTransactions",
                column: "TaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_TaxAccountId",
                schema: "billing",
                table: "SalesInvoices",
                column: "TaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_TaxAccountId",
                schema: "billing",
                table: "PurchaseInvoices",
                column: "TaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_ExpenseAccountId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "ExpenseAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceLines_ItemId",
                schema: "billing",
                table: "PurchaseInvoiceLines",
                column: "ItemId");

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
                name: "IX_SalesInvoiceLines_ItemId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "ItemId");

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
                name: "IX_SalesInvoiceLines_TaxCodeId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_TaxGroupId",
                schema: "billing",
                table: "SalesInvoiceLines",
                column: "TaxGroupId");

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
                name: "FK_SalesInvoices_Accounts_TaxAccountId",
                schema: "billing",
                table: "SalesInvoices",
                column: "TaxAccountId",
                principalSchema: "billing",
                principalTable: "Accounts",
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseInvoices_Accounts_TaxAccountId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Accounts_TaxAccountId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_TaxTransactions_Accounts_TaxAccountId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropTable(
                name: "PurchaseInvoiceLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SalesInvoiceLines",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_TaxTransactions_TaxAccountId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_TaxAccountId",
                schema: "billing",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseInvoices_TaxAccountId",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "TaxAccountId",
                schema: "billing",
                table: "TaxTransactions");

            migrationBuilder.DropColumn(
                name: "DiscountTotal",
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
                name: "DiscountTotal",
                schema: "billing",
                table: "PurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "Subtotal",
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
        }
    }
}
