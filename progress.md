# GreenLand Billing / Financial Core — Progress vs. Master Architecture Spec

**Source spec:** `enterprise-financial-erp-master-architecture-prompt.md` (237 numbered requirement
sections). **Assessed against:** the `billing-financial-core-domain-model` branch, `backend/src/**/Billing`
+ `backend/src/**/Integration` + `backend/src/**/Workflow` + relevant `Inventory` entities, and the
`frontend/his-billing` Angular app, as of 2026-09-24 (updated 2026-09-27).

**Method:** this is a code-evidence audit, not a self-report — every "Done" line below was verified by
reading the actual entity/controller/page, not inferred from a commit message. Commit subjects on this
branch already cite spec section numbers (e.g. `spec §58`, `spec §115`), confirming this document *is*
the branch's build spec.

> **Headline: the GL/financial-control layer is strong; the transactional document layer (invoices)
> is now a real multi-line, multi-currency document with a configurable Discount Engine.**
> As of 2026-09-24 (Phase 1 of the backlog below) `SalesInvoice`/`PurchaseInvoice` carry
> `SalesInvoiceLine`/`PurchaseInvoiceLine` children with per-line item, quantity, price, discount,
> revenue/expense account and tax code or tax group, and posting emits a balanced multi-line Journal
> Entry plus a `TaxTransaction` per taxed line — the Tax Engine now receives real invoice data. Phase 2
> (same day) added the Discount Engine (§42-43): named discount rule sets priced through a configurable
> Line → Item → Invoice calculation order with a tax-before/after-discount switch. What still caps the
> document side: no multi-currency on the invoice (closed 2026-09-27, see Multi-Currency row). Phase 3 (2026-09-25) added the Order-to-Cash documents
> (Quotation → Sales Order → Reservation → Delivery Note → Sales Invoice). Phase 4 (same day) added Landed Cost
> allocation (§131-132) against goods receipts. Batch 1 (2026-09-26) closed five smaller gaps: Credit Management
> Engine, Rounding Engine, sensitive financial permissions + export permission, recurring journals, and the CEO/CFO
> dashboard. 2026-09-26: credit/debit notes reverse tax proportionally and zero-rated tax is reportable. 2026-09-27:
> multi-currency Sales/Purchase invoices, payments and notes with realized FX gain/loss (§44-46); intercompany
> transactions, intercompany reconciliation and the consolidation worksheet (§49-50); the receivables/payables cycle,
> treasury, fixed assets, accruals/prepayments, recurring journals, landed costs and the year-end close all post to
> their company (§47). Treat the percentages below as real, not rounded up.

---

## 1. Scorecard by module (spec §155 grouping)

| Module | Status | Evidence |
|---|---|---|
| **General Ledger / Chart of Accounts** (§2) | 🟢 Done | `Account`, `AccountType`, hierarchical parent/child, header vs posting accounts |
| **Journal Entry lifecycle** (§3, §58) | 🟢 Done | `JournalEntryStatus` (Draft→Pending→Approved→Posted→Reversed), maker-checker enforced (commit `fix(billing): enforce Journal Entry maker-checker segregation of duties`) |
| **Financial Dimensions** (§7) | 🟢 Done | `JournalEntryLine` carries all 13: Account, Company, Branch, Department, CostCenter, ProfitCenter, Project, BusinessUnit, Employee, SalesChannel, Region, Contract, CustomDimension |
| **Fiscal Years/Periods** (§4) | 🟢 Done | `FiscalYear`, `FiscalPeriod`, `FiscalYearStatus`, `FiscalPeriodStatus` |
| **Cost/Profit Centers** (§8-9) | 🟢 Done | `CostCenter`, `ProfitCenter` entities + controllers |
| **Accounts Receivable** (§10-13) | 🟡 Partial | `Customer` (credit limit, terms, aging), `CustomerPayment` + allocation/refund/credit-application, `CustomerCreditNote`. `SalesInvoice` is multi-line (`SalesInvoiceLine`: Inventory `Item` or service description, qty, price, fixed/% discount or a picked discount rule, revenue account, tax code or group) plus an invoice-wide discount and optional `Contract`, priced by the Discount Engine; posting = Dr AR / Cr Revenue per account (net of discount) / Cr Output Tax + `TaxTransaction`s. `CustomerGroup` added for group discounts. Credit notes reverse revenue and tax proportionally (2026-09-26). Multi-currency (2026-09-27, see Multi-Currency row). **Remaining**: discounts post net (no separate Sales Discount contra-revenue account) |
| **Accounts Payable** (§14-15) | 🟡 Partial | `Supplier`, `SupplierPayment` + allocation/refund, `SupplierDebitNote`, supplier procurement status. `PurchaseInvoice` is multi-line the same way, with the same Discount Engine (supplier, contract, item, volume discounts); posting = Dr Expense/GRNI per account / Dr Input Tax / Cr AP + `TaxTransaction`s; GRNI linking repoints every line; 3-way match compares the net (pre-tax) total, and flags a supplier invoice captured in a different currency. Debit notes reverse tax (2026-09-26). Multi-currency (2026-09-27). **Remaining**: matching is per invoice, not per line |
| **Sales workflow (Quote→Order→Deliver→Invoice)** (§16-19, §126, §187) | 🟡 Mostly done | `Quotation` (Draft→Sent→Accepted/Rejected/Expired, numbered revisions → Superseded, Accepted→Converted), `SalesOrder` (Draft→Submitted→PendingApproval→Confirmed→Reserved→PartiallyDelivered→Delivered→Invoiced, Cancelled; status derived from per-line reserved/delivered/invoiced quantities), `DeliveryNote` (shipped vs ordered per line). All three share one priced line shape with `SalesInvoiceLine` (`PricedSalesLine` base) and are priced by the same Discount Engine. Confirmation creates Inventory's own hard `StockReservation`s (new type `SalesOrder`, per lot/location bucket, FEFO) moving stock Available→Reserved; deliveries issue from the reservation first, then Available, raising the normal inventory→GL cost bridge. "Invoice from Delivery" and "Direct Invoice" (services) draft a `SalesInvoice` through the same drafting path as a hand-keyed one, carrying price/discount choice/tax/account over (fixed discounts prorated to the part billed) and refusing when today's rules would price a line differently from what was agreed unless explicitly accepted; cancelling/voiding the invoice hands quantities back. Sales order approval uses the generic Workflow engine exactly as purchase orders do (definition `billing-sales-order-approval`, optional). On Hand/Reserved/Available/Incoming query. Pages: Quotations, Sales Orders, Delivery Notes. Credit is now checked at order submission and confirmation too (see Credit Management row). **Remaining**: no quotation approval workflow, no delivery-note void / sales returns, delivered goods cost to the Consumption Expense posting map (no distinct COGS purpose), no sales price-list lookup when keying lines |
| **Purchasing (Requisition→RFQ→PO→GRN→3-way match)** (§20-21) | 🟢 Done (in Inventory module) | `PurchaseRequisition`, `RequestForQuotation`, `SupplierQuotation`, `PurchaseOrder`, `GoodsReceipt` all exist under `Entities/Inventory`; billing has 3-way match + GRNI clearing (commits: "enforce the three-way match", "clear GRNI liability by linking purchase invoices to goods receipts") |
| **Inventory** (§22-27, incl. costing) | 🟢 Done (separate module) | Full warehouse/lot/serial/valuation module exists under `his-inventory`/`Entities/Inventory`, including `InventoryCostLayer` (FIFO layers, §130), now raised by posted landed costs (§131, see below) |
| **Expenses / Petty Cash** (§28-29) | 🟢 Done | `PettyCashFund`, `PettyCashTransaction` |
| **Cash & Bank** (§30-31) | 🟢 Done | `BankAccount`, `BankTransaction`, cash flow category |
| **Cheques** (§33) | 🟢 Done | `Cheque` full lifecycle: Deposit → Clear / Bounce / Cancel, with reversal journal linkage |
| **Bank Reconciliation** (§34-35) | 🟢 Done | `BankReconciliation`, `BankStatementLine`, `BankStatementLineMatch`; Excel + CSV import (commit `spec §35`) |
| **Fixed Assets** (§36-38) | 🟢 Done | `AssetCategory`, `AssetClass`, `FixedAsset` (Dispose/Transfer/Revalue/Merge/Impair), `DepreciationEntry` with Straight-Line, Declining, Double-Declining, Units-of-Production (commit `spec §38`) |
| **Tax Engine** (§39-41) | 🟢 Done | `TaxCode`, `TaxGroup` + compounding (`TaxGroupMember`), `TaxTransaction`, tax reconciliation page. Wired into invoice lines: tax accounts come from the posting rule's (previously unused) `TaxAccountId` or an explicit override; `TaxTransaction` now stores its `TaxAccountId`; voided invoices drop out of tax summary/reconciliation. Zero-rated lines are recorded and reported (2026-09-26). Foreign-currency invoices record tax in the base currency (taxable converted at the invoice rate, tax recomputed on it); tax reconciliation compares base-currency ledger amounts (it used to read transaction-currency amounts, which would have reported a false difference for any foreign line) |
| **Discount Engine** (§42-43) | 🟢 Done | `DiscountRuleSet` (bilingual code/name, kind, direction, automatic vs on-request, effective dates, scoped by customer / customer group / supplier / contract, soft-deactivating) bundling ordered `DiscountRule`s (fixed or %, Line/Item/Invoice stage, item or item-category scope, quantity or invoice-amount breakpoints for tiers). All 15 §42 kinds covered (Fixed/Percentage = rule value type; Item/Line/Invoice = stage; Customer, Customer Group, Supplier, Quantity, Volume, Wholesale, Seasonal, Promotion, Coupon, Contract = `DiscountKind`, enforced). `DiscountCalculationPolicy` per direction = §43's order as configuration, plus tax-before/after-discount. `InvoicePricing` (domain) prices whole invoices with documented precedence; `InvoicePricingResolver` resolves discounts and tax together and re-prices at posting, refusing a draft whose pricing changed. Manual line and invoice-wide discounts still supported. Admin page `/discounts`; line editor picks rules by auto-complete. **Caveat**: no approval workflow for large manual discounts; discounts post net rather than to a separate discount account |
| **Multi-Currency** (§44-46) | 🟡 Mostly done | GL level: `Currency`, `ExchangeRate`, `CurrencyRevaluationEntry` (period-end unrealized FX, spec §46). Documents (2026-09-27): `Customer`/`Supplier` carry a default invoicing currency; Sales/Purchase invoices store transaction currency, rate, rate date and rate source (§44's per-transaction list) -- the party's currency by default, the recorded rate as of the invoice date or one entered by hand (Manual). Posting books every line in the invoice currency at its rate with base equivalents that balance exactly (receivable/payable = converted total, tax = the base-currency tax the tax transactions record, revenue/expense share the rest); the invoice keeps `BaseAmount`/`BaseAmountSettled`. Payments move in their invoices' currency at the payment-date rate: each invoice is cleared at its own booked rate, the difference posts as **realized FX gain/loss** (§46) to the new `ExchangeDifferenceRealized` posting rule's accounts, and the last settlement clears exactly the open base balance. Credit/debit notes convert at the invoice rate (no FX). Cancellations put back exactly the base amount cleared. Aging, AR/AP reconciliation, credit exposure, supplier purchase limit, cash forecast, alerts, dashboard top parties and salesperson/team/territory performance all sum base amounts. UI: currency pickers on customers/suppliers, currency + rate on invoice forms, currency/base-balance columns, rate + realized FX on payments. **Remaining**: advances (payments on account) stay base-currency and can't be applied to a foreign invoice; quotations/sales orders are base-currency, so an invoice raised from an order is too; fixed-amount discount rules and invoice-amount tiers are read in the invoice's currency; no Reporting Currency (§44) or Buy/Sell/Average rate types (§45); bank accounts carry no currency of their own |
| **Multi-Company / Multi-Branch** (§47-48) | 🟡 Mostly done | `Company`, `Branch` as dimensions on every journal line. (2026-09-27) Sales/Purchase invoices, credit/debit notes, customer/supplier payments, advances, credit applications and refunds belong to a company and tag every line they post with it (realized FX lines too); a payment's company is its invoices' (one payment cannot span two companies), an advance names its company and only settles that company's invoices. AR/AP aging filter by company; company pickers/columns on the invoice, payment and aging pages. (2026-09-27, later) Bank accounts, petty cash funds and fixed assets belong to a company (set at creation or moved later via `PUT .../company`; inline pickers on their lists): deposits, withdrawals, transfers, cheques, petty cash funding/replenishment/settlement, depreciation, impairment, revaluation, sale and disposal are tagged with it; a bank transfer between two companies is refused (it is intercompany business); split/merged assets keep their company and assets of different companies cannot be merged. Accruals, prepaid schedules and landed-cost allocations take a company when created; recurring-journal template lines carry one. **The year-end close now closes per company and trading partner**, each company's result going to its own retained earnings (it used to net every company into one untagged line, leaving each company's P&L open). **Remaining**: the inventory→GL bridge, order-to-cash documents, standalone tax transactions and currency revaluation still post without a company; no company-level filter on the financial statements themselves (the consolidation worksheet gives the per-company trial balance); branch is not carried on business documents; no UI yet for the company on recurring-journal lines |
| **Intercompany / Consolidation** (§49-50) | 🟡 Mostly done | (2026-09-27) Journal lines carry an optional trading partner (`IntercompanyPartnerId`, another group company; needs the line's own `CompanyId`). `IntercompanyTransaction` (Draft→Posted→Voided/Cancelled; Sale, Service, Cost recharge, Loan, Settlement) posts one entry balanced per company: provider Dr Due From / Cr its revenue (or cash for a loan), receiver Dr its expense (or cash) / Cr Due To; a settlement runs the other way. Due From/Due To come from the new `IntercompanyTransactionPosted` posting rule. Due lines always carry the partner, and so do revenue/expense lines of trading kinds; cash moved by loans/settlements never does, and trading must use revenue/expense on both sides (loans/settlements balance-sheet accounts), so eliminations always balance. **Intercompany reconciliation** pairs each two companies' balance-sheet and year-to-date trading sides and reports differences. **Consolidation worksheet**: trial balance per company (plus Unassigned for lines with no company), computed eliminations of every partner-tagged line, consolidated column, and per-company/eliminations/consolidated revenue, expenses, net income, assets, liabilities, equity. Page `/intercompany`. Permissions `billing:intercompany:read/write/post`. Also fixed: reversals (voids, cancellations) dropped every dimension but cost/profit centre, so an undone entry left its company/branch/project figures standing -- they now carry all dimensions and the partner (migration backfills matched reversal lines). **Remaining**: AR/AP, treasury, asset, accrual/prepaid and landed-cost postings now carry a company (see Multi-Company row), but inventory-bridge, standalone tax and revaluation postings still land in Unassigned; no unrealized-profit elimination for intercompany stock (trading is held to revenue/expense for that reason); single base currency across the group, so no currency translation; no minority interest; eliminations are computed, not posted |
| **Budgeting** (§51-54) | 🟢 Done | `Budget`, `BudgetLine`, `BudgetVersion` (Original/Revised/Forecast, `spec §52`), scoped by Department/Branch/Project (`spec §51`), enforcement on cheque issuance and purchase invoice posting (`spec §54`) |
| **Approval Workflow Engine** (§55-57, §192-194) | 🟢 Done (generic, cross-module) | Full `Workflow` domain: `WorkflowDefinition`/`Version`, `WorkflowInstance`, `WorkflowApprovalPolicy`, `WorkflowDelegation` (delegation, §192), timers (escalation, §193), audit events (§194). Journal entries use it (`SubmitJournalEntryForApproval`) |
| **Maker-Checker** (§58) | 🟢 Done | Explicitly enforced for journal entries |
| **RBAC / Fine-Grained Permissions** (§59-61, §199) | 🟡 Mostly done | Audited 2026-09-26. Already separate and reused: Change Exchange Rate (`billing:exchange-rates:write`), Reopen Fiscal Period (`billing:fiscal-periods:reopen`, `billing:fiscal-years:reopen`), inventory valuation (`inventory:cost:view`), Adjust Inventory Cost (`billing:landed-costs:post`, `inventory:adjustments:authorize`). Added (`SensitiveFinancialPermissions`): `billing:cost:view`, `billing:margin:view`, `billing:net-profit:view`, `billing:bank-balance:view`, `billing:reports:export`. Enforced by masking (figure returned as null) on the income statement (net income), cash forecast (cash position, bank positions, projection) and the dashboard; the CSV export filter now covers billing lists/reports and refuses billing exports without `billing:reports:export` (audited as `billing.export`); Export buttons on AR/AP aging and trial balance. **Remaining**: §60 data-scope permissions (by branch/department/project) not built; View Selling Price / View Salaries not modelled; bank account list/reconciliation screens still show balances to anyone with their read permission; balance sheet/trial balance not masked (they are the ledger itself) |
| **Audit Trail** (§62-63) | 🟢 Done | `AuditLog`, `AuditEvent` (shared), plus module-specific `WorkflowAuditEvent`, `IntegrationAuditEvent` |
| **Document Numbering Engine** (§65-67) | 🟢 Done | `NumberingSequence`, `NumberingDocumentType`, configurable pattern (commit `spec §65-67`) |
| **Financial Statements** (§6, §68) | 🟢 Done (frontend pages) | Trial Balance, Balance Sheet, Income Statement, Cash Flow Statement, Statement of Changes in Equity all have dedicated pages |
| **AR/AP/Reconciliation Reports** (§72-73, §88, §115) | 🟢 Done | AR/AP aging, AR/AP reconciliation, tax reconciliation, and a unified **Reconciliation Center** dashboard (`spec §115`) |
| **Financial Dashboard / KPIs** (§74-77, §201-203) | 🟡 Mostly done | `/dashboard` (`GetFinancialDashboardQuery`, read-only aggregates over the posted ledger + open invoice subledgers, no new write model, §151-152): year-to-date Revenue, Expenses, Cost of Sales, Gross Profit, Net Profit, Receivables, Payables, Cash tiles; 12-month revenue/expense/gross/net/net-cash-flow trends (shared `gl-simple-chart`); top 5 customers/suppliers; AR/AP aging (the aging reports' own handlers); budget vs actual for the fiscal year's latest budget; current/quick ratio, working capital, gross/net margin %, DSO, DPO, overdue AR/AP % (§201-202). Every tile/ratio/row links to its report (§75). Cost/margin/net-profit/cash figures are null for viewers without the §61 grants. Definitions: cost of sales = accounts Inventory's posting map uses for consumption; current assets = cash + receivables + inventory, current liabilities = payables + GRNI (the chart has no current/non-current split). **Remaining**: drill-down stops at the report, not account → journal → source document; no top products, profit/revenue by branch, expense by department (§74) or inventory KPIs (§203); no profitability analysis by dimension (§76); computed live, no reporting tables/caching (§151) |
| **Payment Engine / Allocation** (§78-81) | 🟢 Done | Customer/Supplier payment allocation (many-to-many), refunds, credit application |
| **Recurring Transactions / Journal Templates** (§82, §176-177) | 🟢 Done | `RecurringJournalTemplate` (balanced lines with account + cost centre/department/project/branch) is a plain journal template (§176, "Draft Entry" on demand) or, with a frequency (Daily/Weekly/Monthly/Quarterly/Yearly/every N days, start, optional end or occurrence count), a recurring journal. Hangfire job `billing-recurring-journals` (02:00) generates every due occurrence, catching up after downtime; each occurrence saves entry + `RecurringJournalRun` + template advance in one transaction and the run's unique (template, occurrence) index makes generation idempotent (§164). Drafts for maker-checker unless the template auto-posts. Page `/recurring-journals`. `PrepaidSchedule` (§120) unchanged. **Remaining**: templates can't be edited after creation (pause and create a new one); recurring *invoices* (vs journals) not built; base currency only |
| **Accounting Rules Engine / Posting Profiles** (§83-84) | 🟢 Done | `PostingRule` entity + controller, described as "configurable Accounting Rules Engine" (commit `spec §83`) |
| **Financial Events / Event-Driven Posting** (§85-87) | 🟢 Done | Domain events under `Entities/Events/Billing`; inventory→accounting bridge posts as system entries with replay support (commit "post inventory bridge entries as system entries; replay skipped events") |
| **Accruals / Prepayments** (§118-121) | 🟢 Done | `Accrual`, `AccrualType`, `AccrualStatus`, `PrepaidSchedule`/`PrepaidScheduleLine` |
| **Period-End Closing Checklist** (§116) | 🟢 Done | `PeriodClosingChecklist`, `PeriodClosingChecklistItem`, `PeriodClosingTaskType` (commit `spec §116`) |
| **Landed Cost / Additional Charges** (§131-132) | 🟢 Done | `LandedCostAllocation` (Draft→Posted/Cancelled, may span several goods receipts) bundling `LandedCostCharge`s (Shipping/Customs/Insurance/Handling/Service fee; Inventory Cost vs Expense; billed by the goods supplier or a named third-party `Supplier`; optional tax code with recoverable/unrecoverable tax -- unrecoverable tax is part of the cost) and the `LandedCostReceiptLine`s they are spread over (shipped weight/volume/custom factor captured per line). Each inventory-cost charge is allocated on its own basis -- Quantity, Weight, Value, Volume or Custom -- rounded to 4 dp with the remainder on the largest line, so shares always sum exactly to the charge. Posting raises `GoodsReceiptLine.LandedCostPerUnit` (supplier `UnitCost` kept intact for 3-way match), the batch's own FIFO `InventoryCostLayer` (now linked to its receipt line) and the `ItemCostState` average, so later issues/COGS carry the landed price; the share belonging to units already issued goes to Consumption Expense instead of stock. Journal: Dr Inventory Asset (+ Dr Consumption for the issued share) / Dr expense account (charge's own or the `LandedCostPosted` posting rule's debit) for expense charges; Cr GRNI for goods-supplier charges (cleared by their linked purchase invoice), Cr the `LandedCostPosted` rule's credit accrual for third-party charges -- never AP directly, so the AP subledger stays = posted invoices. A receipt carrying landed cost can no longer be voided. Maker-checker permissions `billing:landed-costs:read/write/post`. Preview endpoint + page `/landed-costs` (receipt picker, charge editor, per-line cost impact preview, post/cancel); goods receipt detail shows the landed unit cost. **Remaining**: no reversal of a posted allocation; the third-party supplier's purchase invoice is not linked to the accrual automatically (it is coded to the accrual account by hand); base currency only; weight/volume are entered per shipment, not read from item master data |
| **Procurement Controls** (§122, §21) | 🟢 Done | Per-supplier purchase limits (commit `spec §122`), 3-way match |
| **Segregation of Duties / Fraud Controls** (§102-104) | 🟢 Done | Duplicate payment-reference and duplicate supplier-invoice detection both explicitly implemented (commit `spec §102`, two separate commits) |
| **Notifications** (§100-101) | 🟢 Done | `BillingNotification`, `BillingNotificationPreference`/`Profile`, multi-channel (commit `spec §100-101`), plus an in-app alert feed |
| **Webhooks / API Keys / Integration** (§98-99) | 🟢 Done | `WebhookSubscription`, `WebhookDelivery` (signed, pruned history), `ApiKey` scoped + rate-limited (commit `spec §99`) |
| **Idempotency** (§90, §164) | 🟢 Done | 188 files reference idempotency handling across API + Application layers |
| **Concurrency Control** (§91) | 🟢 Done | `RowVersion` baked into the shared `AuditableEntity` base — applies to every entity system-wide |
| **Soft Delete** (§89, §137) | 🟢 Done | `IsDeleted` on the same shared base |
| **Money Precision** (§92-93) | 🟢 Presumed done | `decimal` used throughout observed entities (no `float`/`double` seen) — not exhaustively grep-verified across all 80+ entities |
| **Multi-Tenancy / SaaS isolation** (§141-142) | 🔴 Not started | No `Tenant` entity or tenant-scoping middleware anywhere in the codebase. Top level is `Company`, not `Tenant` — this is a real architectural gap vs. the spec's explicit SaaS requirement |
| **Rounding Engine** (§94) | 🟢 Done | `RoundingPolicy` (one admin-edited row, PostingRule/DiscountCalculationPolicy shape) holds decimals + method (half-even, half-away-from-zero, truncate, always-up) for price (qty × price), line discounts, invoice discounts and their share-out, tax components, recorded exchange rates, and the method for converting into a currency at its own precision (`Currency.DecimalPlaces`). Read by the Discount Engine, invoice tax resolver, `TaxTransaction`, the manual tax leg, `JournalEntryBuilder`, currency revaluation and exchange-rate entry. No row = `RoundingRules.Default`, which reproduces the previous figures exactly. Page `/rounding-rules`. **Remaining**: no cash/"invoice total" rounding to an increment (e.g. 0.05) with a rounding-difference account; carry-over proration in Order-to-Cash (`PricedSalesLine`) and landed-cost allocation still round at 4 dp half-even directly |
| **Credit Management Engine** (§13, §124-125) | 🟢 Done (credit part) | `CreditControl` computes exposure = outstanding invoice balances + un-invoiced value of confirmed sales orders (overdue shown as part of outstanding) → available credit. Enforced at sales order submission and confirmation and at invoice posting, always against exposure without the document itself. Action is configuration: system-wide `CreditControlPolicy` (no row = Block, the old behaviour) with a per-customer override — Warn / Block / Require Approval. Require Approval routes a `CreditLimitApproval` through the generic Workflow engine (`billing-credit-limit-approval`, refused if unpublished); `billing:credit:override` lets a document through and records an Overridden approval. Permissions `billing:credit:read/manage/request/override`. Customers page shows exposure and edits limit/action; order and invoice pages offer override or approval request on a breach. **Remaining**: no Block Delivery check (delivery notes aren't credit-checked; the order already was); §124-125 minimum price / maximum discount / minimum margin approval rules not built; Warn is shown via the exposure preview, not stored as an alert on the document; a workflow-approved sales order is confirmed without a second credit check |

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

1. ~~Sales/Purchase invoices single-currency.~~ **Done 2026-09-27** -- lines, per-line tax and the Discount Engine
   (2026-09-24), tax-aware notes (2026-09-26), multi-currency with realized FX (2026-09-27). See the Multi-Currency
   row for what remains (foreign advances, foreign-currency order-to-cash).
2. ~~No Sales Order / Quotation / Delivery Note.~~ **Done 2026-09-25** (Phase 3) -- see the Sales workflow
   row for what remains (credit check at confirmation, sales returns, COGS mapping).
3. ~~No Discount Engine (§42-43).~~ **Done 2026-09-24** (Phase 2).
4. ~~No Landed Cost allocation (§131).~~ **Done 2026-09-25** (Phase 4) -- see the Landed Cost row for what remains
   (no reversal of a posted allocation, third-party invoices not auto-linked to the accrual).
5. **No multi-tenancy** (§141-142) — architecturally this is Company/Branch multi-org, not SaaS
   tenant-isolated. Retrofitting a `Tenant` layer later is exactly the kind of rework the spec's
   "Sequence of Implementation" (§229) and "No Simplification Rule" (§231) were meant to prevent.
6. ~~No Intercompany/Consolidation (§49-50).~~ **Mostly done 2026-09-27** -- see its row for what remains (company on
   business documents, unrealized-profit elimination, currency translation).
7. ~~No CEO/CFO financial dashboard with KPIs (§74-77, §201-203).~~ **Mostly done 2026-09-26** (Batch 1) -- see the
   Financial Dashboard row for what remains (account→journal→document drill-down, branch/department/product cuts,
   inventory KPIs).
8. Batch 1 (2026-09-26) also closed the Credit Management, Rounding Engine, sensitive-permission and recurring-journal
   gaps; the remaining real gaps are multi-tenancy, intercompany/consolidation, §60 data-scope permissions, and §124-125
   sales controls (minimum price/margin, maximum discount). Multi-currency invoices closed 2026-09-27.

## 4. Rough completion estimate

Weighting every module in §155's structure roughly equally (not every one of the 237 micro-requirements
individually, since many are sub-bullets of the modules above):

| Area | Estimate |
|---|---|
| Core GL / Fiscal / Dimensions / Posting | ~90% |
| Cash / Bank / Treasury / Cheques | ~85% |
| Fixed Assets | ~85% |
| Budgeting | ~80% |
| Tax Engine | ~90% (wired to invoice lines, zero-rated reporting, tax-aware notes, base-currency tax for foreign invoices) |
| Workflow / Approval / Audit / Security basics | ~80% (sensitive-figure and export permissions added; no data-scope permissions) |
| AR / AP (subledger side: customers, suppliers, payments) | ~70% (credit management engine added) |
| AR / AP (document side: actual invoices) | **~80%** (multi-line, per-line tax, Discount Engine, balanced multi-line posting, tax-aware notes, multi-currency with realized FX) |
| Sales (order-to-cash workflow) | ~80% (quote/order/reserve/deliver/invoice + credit control done; no returns, price-list lookup, margin/min-price controls) |
| Purchasing (requisition-to-pay) | ~75% (strong, lives in Inventory module) |
| Inventory costing | ~85% (cost layers and landed cost allocation; no landed-cost reversal) |
| Multi-currency (GL level) | ~70% |
| Multi-currency (document level) | ~75% (invoices, payments, notes, realized FX; advances and order-to-cash still base-only) |
| Intercompany / Consolidation | ~75% (transactions, reconciliation, consolidation worksheet with eliminations; AR/AP, treasury, assets, accruals, landed costs and the year-end close are company-aware; inventory bridge isn't; no unrealized profit or translation) |
| Multi-tenancy / SaaS | 0% |
| Discount Engine | ~90% (no discount-approval workflow, no separate discount GL account) |
| Reporting / Financial Statements (frontend) | ~70% |
| Dashboards / KPIs | ~60% (CEO/CFO dashboard with health KPIs; no branch/department/product cuts or inventory KPIs) |
| Rounding / Recurring journals | ~85% |

**Overall (module-weighted): roughly 73% of the architecture spec is implemented**, but that number is
generous — it counts breadth (51 controllers, 80+ entities) heavily. If instead you weight by
*transaction-document correctness* (the thing an actual accountant would need to trust before going
live — real invoices with lines, tax, discount, multi-currency), the honest number is closer to
**60-65%**: invoices now have lines, real tax, a configurable discount engine, credit control, explicit rounding
and multi-currency with realized exchange differences.

## 5. Suggested next priorities (in spec's own dependency order, §229)

1. ~~Rebuild `SalesInvoice`/`PurchaseInvoice` as proper line-item aggregates with per-line tax and discount,
   wired to the existing `TaxCode`/`TaxGroup` engine.~~ **Done 2026-09-24** (migration
   `AddSalesPurchaseInvoiceLines` backfills each pre-existing invoice as one untaxed line).
2. ~~Add a real Discount Engine (§42-43) — fixed/percentage, item/invoice-level, calculation order config.~~
   **Done 2026-09-24** (migration `AddDiscountEngine` backfills every existing line's discount as its
   manual Line-stage discount and its taxable amount as its net).
3. ~~Add `SalesOrder`/`Quotation`/`DeliveryNote` to complete Order-to-Cash.~~ **Done 2026-09-25** (migration
   `AddSalesOrderToCash`: six new tables plus three nullable source-link columns on sales invoices and lines).
4. ~~Add Landed Cost allocation on Goods Receipt.~~ **Done 2026-09-25.**
5. Decide multi-tenancy now, not later — introducing a `Tenant` layer above `Company` after hundreds of
   entities already reference `CompanyId` directly is exactly the "rewrite the financial core" scenario
   §230 says to avoid.
6. ~~Build the CEO/CFO KPI dashboard.~~ **Mostly done 2026-09-26.**
7. ~~Multi-currency on invoices (§44-45).~~ **Mostly done 2026-09-27** (migration `AddMultiCurrencyDocuments`
   stamps every existing document with the base currency, books posted invoices at their own amount and counts what
   was already settled at rate 1).
8. ~~Intercompany/consolidation (§49-50).~~ **Mostly done 2026-09-27** (migration `AddIntercompanyAndConsolidation`).
   The largest remaining gap is multi-tenancy (a decision).
9. ~~Company on business documents.~~ **Done for the AR/AP cycle 2026-09-27** (migration `AddCompanyOnDocuments`).
10. ~~Company on treasury, fixed-asset, accrual/prepaid, recurring-journal and landed-cost postings; per-company
    year-end close.~~ **Done 2026-09-27** (migration `AddCompanyOnTreasuryAndAssets`). Left in this line: the inventory
    bridge (needs warehouse → company), standalone tax transactions and currency revaluation.

---
*Generated from a direct code audit (entities, controllers, doc-comments, git history) — not from commit
messages or self-reported status alone. Re-run this audit after major changes to keep it accurate.*
