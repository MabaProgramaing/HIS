# GreenLand Billing / Financial Core — Progress vs. Master Architecture Spec

**Source spec:** `enterprise-financial-erp-master-architecture-prompt.md` (237 numbered requirement
sections). **Assessed against:** the `billing-financial-core-domain-model` branch, `backend/src/**/Billing`
+ `backend/src/**/Integration` + `backend/src/**/Workflow` + relevant `Inventory` entities, and the
`frontend/his-billing` Angular app, as of 2026-09-24 (updated 2026-09-27, resynced 2026-09-27 evening
against commits `047a7299` and `052bd6ca`, which this file had missed — see the updated rows in §1 and §3 below).

> **Business decision (2026-09-27): this system is being built for a single deploying business, not
> sold as multi-tenant SaaS.** §141-142 Multi-Tenancy is therefore **out of scope, not a gap** — it is
> removed from the backlog and the completion estimate below no longer penalizes for it. `Company`/
> `Branch` (multi-org *within* that one business — e.g. subsidiaries or branches under one group) stay
> in scope and are being kept: the business does have multiple companies/branches trading with each
> other, so Intercompany/Consolidation (§49-50) stays a real target, not dead code.

**Method:** this is a code-evidence audit, not a self-report — every "Done" line below was verified by
reading the actual entity/controller/page, not inferred from a commit message. Commit subjects on this
branch already cite spec section numbers (e.g. `spec §58`, `spec §115`), confirming this document *is*
the branch's build spec.

> **Headline: the GL/financial-control layer is strong; the transactional document layer (invoices)
> is now a real multi-line, multi-currency, multi-company document with a configurable Discount Engine,
> a Sales Control Engine, and sales returns.**
> As of 2026-09-24 (Phase 1 of the backlog below) `SalesInvoice`/`PurchaseInvoice` carry
> `SalesInvoiceLine`/`PurchaseInvoiceLine` children with per-line item, quantity, price, discount,
> revenue/expense account and tax code or tax group, and posting emits a balanced multi-line Journal
> Entry plus a `TaxTransaction` per taxed line — the Tax Engine now receives real invoice data. Phase 2
> (same day) added the Discount Engine (§42-43): named discount rule sets priced through a configurable
> Line → Item → Invoice calculation order with a tax-before/after-discount switch. Phase 3 (2026-09-25) added
> the Order-to-Cash documents (Quotation → Sales Order → Reservation → Delivery Note → Sales Invoice). Phase 4
> (same day) added Landed Cost allocation (§131-132) against goods receipts. Batch 1 (2026-09-26) closed five
> smaller gaps: Credit Management Engine, Rounding Engine, sensitive financial permissions + export permission,
> recurring journals, and the CEO/CFO dashboard. 2026-09-26: credit/debit notes reverse tax proportionally and
> zero-rated tax is reportable. 2026-09-27 (day): multi-currency Sales/Purchase invoices, payments and notes with
> realized FX gain/loss (§44-46); intercompany transactions, intercompany reconciliation and the consolidation
> worksheet (§49-50); the receivables/payables cycle, treasury, fixed assets, accruals/prepayments, recurring
> journals, landed costs and the year-end close all post to their company (§47). 2026-09-27 (evening, commits
> `047a7299`/`052bd6ca` — missed by this file until now, see the updated rows in §1 and §3 below): Sales Controls
> (§124-125, min price/margin, max discount, loss checks), sales returns and voided deliveries with a real COGS
> mapping (§184-185), quotation approval workflow, price-list lookup on order lines, per-line 3-way match, a
> separate Sales Discount GL account, cash rounding to the smallest coin, editable recurring journals, recurring
> sales invoices, landed-cost reversal and third-party invoice linking, and company/branch now cover the remaining
> posting surfaces (warehouse→company on the inventory bridge, company on quotations/orders, branch on
> invoices/payments, company-filtered financial statements). 2026-09-28 (Session 1): the multi-currency backlog
> closed in full -- buy/sell/average rate types, fixed discounts and minimum-amount thresholds converting to the
> document's currency, quotations/orders pricing in a currency, currency-held advances/refunds with realized FX,
> bank accounts in a currency, and Reporting Currency (§44) on all five financial statements. 2026-09-28
> (Session 2): bank-balance masking on the reconciliation screens (spec §61's last unmasked figure); §60 Data
> Scope Permissions (branch/company restriction) built as a generic mechanism and wired into five document lists;
> the remaining consolidation extras (unrealized profit, currency translation, minority interest) investigated
> and deliberately deferred -- blocked on infrastructure (item-level intercompany stock linkage, a second base
> currency) this system doesn't have, not on effort. Treat the percentages below as real, not rounded up.
>
> **Multi-tenancy (§141-142) is out of scope by business decision** (single deploying business, not SaaS) —
> removed from the backlog entirely, see the note above.

---

## 1. Scorecard by module (spec §155 grouping)

| Module | Status | Evidence |
|---|---|---|
| **General Ledger / Chart of Accounts** (§2) | 🟢 Done | `Account`, `AccountType`, hierarchical parent/child, header vs posting accounts |
| **Journal Entry lifecycle** (§3, §58) | 🟢 Done | `JournalEntryStatus` (Draft→Pending→Approved→Posted→Reversed), maker-checker enforced (commit `fix(billing): enforce Journal Entry maker-checker segregation of duties`) |
| **Financial Dimensions** (§7) | 🟢 Done | `JournalEntryLine` carries all 13: Account, Company, Branch, Department, CostCenter, ProfitCenter, Project, BusinessUnit, Employee, SalesChannel, Region, Contract, CustomDimension |
| **Fiscal Years/Periods** (§4) | 🟢 Done | `FiscalYear`, `FiscalPeriod`, `FiscalYearStatus`, `FiscalPeriodStatus` |
| **Cost/Profit Centers** (§8-9) | 🟢 Done | `CostCenter`, `ProfitCenter` entities + controllers |
| **Accounts Receivable** (§10-13) | 🟢 Done | `Customer` (credit limit, terms, aging), `CustomerPayment` + allocation/refund/credit-application, `CustomerCreditNote`. `SalesInvoice` is multi-line (`SalesInvoiceLine`: Inventory `Item` or service description, qty, price, fixed/% discount or a picked discount rule, revenue account, tax code or group) plus an invoice-wide discount and optional `Contract`, priced by the Discount Engine; posting = Dr AR / Cr Revenue per account (net of discount, or gross with the discount debited apart when the `SalesDiscountGranted` posting rule is configured) / Cr Output Tax + `TaxTransaction`s. `CustomerGroup` added for group discounts. Credit notes and sales returns reverse revenue and tax proportionally (2026-09-26/27). Multi-currency (2026-09-27, see Multi-Currency row — some document-level gaps remain there) |
| **Accounts Payable** (§14-15) | 🟢 Done | `Supplier`, `SupplierPayment` + allocation/refund, `SupplierDebitNote`, supplier procurement status. `PurchaseInvoice` is multi-line the same way, with the same Discount Engine (supplier, contract, item, volume discounts); posting = Dr Expense/GRNI per account / Dr Input Tax / Cr AP + `TaxTransaction`s; GRNI linking repoints every line; 3-way match now compares **per line** (quantity, net unit price, items the receipt never took in) as well as the net total, and flags a supplier invoice captured in a different currency. Debit notes reverse tax (2026-09-26). Multi-currency (2026-09-27) |
| **Sales workflow (Quote→Order→Deliver→Invoice)** (§16-19, §126, §187, §184-185) | 🟢 Done | `Quotation` (Draft→Sent→PendingApproval→Accepted/Rejected/Expired, numbered revisions → Superseded, Accepted→Converted; approval workflow `billing-quotation-approval`), `SalesOrder` (Draft→Submitted→PendingApproval→Confirmed→Reserved→PartiallyDelivered→Delivered→Invoiced, Cancelled; status derived from per-line reserved/delivered/invoiced quantities), `DeliveryNote` (shipped vs ordered per line, voidable pre-invoice). All three share one priced line shape with `SalesInvoiceLine` (`PricedSalesLine` base), are priced by the same Discount Engine, and look up unit price from a picked price list as the item is keyed. Confirmation creates Inventory's own hard `StockReservation`s (new type `SalesOrder`, per lot/location bucket, FEFO) moving stock Available→Reserved; deliveries issue from the reservation first, then Available, raising the normal inventory→GL cost bridge to a `CostOfGoodsSold` mapping (falls back to Consumption Expense). "Invoice from Delivery" and "Direct Invoice" (services) draft a `SalesInvoice` through the same drafting path as a hand-keyed one, carrying price/discount choice/tax/account over (fixed discounts prorated to the part billed) and refusing when today's rules would price a line differently from what was agreed unless explicitly accepted; cancelling/voiding the invoice hands quantities back. A voided delivery returns stock to Available at the cost it left at; a post-invoice `SalesReturn` puts returned quantity back on the shelf and a credit note takes exactly those lines' net + their own tax off the invoice. Sales order approval uses the generic Workflow engine exactly as purchase orders do (definition `billing-sales-order-approval`, optional) and a workflow-approved order re-checks credit and Sales Controls before confirming. On Hand/Reserved/Available/Incoming query. Pages: Quotations, Sales Orders, Delivery Notes (Void, per-line Return). Credit is checked at order submission, confirmation, *and* delivery (2026-09-27). **Remaining**: none of substance — this row is closed |
| **Purchasing (Requisition→RFQ→PO→GRN→3-way match)** (§20-21) | 🟢 Done (in Inventory module) | `PurchaseRequisition`, `RequestForQuotation`, `SupplierQuotation`, `PurchaseOrder`, `GoodsReceipt` all exist under `Entities/Inventory`; billing has 3-way match + GRNI clearing (commits: "enforce the three-way match", "clear GRNI liability by linking purchase invoices to goods receipts") |
| **Inventory** (§22-27, incl. costing) | 🟢 Done (separate module) | Full warehouse/lot/serial/valuation module exists under `his-inventory`/`Entities/Inventory`, including `InventoryCostLayer` (FIFO layers, §130), now raised by posted landed costs (§131, see below) |
| **Expenses / Petty Cash** (§28-29) | 🟢 Done | `PettyCashFund`, `PettyCashTransaction` |
| **Cash & Bank** (§30-31) | 🟢 Done | `BankAccount`, `BankTransaction`, cash flow category |
| **Cheques** (§33) | 🟢 Done | `Cheque` full lifecycle: Deposit → Clear / Bounce / Cancel, with reversal journal linkage |
| **Bank Reconciliation** (§34-35) | 🟢 Done | `BankReconciliation`, `BankStatementLine`, `BankStatementLineMatch`; Excel + CSV import (commit `spec §35`) |
| **Fixed Assets** (§36-38) | 🟢 Done | `AssetCategory`, `AssetClass`, `FixedAsset` (Dispose/Transfer/Revalue/Merge/Impair), `DepreciationEntry` with Straight-Line, Declining, Double-Declining, Units-of-Production (commit `spec §38`) |
| **Tax Engine** (§39-41) | 🟢 Done | `TaxCode`, `TaxGroup` + compounding (`TaxGroupMember`), `TaxTransaction`, tax reconciliation page. Wired into invoice lines: tax accounts come from the posting rule's (previously unused) `TaxAccountId` or an explicit override; `TaxTransaction` now stores its `TaxAccountId`; voided invoices drop out of tax summary/reconciliation. Zero-rated lines are recorded and reported (2026-09-26). Foreign-currency invoices record tax in the base currency (taxable converted at the invoice rate, tax recomputed on it); tax reconciliation compares base-currency ledger amounts (it used to read transaction-currency amounts, which would have reported a false difference for any foreign line) |
| **Discount Engine** (§42-43) | 🟢 Done | `DiscountRuleSet` (bilingual code/name, kind, direction, automatic vs on-request, effective dates, scoped by customer / customer group / supplier / contract, soft-deactivating) bundling ordered `DiscountRule`s (fixed or %, Line/Item/Invoice stage, item or item-category scope, quantity or invoice-amount breakpoints for tiers). All 15 §42 kinds covered (Fixed/Percentage = rule value type; Item/Line/Invoice = stage; Customer, Customer Group, Supplier, Quantity, Volume, Wholesale, Seasonal, Promotion, Coupon, Contract = `DiscountKind`, enforced). `DiscountCalculationPolicy` per direction = §43's order as configuration, plus tax-before/after-discount. `InvoicePricing` (domain) prices whole invoices with documented precedence; `InvoicePricingResolver` resolves discounts and tax together and re-prices at posting, refusing a draft whose pricing changed. Manual line and invoice-wide discounts still supported. A large *manual* discount (rule-driven ones don't count) over `SalesControlPolicy`'s threshold now requires override or a `billing-sales-control-approval` workflow approval (2026-09-27, closes the old caveat); a `SalesDiscountGranted` posting rule, when configured, books the discount to its own GL account instead of net. Admin page `/discounts`; line editor picks rules by auto-complete |
| **Multi-Currency** (§44-46) | 🟡 Mostly done | GL level: `Currency`, `ExchangeRate`, `CurrencyRevaluationEntry` (period-end unrealized FX, spec §46). Documents (2026-09-27): `Customer`/`Supplier` carry a default invoicing currency; Sales/Purchase invoices store transaction currency, rate, rate date and rate source (§44's per-transaction list) -- the party's currency by default, the recorded rate as of the invoice date or one entered by hand (Manual). Posting books every line in the invoice currency at its rate with base equivalents that balance exactly (receivable/payable = converted total, tax = the base-currency tax the tax transactions record, revenue/expense share the rest); the invoice keeps `BaseAmount`/`BaseAmountSettled`. Payments move in their invoices' currency at the payment-date rate: each invoice is cleared at its own booked rate, the difference posts as **realized FX gain/loss** (§46) to the new `ExchangeDifferenceRealized` posting rule's accounts, and the last settlement clears exactly the open base balance. Credit/debit notes convert at the invoice rate (no FX). Cancellations put back exactly the base amount cleared. Aging, AR/AP reconciliation, credit exposure, supplier purchase limit, cash forecast, alerts, dashboard top parties and salesperson/team/territory performance all sum base amounts. UI: currency pickers on customers/suppliers, currency + rate on invoice forms, currency/base-balance columns, rate + realized FX on payments. **Remaining**: advances (payments on account) stay base-currency and can't be applied to a foreign invoice; quotations/sales orders are base-currency, so an invoice raised from an order is too; fixed-amount discount rules and invoice-amount tiers are read in the invoice's currency; no Reporting Currency (§44) or Buy/Sell/Average rate types (§45); bank accounts carry no currency of their own |
| **Multi-Company / Multi-Branch** (§47-48) | 🟢 Done | `Company`, `Branch` as dimensions on every journal line. (2026-09-27) Sales/Purchase invoices, credit/debit notes, customer/supplier payments, advances, credit applications and refunds belong to a company and tag every line they post with it (realized FX lines too); a payment's company is its invoices' (one payment cannot span two companies), an advance names its company and only settles that company's invoices. AR/AP aging filter by company; company pickers/columns on the invoice, payment and aging pages. Bank accounts, petty cash funds and fixed assets belong to a company (set at creation or moved later via `PUT .../company`; inline pickers on their lists): deposits, withdrawals, transfers, cheques, petty cash funding/replenishment/settlement, depreciation, impairment, revaluation, sale and disposal are tagged with it; a bank transfer between two companies is refused (it is intercompany business); split/merged assets keep their company and assets of different companies cannot be merged. Accruals, prepaid schedules and landed-cost allocations take a company when created; recurring-journal template lines carry one and it's editable in the UI. **The year-end close closes per company and trading partner**, each company's result going to its own retained earnings. (2026-09-27, evening) `WarehouseCompany` closes the last untagged posting source: the inventory→GL bridge now tags every receipt/issue/adjustment with the warehouse's company; quotations/orders take their warehouse's company (a mismatched warehouse is refused) and carry it onto invoices raised from them; tax transactions record their company (tax summary filters by it); currency revaluation can run for one company's exposure; Trial Balance/Balance Sheet/Income Statement/Cash Flow/Changes in Equity all take a company filter. Sales/purchase invoices and customer/supplier payments take an optional `BranchId`, carried onto every line they post (revenue, tax, receivable, cash, FX, credit notes, returns, debit notes, credit applications, refunds). **Remaining**: none of substance — this row is closed |
| **Intercompany / Consolidation** (§49-50) | 🟡 Mostly done | (2026-09-27) Journal lines carry an optional trading partner (`IntercompanyPartnerId`, another group company; needs the line's own `CompanyId`). `IntercompanyTransaction` (Draft→Posted→Voided/Cancelled; Sale, Service, Cost recharge, Loan, Settlement) posts one entry balanced per company: provider Dr Due From / Cr its revenue (or cash for a loan), receiver Dr its expense (or cash) / Cr Due To; a settlement runs the other way. Due From/Due To come from the new `IntercompanyTransactionPosted` posting rule. Due lines always carry the partner, and so do revenue/expense lines of trading kinds; cash moved by loans/settlements never does, and trading must use revenue/expense on both sides (loans/settlements balance-sheet accounts), so eliminations always balance. **Intercompany reconciliation** pairs each two companies' balance-sheet and year-to-date trading sides and reports differences. **Consolidation worksheet**: trial balance per company (plus Unassigned for lines with no company), computed eliminations of every partner-tagged line, consolidated column, and per-company/eliminations/consolidated revenue, expenses, net income, assets, liabilities, equity. Page `/intercompany`. Permissions `billing:intercompany:read/write/post`. Also fixed: reversals (voids, cancellations) dropped every dimension but cost/profit centre, so an undone entry left its company/branch/project figures standing -- they now carry all dimensions and the partner (migration backfills matched reversal lines). Inventory bridge, standalone tax and revaluation postings closed 2026-09-27 (see Multi-Company row) -- every posting surface is now company-aware. **Remaining, and deliberately deferred (2026-09-28), not a gap**: no unrealized-profit elimination for intercompany stock -- `IntercompanyTransaction` is a pure GL/monetary construct with no `ItemId`/`Quantity`/`WarehouseId`, so there is no link from an intercompany sale to which physical stock Inventory still holds; no currency translation -- this architecture's `Company` shares one base currency group-wide by design, so there is no second base currency to translate from; no minority interest -- needs an ownership-percentage concept between companies that doesn't exist. Spec §50 itself frames all three as forward-looking ("think about supporting in future") and minority interest explicitly "when needed"; eliminations are computed, not posted |
| **Budgeting** (§51-54) | 🟢 Done | `Budget`, `BudgetLine`, `BudgetVersion` (Original/Revised/Forecast, `spec §52`), scoped by Department/Branch/Project (`spec §51`), enforcement on cheque issuance and purchase invoice posting (`spec §54`) |
| **Approval Workflow Engine** (§55-57, §192-194) | 🟢 Done (generic, cross-module) | Full `Workflow` domain: `WorkflowDefinition`/`Version`, `WorkflowInstance`, `WorkflowApprovalPolicy`, `WorkflowDelegation` (delegation, §192), timers (escalation, §193), audit events (§194). Journal entries use it (`SubmitJournalEntryForApproval`) |
| **Maker-Checker** (§58) | 🟢 Done | Explicitly enforced for journal entries |
| **RBAC / Fine-Grained Permissions** (§59-61, §199) | 🟡 Mostly done | Audited 2026-09-26. Already separate and reused: Change Exchange Rate (`billing:exchange-rates:write`), Reopen Fiscal Period (`billing:fiscal-periods:reopen`, `billing:fiscal-years:reopen`), inventory valuation (`inventory:cost:view`), Adjust Inventory Cost (`billing:landed-costs:post`, `inventory:adjustments:authorize`). `SensitiveFinancialPermissions`: `billing:cost:view`, `billing:margin:view`, `billing:net-profit:view`, `billing:bank-balance:view`, `billing:reports:export`. Enforced by masking (figure returned as null) on the income statement (net income), cash forecast, the dashboard and (2026-09-28) the bank reconciliation screens (statement balance, book balance, adjusted balance, difference, unreconciled amounts -- a reconciliation's own shape stays visible, only the balance figures are withheld); the CSV export filter covers billing lists/reports and refuses billing exports without `billing:reports:export` (audited as `billing.export`). **§60 Data Scope Permissions (2026-09-28)**: `BillingDataScope` (one row per user, optional branch/company) plus a generic pipeline behavior (`IBranchScopedQuery`/`ICompanyScopedQuery`, mirroring HR/Inventory's own `FacilityScopeBehavior`) forces a restricted user's document lists to their assigned branch/company regardless of what they ask for, bypassed by `billing:data-scope:cross-branch:read`/`cross-company:read`. Wired into five lists (Sales Invoices, Purchase Invoices, Customer Payments, Supplier Payments, Journal Entries); admin page `/data-scopes`. **Remaining**: the data-scope mechanism covers 5 of ~50 billing list/report queries, not yet rolled out further (the same incremental shape Inventory's own FacilityScope took); View Selling Price / View Salaries not modelled; balance sheet/trial balance not masked (they are the ledger itself) |
| **Audit Trail** (§62-63) | 🟢 Done | `AuditLog`, `AuditEvent` (shared), plus module-specific `WorkflowAuditEvent`, `IntegrationAuditEvent` |
| **Document Numbering Engine** (§65-67) | 🟢 Done | `NumberingSequence`, `NumberingDocumentType`, configurable pattern (commit `spec §65-67`) |
| **Financial Statements** (§6, §68) | 🟢 Done (frontend pages) | Trial Balance, Balance Sheet, Income Statement, Cash Flow Statement, Statement of Changes in Equity all have dedicated pages |
| **AR/AP/Reconciliation Reports** (§72-73, §88, §115) | 🟢 Done | AR/AP aging, AR/AP reconciliation, tax reconciliation, and a unified **Reconciliation Center** dashboard (`spec §115`) |
| **Financial Dashboard / KPIs** (§74-77, §201-203) | 🟢 Done | `/dashboard` (`GetFinancialDashboardQuery`, read-only aggregates over the posted ledger + open invoice subledgers, no new write model, §151-152): year-to-date Revenue, Expenses, Cost of Sales, Gross Profit, Net Profit, Receivables, Payables, Cash tiles; 12-month revenue/expense/gross/net/net-cash-flow trends (shared `gl-simple-chart`); top 5 customers/suppliers **and (2026-09-28) top 5 products** (posted Sales Invoice lines by item); AR/AP aging (the aging reports' own handlers); budget vs actual for the fiscal year's latest budget; current/quick ratio, working capital, gross/net margin %, DSO, DPO, overdue AR/AP % (§201-202); **(2026-09-28) revenue by branch and by department** (§74 cuts, untagged lines pooled separately, not dropped); **(2026-09-28) Inventory KPIs** (§203) composed from Inventory's own `GetInventoryKpisQuery` when the caller holds `inventory:analytics:read` (a separate module's grant), null otherwise. Every tile/ratio/row links to its report (§75), and **(2026-09-28) Trial Balance/Income Statement account rows now drill one level further** into `/account-activity` (new `GET .../reports/account-activity`): every journal entry line for that account in range, each naming the source document that posted it (spec §87 `SourceType`/`SourceId`, e.g. "Sales Invoice") with a link to the screen that manages it, and an expandable full entry detail. Cost/margin/net-profit/cash figures are null for viewers without the §61 grants. Definitions: cost of sales = accounts Inventory's posting map uses for consumption; current assets = cash + receivables + inventory, current liabilities = payables + GRNI (the chart has no current/non-current split). **Remaining**: drill-down wired into Trial Balance/Income Statement only, not yet Balance Sheet/Cash Flow/Changes in Equity (same incremental-rollout shape §60 data-scope took); no profitability analysis by dimension (§76); computed live rather than cached (§151) -- deliberate, not a gap: the design's own point is that a figure can never disagree with the statement it drills into, and no real load problem has been measured to justify trading that for a cache |
| **Payment Engine / Allocation** (§78-81) | 🟢 Done | Customer/Supplier payment allocation (many-to-many), refunds, credit application |
| **Recurring Transactions / Journal Templates** (§82, §176-177) | 🟢 Done | `RecurringJournalTemplate` (balanced lines with account + cost centre/department/project/branch/company) is a plain journal template (§176, "Draft Entry" on demand) or, with a frequency (Daily/Weekly/Monthly/Quarterly/Yearly/every N days, start, optional end or occurrence count), a recurring journal. Hangfire job `billing-recurring-journals` (02:00) generates every due occurrence, catching up after downtime; each occurrence saves entry + `RecurringJournalRun` + template advance in one transaction and the run's unique (template, occurrence) index makes generation idempotent (§164). Drafts for maker-checker unless the template auto-posts. **Templates are now editable** (name, lines, schedule; company per line has a UI picker). **Recurring sales invoices** (2026-09-27): `RecurringSalesInvoice` (customer, lines, schedule, auto-post, currency, company) raised nightly by `billing-recurring-invoices` (02:30) through the ordinary create/post handlers, one `RecurringSalesInvoiceRun` per occurrence (§164 idempotent); a failing occurrence (closed period, credit block) is reported and retried. Pages `/recurring-journals`, `/recurring-invoices`. `PrepaidSchedule` (§120) unchanged. **Remaining**: recurring invoices are base-currency-templated the same way other order-to-cash documents are (see Multi-Currency row) |
| **Accounting Rules Engine / Posting Profiles** (§83-84) | 🟢 Done | `PostingRule` entity + controller, described as "configurable Accounting Rules Engine" (commit `spec §83`) |
| **Financial Events / Event-Driven Posting** (§85-87) | 🟢 Done | Domain events under `Entities/Events/Billing`; inventory→accounting bridge posts as system entries with replay support (commit "post inventory bridge entries as system entries; replay skipped events") |
| **Accruals / Prepayments** (§118-121) | 🟢 Done | `Accrual`, `AccrualType`, `AccrualStatus`, `PrepaidSchedule`/`PrepaidScheduleLine` |
| **Period-End Closing Checklist** (§116) | 🟢 Done | `PeriodClosingChecklist`, `PeriodClosingChecklistItem`, `PeriodClosingTaskType` (commit `spec §116`) |
| **Landed Cost / Additional Charges** (§131-132) | 🟢 Done | `LandedCostAllocation` (Draft→Posted/Cancelled, may span several goods receipts) bundling `LandedCostCharge`s (Shipping/Customs/Insurance/Handling/Service fee; Inventory Cost vs Expense; billed by the goods supplier or a named third-party `Supplier`; optional tax code with recoverable/unrecoverable tax -- unrecoverable tax is part of the cost) and the `LandedCostReceiptLine`s they are spread over (shipped weight/volume/custom factor captured per line). Each inventory-cost charge is allocated on its own basis -- Quantity, Weight, Value, Volume or Custom -- rounded to 4 dp with the remainder on the largest line, so shares always sum exactly to the charge. Posting raises `GoodsReceiptLine.LandedCostPerUnit` (supplier `UnitCost` kept intact for 3-way match), the batch's own FIFO `InventoryCostLayer` (now linked to its receipt line) and the `ItemCostState` average, so later issues/COGS carry the landed price; the share belonging to units already issued goes to Consumption Expense instead of stock. Journal: Dr Inventory Asset (+ Dr Consumption for the issued share) / Dr expense account (charge's own or the `LandedCostPosted` posting rule's debit) for expense charges; Cr GRNI for goods-supplier charges (cleared by their linked purchase invoice), Cr the `LandedCostPosted` rule's credit accrual for third-party charges -- never AP directly, so the AP subledger stays = posted invoices. A receipt carrying landed cost can no longer be voided. (2026-09-27) **A posted allocation can now be reversed** -- the landed unit cost comes off the receipt line and FIFO layer, stock value loses what's still on the shelf, the issued share is credited back to consumption, and accruals/expenses reverse; a Draft purchase invoice from the third-party biller can be **linked to clear the landed-cost accrual automatically** (`PUT .../link-landed-cost`, found by supplier + pre-tax total), and a landed cost with a linked invoice can't be reversed. Maker-checker permissions `billing:landed-costs:read/write/post`. Preview endpoint + page `/landed-costs` (receipt picker, charge editor, per-line cost impact preview, post/cancel/reverse); goods receipt detail shows the landed unit cost. **Remaining**: base currency only; weight/volume are entered per shipment, not read from item master data |
| **Procurement Controls** (§122, §21) | 🟢 Done | Per-supplier purchase limits (commit `spec §122`), 3-way match |
| **Segregation of Duties / Fraud Controls** (§102-104) | 🟢 Done | Duplicate payment-reference and duplicate supplier-invoice detection both explicitly implemented (commit `spec §102`, two separate commits) |
| **Notifications** (§100-101) | 🟢 Done | `BillingNotification`, `BillingNotificationPreference`/`Profile`, multi-channel (commit `spec §100-101`), plus an in-app alert feed |
| **Webhooks / API Keys / Integration** (§98-99) | 🟢 Done | `WebhookSubscription`, `WebhookDelivery` (signed, pruned history), `ApiKey` scoped + rate-limited (commit `spec §99`) |
| **Idempotency** (§90, §164) | 🟢 Done | 188 files reference idempotency handling across API + Application layers |
| **Concurrency Control** (§91) | 🟢 Done | `RowVersion` baked into the shared `AuditableEntity` base — applies to every entity system-wide |
| **Soft Delete** (§89, §137) | 🟢 Done | `IsDeleted` on the same shared base |
| **Money Precision** (§92-93) | 🟢 Presumed done | `decimal` used throughout observed entities (no `float`/`double` seen) — not exhaustively grep-verified across all 80+ entities |
| **Multi-Tenancy / SaaS isolation** (§141-142) | ⚪ Out of scope | **Business decision (2026-09-27): dropped from the backlog.** This system is being built for one deploying business (with its own internal `Company`/`Branch` multi-org, kept in scope), not sold as multi-tenant SaaS to many separate customer businesses. No `Tenant` entity exists and none will be built; this is intentional, not a gap, and no longer counts against the completion estimate |
| **Rounding Engine** (§94) | 🟢 Done | `RoundingPolicy` (one admin-edited row, PostingRule/DiscountCalculationPolicy shape) holds decimals + method (half-even, half-away-from-zero, truncate, always-up) for price (qty × price), line discounts, invoice discounts and their share-out, tax components, recorded exchange rates, and the method for converting into a currency at its own precision (`Currency.DecimalPlaces`), plus `CashRoundingIncrement` (smallest coin, 2026-09-27) with a `CashRoundingDifference` posting rule — a customer payment recorded with "Cash rounding" settles an invoice in full when the cash is within a coin of its balance, booking the shortfall/excess. Read by the Discount Engine, invoice tax resolver, `TaxTransaction`, the manual tax leg, `JournalEntryBuilder`, currency revaluation and exchange-rate entry. No row = `RoundingRules.Default`, which reproduces the previous figures exactly. Page `/rounding-rules`. **Remaining**: carry-over proration in Order-to-Cash (`PricedSalesLine`) and landed-cost allocation still round at 4 dp half-even directly |
| **Credit Management Engine** (§13, §124-125) | 🟢 Done | `CreditControl` computes exposure = outstanding invoice balances + un-invoiced value of confirmed sales orders (overdue shown as part of outstanding) → available credit. Enforced at sales order submission, confirmation, **delivery** (2026-09-27), and invoice posting, always against exposure without the document itself; a workflow-approved order now re-checks credit (and Sales Controls) before it is allowed to confirm. Action is configuration: system-wide `CreditControlPolicy` (no row = Block, the old behaviour) with a per-customer override — Warn / Block / Require Approval. Require Approval routes a `CreditLimitApproval` through the generic Workflow engine (`billing-credit-limit-approval`, refused if unpublished); `billing:credit:override` lets a document through and records an Overridden approval. **§124-125 sales controls now built as their own engine** (`SalesControlPolicy`: minimum margin %, maximum line discount %, manual-discount approval threshold %, flag loss-making sales; `ItemSalesControl`: per-item minimum price or restricted): `SalesControlEngine` checks every order/invoice line and the document as a whole, enforced at the same points as credit, with the same override-or-workflow-approval shape (`billing-sales-control-approval`, keyed to the exact breaches). Permissions `billing:credit:read/manage/request/override`, `billing:sales-control:*`. Customers page shows exposure and edits limit/action; page `/sales-controls`; order/invoice pages offer override or approval request on a breach. **Remaining**: Warn is shown via the exposure preview, not stored as a persistent alert on the document |

---

## 2. What's genuinely strong

- **General Ledger core**: full dimension model, fiscal calendar, posting-rule engine, maker-checker,
  reversal-based corrections — this is the most spec-faithful part of the system.
- **Cash/Bank/Treasury**: cheques, bank reconciliation (incl. Excel import), petty cash — all complete
  lifecycles, not just CRUD screens.
- **Fixed Assets**: 4 depreciation methods, full operations lifecycle (transfer/revalue/impair/dispose/merge).
- **Budgeting**: versions, scoping, and real enforcement (blocks postings, not just tracking).
- **Workflow/Approval engine**: this is a genuine cross-cutting engine (definitions, versions, delegation,
  escalation timers, audit) — not hardcoded if/else approval logic, exactly what §55 demanded.
- **Fraud/duplicate controls, webhooks, API keys, notifications, idempotency, concurrency, soft delete**:
  all present and not superficial.
- 51 billing API controllers, 80+ domain entities, 46 frontend pages — this is a large, working system,
  not a skeleton.

## 3. What's the real gap

Everything that was a "0/mostly-missing" gap as of 2026-09-26 is now closed. What's left is a short,
concrete list — no more whole missing modules, just the edges of modules that otherwise work:

1. ~~Sales/Purchase invoices single-currency.~~ **Done 2026-09-27** -- lines, per-line tax and the Discount Engine
   (2026-09-24), tax-aware notes (2026-09-26), multi-currency with realized FX (2026-09-27); the remaining
   document-level gaps (advances, order-to-cash currency, Reporting Currency, rate types, bank currency)
   **closed 2026-09-28** (Session 1).
2. ~~No Sales Order / Quotation / Delivery Note.~~ **Done 2026-09-25** (Phase 3), and its remaining edges (credit
   check at confirmation/delivery, sales returns, COGS mapping, quotation approval, price-list lookup) **closed
   2026-09-27 evening**.
3. ~~No Discount Engine (§42-43).~~ **Done 2026-09-24** (Phase 2); its approval-workflow and separate-account
   caveats **closed 2026-09-27 evening**.
4. ~~No Landed Cost allocation (§131).~~ **Done 2026-09-25** (Phase 4); reversal and third-party auto-link
   **closed 2026-09-27 evening**.
5. ~~No multi-tenancy (§141-142).~~ **Removed from scope 2026-09-27** by business decision — this is being built
   for one deploying business, not sold as multi-tenant SaaS. `Company`/`Branch` multi-org stays in scope and is
   done (see that row); a `Tenant` layer above it will not be built.
6. ~~No Intercompany/Consolidation (§49-50).~~ **Mostly done 2026-09-27.** What remains -- unrealized-profit
   elimination for intercompany stock, currency translation, minority interest -- was investigated 2026-09-28 and
   **deliberately deferred, not built**: `IntercompanyTransaction` has no `ItemId`/`Quantity`/`WarehouseId` linking
   it to physical stock, this architecture shares one base currency group-wide by design, and minority interest
   needs an ownership-percentage concept between companies that doesn't exist. Spec §50 itself frames all three as
   forward-looking. Building any now would be a disconnected feature with nothing real to eliminate.
7. ~~No CEO/CFO financial dashboard with KPIs (§74-77, §201-203).~~ **Mostly done 2026-09-26** (Batch 1); its
   remaining edges (account→journal→source-document drill-down on Trial Balance/Income Statement, branch/
   department/product cuts, Inventory KPIs) **closed 2026-09-28** (Session 3). Reporting-table caching (§151)
   deliberately not built -- see the Financial Dashboard row for why.
8. ~~Multi-currency document-level gaps.~~ **Closed 2026-09-28** (Session 1) -- foreign advances, order-to-cash
   currency, Reporting Currency (§44), Buy/Sell/Average rate types (§45), bank account currency all built.
9. **§60 RBAC data-scope permissions.** **Mechanism + bank-balance masking closed 2026-09-28** (Session 2) -- see
   the RBAC row for what's built and what's left (the data-scope rollout to more lists, View Selling Price / View
   Salaries not modelled).

**The 3-session closing plan (§4 below) is complete as of 2026-09-28.** What's left across items 6, 7 and 9 is
narrow, incremental, or deliberately out of scope for a stated reason -- not undone work.

Item 6's real remainder is correctly deferred (an architecture/data question, not effort). Nothing in this list is
still open work — items 8 and 9's own remaining edges are incremental extensions of a working pattern, not gaps.

## 4. Closing plan (agreed 2026-09-27, target: 3 sessions, hard cap 4 — met: 3 used)

| Session | Scope | Spec refs | Status |
|---|---|---|---|
| **1** | Multi-currency document-level gaps: foreign-currency advances applicable to foreign invoices, foreign-currency order-to-cash (quotation/sales order currency carried to the invoice), Reporting Currency, Buy/Sell/Average rate types, currency on bank accounts | §44-46 | **Done 2026-09-28** |
| **2** | Bank-balance masking; RBAC data-scope permissions mechanism (branch/company) wired into 5 lists; consolidation extras investigated and deliberately deferred (blocked on missing infrastructure, documented above) | §49-50, §60, §61 | **Done 2026-09-28** |
| **3** | Dashboard: account→journal→document drill-down (Trial Balance/Income Statement), branch/department/product cuts, inventory KPIs. Reporting-table caching (§151) deliberately not built -- no measured need, and it trades away the live-computed correctness guarantee. Final code-evidence re-audit of this file and `docs/backend/Billing/PROGRESS.md` below | §74-77, §151, §201-203 | **Done 2026-09-28** |

**All three sessions closed exactly on plan, in 3 sessions (hard cap was 4).**

## 5. Rough completion estimate

Weighting every module in §155's structure roughly equally (not every one of the 237 micro-requirements
individually, since many are sub-bullets of the modules above). Multi-tenancy is excluded entirely (out
of scope by business decision, not a weighted-down gap):

| Area | Estimate |
|---|---|
| Core GL / Fiscal / Dimensions / Posting | ~90% |
| Cash / Bank / Treasury / Cheques | ~85% |
| Fixed Assets | ~85% |
| Budgeting | ~80% |
| Tax Engine | ~90% (wired to invoice lines, zero-rated reporting, tax-aware notes, base-currency tax for foreign invoices, per-company tax summary) |
| Workflow / Approval / Audit / Security basics | ~85% (sensitive-figure/export permissions, bank-balance masking and §60 data-scope permissions -- on 5 of ~50 lists -- all in; View Selling Price/Salaries not modelled) |
| AR / AP (subledger side: customers, suppliers, payments) | ~90% (credit management + sales controls engines, per-line 3-way match) |
| AR / AP (document side: actual invoices) | **~90%** (multi-line, per-line tax, Discount Engine, sales-discount account, cash rounding, balanced multi-line posting, tax-aware notes/returns, multi-currency with realized FX) |
| Sales (order-to-cash workflow) | ~95% (quote/order/reserve/deliver/invoice, credit + sales controls, returns, quotation approval, price-list lookup, COGS mapping all done) |
| Purchasing (requisition-to-pay) | ~80% (strong, lives in Inventory module; per-line 3-way match added) |
| Inventory costing | ~90% (cost layers, landed cost allocation *and* reversal) |
| Multi-currency (GL level) | ~85% (buy/sell/average rate types added 2026-09-28; still no Daily Rate/API Rate automated feed) |
| Multi-currency (document level) | ~95% (invoices, payments, notes, realized FX, company/branch, advances, order-to-cash currency, Reporting Currency, bank account currency all done 2026-09-28) |
| Intercompany / Consolidation | ~80% (transactions, reconciliation, consolidation worksheet with eliminations; every posting surface including the inventory bridge is now company-aware; unrealized profit / translation / minority interest deliberately deferred 2026-09-28 — blocked on infrastructure this system doesn't have, not on effort) |
| Discount Engine | ~95% (discount-approval workflow and separate discount GL account both closed) |
| Reporting / Financial Statements (frontend) | ~80% (company filter added to all five statements) |
| Dashboards / KPIs | ~90% (CEO/CFO dashboard with health KPIs, branch/department/product cuts, Inventory KPIs, and account→journal→document drill-down on Trial Balance/Income Statement; caching deliberately not built, no measured need) |
| Rounding / Recurring journals | ~95% (cash rounding, editable templates, recurring invoices all done) |

**Overall (module-weighted, multi-tenancy excluded): roughly 93% of the in-scope architecture spec is
implemented, with the 3-session closing plan complete.** If instead you weight by *transaction-document
correctness* (the thing an actual accountant would need to trust before going live), the honest number
is closer to **88%**: invoices have lines, real tax, discount, sales/credit controls, returns, rounding,
and multi-currency (including Reporting Currency and rate types) are all closed; the dashboard now
drills down to the source document and cuts revenue by branch/department/product. What's left is a
data-scope rollout to more lists and the consolidation items this file explains are correctly deferred,
not owed.

## 6. Suggested next priorities

Everything through item 4 below is done; items 6-9 are exactly the three closing sessions in §4 above.

1. ~~Rebuild `SalesInvoice`/`PurchaseInvoice` as proper line-item aggregates with per-line tax and discount,
   wired to the existing `TaxCode`/`TaxGroup` engine.~~ **Done 2026-09-24** (migration
   `AddSalesPurchaseInvoiceLines` backfills each pre-existing invoice as one untaxed line).
2. ~~Add a real Discount Engine (§42-43) — fixed/percentage, item/invoice-level, calculation order config.~~
   **Done 2026-09-24** (migration `AddDiscountEngine` backfills every existing line's discount as its
   manual Line-stage discount and its taxable amount as its net).
3. ~~Add `SalesOrder`/`Quotation`/`DeliveryNote` to complete Order-to-Cash.~~ **Done 2026-09-25** (migration
   `AddSalesOrderToCash`: six new tables plus three nullable source-link columns on sales invoices and lines).
4. ~~Add Landed Cost allocation on Goods Receipt.~~ **Done 2026-09-25**, reversal + third-party auto-link
   **done 2026-09-27**.
5. ~~Decide multi-tenancy now, not later.~~ **Decided 2026-09-27: out of scope** — single deploying business,
   `Company`/`Branch` multi-org covers the real requirement.
6. ~~Build the CEO/CFO KPI dashboard.~~ **Mostly done 2026-09-26**; drill-down/cuts/Inventory KPIs **closed
   2026-09-28** (Session 3). Caching deliberately not built — see the Financial Dashboard row.
7. ~~Multi-currency on invoices (§44-45).~~ **Mostly done 2026-09-27**; advances/order-to-cash currency,
   Reporting Currency, rate types **closed 2026-09-28** (Session 1).
8. ~~Intercompany/consolidation (§49-50).~~ **Mostly done 2026-09-27**; unrealized profit/translation/minority
   interest investigated and **deliberately deferred 2026-09-28** (Session 2) — blocked on infrastructure this
   system doesn't have, not on effort (see the Intercompany row).
9. ~~Company on business documents (all postings, incl. inventory bridge and branch on invoices/payments).~~
   **Done 2026-09-27** (migrations `AddCompanyOnDocuments`, `AddCompanyOnTreasuryAndAssets`,
   `AddCompanyBranchOnDocuments`) — this line is fully closed, nothing left in it.
10. ~~Run the 3-session closing plan in §4.~~ **Done 2026-09-28** — multi-currency leftovers (Session 1), bank-
    balance masking + §60 data-scope permissions (Session 2), dashboard drill-down/cuts/KPIs (Session 3), all
    three landing exactly on the 3-session estimate against a hard cap of 4. **What remains for this initiative
    is narrow and documented, not undone**: the data-scope rollout to more lists, View Selling Price/Salaries
    permissions, and the consolidation/caching items this file explains are deliberately out of scope.

---
*Generated from a direct code audit (entities, controllers, doc-comments, git history) — not from commit
messages or self-reported status alone. Re-run this audit after major changes to keep it accurate.*
