# GreenLand Billing / Financial Core — Progress vs. Master Architecture Spec

**Source spec:** `enterprise-financial-erp-master-architecture-prompt.md` (237 numbered requirement
sections). **Assessed against:** the `billing-financial-core-domain-model` branch, `backend/src/**/Billing`
+ `backend/src/**/Integration` + `backend/src/**/Workflow` + relevant `Inventory` entities, and the
`frontend/his-billing` Angular app, as of 2026-09-24.

**Method:** this is a code-evidence audit, not a self-report — every "Done" line below was verified by
reading the actual entity/controller/page, not inferred from a commit message. Commit subjects on this
branch already cite spec section numbers (e.g. `spec §58`, `spec §115`), confirming this document *is*
the branch's build spec.

> **Headline: the GL/financial-control layer is strong; the transactional document layer (invoices)
> is now a real multi-line document with a configurable Discount Engine, but still single-currency.**
> As of 2026-09-24 (Phase 1 of the backlog below) `SalesInvoice`/`PurchaseInvoice` carry
> `SalesInvoiceLine`/`PurchaseInvoiceLine` children with per-line item, quantity, price, discount,
> revenue/expense account and tax code or tax group, and posting emits a balanced multi-line Journal
> Entry plus a `TaxTransaction` per taxed line — the Tax Engine now receives real invoice data. Phase 2
> (same day) added the Discount Engine (§42-43): named discount rule sets priced through a configurable
> Line → Item → Invoice calculation order with a tax-before/after-discount switch. What still caps the
> document side: no multi-currency on the invoice. Phase 3 (2026-09-25) added the Order-to-Cash documents
> (Quotation → Sales Order → Reservation → Delivery Note → Sales Invoice). Phase 4 (same day) added Landed Cost
> allocation (§131-132) against goods receipts. Treat the percentages below as real, not rounded up.

---

## 1. Scorecard by module (spec §155 grouping)

| Module | Status | Evidence |
|---|---|---|
| **General Ledger / Chart of Accounts** (§2) | 🟢 Done | `Account`, `AccountType`, hierarchical parent/child, header vs posting accounts |
| **Journal Entry lifecycle** (§3, §58) | 🟢 Done | `JournalEntryStatus` (Draft→Pending→Approved→Posted→Reversed), maker-checker enforced (commit `fix(billing): enforce Journal Entry maker-checker segregation of duties`) |
| **Financial Dimensions** (§7) | 🟢 Done | `JournalEntryLine` carries all 13: Account, Company, Branch, Department, CostCenter, ProfitCenter, Project, BusinessUnit, Employee, SalesChannel, Region, Contract, CustomDimension |
| **Fiscal Years/Periods** (§4) | 🟢 Done | `FiscalYear`, `FiscalPeriod`, `FiscalYearStatus`, `FiscalPeriodStatus` |
| **Cost/Profit Centers** (§8-9) | 🟢 Done | `CostCenter`, `ProfitCenter` entities + controllers |
| **Accounts Receivable** (§10-13) | 🟡 Partial | `Customer` (credit limit, terms, aging), `CustomerPayment` + allocation/refund/credit-application, `CustomerCreditNote`. `SalesInvoice` is multi-line (`SalesInvoiceLine`: Inventory `Item` or service description, qty, price, fixed/% discount or a picked discount rule, revenue account, tax code or group) plus an invoice-wide discount and optional `Contract`, priced by the Discount Engine; posting = Dr AR / Cr Revenue per account (net of discount) / Cr Output Tax + `TaxTransaction`s. `CustomerGroup` added for group discounts. **Remaining**: single-currency; credit notes don't reverse tax proportionally; discounts post net (no separate Sales Discount contra-revenue account) |
| **Accounts Payable** (§14-15) | 🟡 Partial | `Supplier`, `SupplierPayment` + allocation/refund, `SupplierDebitNote`, supplier procurement status. `PurchaseInvoice` is multi-line the same way, with the same Discount Engine (supplier, contract, item, volume discounts); posting = Dr Expense/GRNI per account / Dr Input Tax / Cr AP + `TaxTransaction`s; GRNI linking repoints every line; 3-way match compares the net (pre-tax) total. **Remaining**: single-currency; debit notes don't reverse tax; matching is per invoice, not per line |
| **Sales workflow (Quote→Order→Deliver→Invoice)** (§16-19, §126, §187) | 🟡 Mostly done | `Quotation` (Draft→Sent→Accepted/Rejected/Expired, numbered revisions → Superseded, Accepted→Converted), `SalesOrder` (Draft→Submitted→PendingApproval→Confirmed→Reserved→PartiallyDelivered→Delivered→Invoiced, Cancelled; status derived from per-line reserved/delivered/invoiced quantities), `DeliveryNote` (shipped vs ordered per line). All three share one priced line shape with `SalesInvoiceLine` (`PricedSalesLine` base) and are priced by the same Discount Engine. Confirmation creates Inventory's own hard `StockReservation`s (new type `SalesOrder`, per lot/location bucket, FEFO) moving stock Available→Reserved; deliveries issue from the reservation first, then Available, raising the normal inventory→GL cost bridge. "Invoice from Delivery" and "Direct Invoice" (services) draft a `SalesInvoice` through the same drafting path as a hand-keyed one, carrying price/discount choice/tax/account over (fixed discounts prorated to the part billed) and refusing when today's rules would price a line differently from what was agreed unless explicitly accepted; cancelling/voiding the invoice hands quantities back. Sales order approval uses the generic Workflow engine exactly as purchase orders do (definition `billing-sales-order-approval`, optional). On Hand/Reserved/Available/Incoming query. Pages: Quotations, Sales Orders, Delivery Notes. **Remaining**: no credit-limit check at order confirmation (still only at invoice posting), no quotation approval workflow, no delivery-note void / sales returns, delivered goods cost to the Consumption Expense posting map (no distinct COGS purpose), no sales price-list lookup when keying lines |
| **Purchasing (Requisition→RFQ→PO→GRN→3-way match)** (§20-21) | 🟢 Done (in Inventory module) | `PurchaseRequisition`, `RequestForQuotation`, `SupplierQuotation`, `PurchaseOrder`, `GoodsReceipt` all exist under `Entities/Inventory`; billing has 3-way match + GRNI clearing (commits: "enforce the three-way match", "clear GRNI liability by linking purchase invoices to goods receipts") |
| **Inventory** (§22-27, incl. costing) | 🟢 Done (separate module) | Full warehouse/lot/serial/valuation module exists under `his-inventory`/`Entities/Inventory`, including `InventoryCostLayer` (FIFO layers, §130), now raised by posted landed costs (§131, see below) |
| **Expenses / Petty Cash** (§28-29) | 🟢 Done | `PettyCashFund`, `PettyCashTransaction` |
| **Cash & Bank** (§30-31) | 🟢 Done | `BankAccount`, `BankTransaction`, cash flow category |
| **Cheques** (§33) | 🟢 Done | `Cheque` full lifecycle: Deposit → Clear / Bounce / Cancel, with reversal journal linkage |
| **Bank Reconciliation** (§34-35) | 🟢 Done | `BankReconciliation`, `BankStatementLine`, `BankStatementLineMatch`; Excel + CSV import (commit `spec §35`) |
| **Fixed Assets** (§36-38) | 🟢 Done | `AssetCategory`, `AssetClass`, `FixedAsset` (Dispose/Transfer/Revalue/Merge/Impair), `DepreciationEntry` with Straight-Line, Declining, Double-Declining, Units-of-Production (commit `spec §38`) |
| **Tax Engine** (§39-41) | 🟢 Done | `TaxCode`, `TaxGroup` + compounding (`TaxGroupMember`), `TaxTransaction`, tax reconciliation page. Wired into invoice lines: tax accounts come from the posting rule's (previously unused) `TaxAccountId` or an explicit override; `TaxTransaction` now stores its `TaxAccountId`; voided invoices drop out of tax summary/reconciliation. **Caveat**: zero-rated lines record no `TaxTransaction` (the entity only holds positive tax), so zero-rated sales aren't reportable yet |
| **Discount Engine** (§42-43) | 🟢 Done | `DiscountRuleSet` (bilingual code/name, kind, direction, automatic vs on-request, effective dates, scoped by customer / customer group / supplier / contract, soft-deactivating) bundling ordered `DiscountRule`s (fixed or %, Line/Item/Invoice stage, item or item-category scope, quantity or invoice-amount breakpoints for tiers). All 15 §42 kinds covered (Fixed/Percentage = rule value type; Item/Line/Invoice = stage; Customer, Customer Group, Supplier, Quantity, Volume, Wholesale, Seasonal, Promotion, Coupon, Contract = `DiscountKind`, enforced). `DiscountCalculationPolicy` per direction = §43's order as configuration, plus tax-before/after-discount. `InvoicePricing` (domain) prices whole invoices with documented precedence; `InvoicePricingResolver` resolves discounts and tax together and re-prices at posting, refusing a draft whose pricing changed. Manual line and invoice-wide discounts still supported. Admin page `/discounts`; line editor picks rules by auto-complete. **Caveat**: no approval workflow for large manual discounts; discounts post net rather than to a separate discount account |
| **Multi-Currency** (§44-46) | 🟡 Partial | `Currency`, `ExchangeRate`, `ExchangeRateSource`, `CurrencyRevaluationEntry`, `RevaluationEntry` (period-end FX gain/loss, commit `spec §46`) all exist at the GL level — but invoices themselves are single-currency-only per the doc-comment above |
| **Multi-Company / Multi-Branch** (§47-48) | 🟢 Done | `Company`, `Branch` as first-class dimensions everywhere |
| **Intercompany / Consolidation** (§49-50) | 🔴 Not started | No `Intercompany*` or `Consolidat*` entities |
| **Budgeting** (§51-54) | 🟢 Done | `Budget`, `BudgetLine`, `BudgetVersion` (Original/Revised/Forecast, `spec §52`), scoped by Department/Branch/Project (`spec §51`), enforcement on cheque issuance and purchase invoice posting (`spec §54`) |
| **Approval Workflow Engine** (§55-57, §192-194) | 🟢 Done (generic, cross-module) | Full `Workflow` domain: `WorkflowDefinition`/`Version`, `WorkflowInstance`, `WorkflowApprovalPolicy`, `WorkflowDelegation` (delegation, §192), timers (escalation, §193), audit events (§194). Journal entries use it (`SubmitJournalEntryForApproval`) |
| **Maker-Checker** (§58) | 🟢 Done | Explicitly enforced for journal entries |
| **RBAC / Fine-Grained Permissions** (§59-61) | 🟡 Partial | `Permission` entity exists system-wide; billing-specific sensitive permissions (view cost, view margin, change FX rate, reopen period) not independently verified line-by-line |
| **Audit Trail** (§62-63) | 🟢 Done | `AuditLog`, `AuditEvent` (shared), plus module-specific `WorkflowAuditEvent`, `IntegrationAuditEvent` |
| **Document Numbering Engine** (§65-67) | 🟢 Done | `NumberingSequence`, `NumberingDocumentType`, configurable pattern (commit `spec §65-67`) |
| **Financial Statements** (§6, §68) | 🟢 Done (frontend pages) | Trial Balance, Balance Sheet, Income Statement, Cash Flow Statement, Statement of Changes in Equity all have dedicated pages |
| **AR/AP/Reconciliation Reports** (§72-73, §88, §115) | 🟢 Done | AR/AP aging, AR/AP reconciliation, tax reconciliation, and a unified **Reconciliation Center** dashboard (`spec §115`) |
| **Financial Dashboard / KPIs** (§74-77, §201-203) | 🔴 Not verified/likely missing | No CEO/CFO summary dashboard page found among the 46 billing pages |
| **Payment Engine / Allocation** (§78-81) | 🟢 Done | Customer/Supplier payment allocation (many-to-many), refunds, credit application |
| **Recurring Transactions** (§82) | 🟡 Partial | `PrepaidSchedule` (amortization schedules, §120) exists; no evidence of general recurring-journal scheduling beyond that |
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
| **Rounding Engine** (§94) | ⚪ Not verified | No dedicated rounding-rules entity found; likely implicit in decimal precision choices only |
| **Credit Management Engine** (§13, §124-125) | 🟡 Partial | `Customer.CreditLimit` exists as a field; no separate "engine" (block/warn/override workflow) verified |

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

1. **Sales/Purchase invoices — line items, per-line tax and the Discount Engine done (2026-09-24);
   multi-currency is not.** The invoice itself is base-currency only; credit/debit notes still reduce the
   balance without reversing any tax.
2. ~~No Sales Order / Quotation / Delivery Note.~~ **Done 2026-09-25** (Phase 3) -- see the Sales workflow
   row for what remains (credit check at confirmation, sales returns, COGS mapping).
3. ~~No Discount Engine (§42-43).~~ **Done 2026-09-24** (Phase 2).
4. ~~No Landed Cost allocation (§131).~~ **Done 2026-09-25** (Phase 4) -- see the Landed Cost row for what remains
   (no reversal of a posted allocation, third-party invoices not auto-linked to the accrual).
5. **No multi-tenancy** (§141-142) — architecturally this is Company/Branch multi-org, not SaaS
   tenant-isolated. Retrofitting a `Tenant` layer later is exactly the kind of rework the spec's
   "Sequence of Implementation" (§229) and "No Simplification Rule" (§231) were meant to prevent.
6. **No Intercompany/Consolidation** (§49-50) — spec explicitly says "design for it," not necessarily
   "build it now," so this is lower-severity.
7. **No CEO/CFO financial dashboard with KPIs** (§74-77, §201-203) despite the data existing to support one.

## 4. Rough completion estimate

Weighting every module in §155's structure roughly equally (not every one of the 237 micro-requirements
individually, since many are sub-bullets of the modules above):

| Area | Estimate |
|---|---|
| Core GL / Fiscal / Dimensions / Posting | ~90% |
| Cash / Bank / Treasury / Cheques | ~85% |
| Fixed Assets | ~85% |
| Budgeting | ~80% |
| Tax Engine | ~85% (wired to invoice lines; zero-rated reporting and tax-aware credit notes missing) |
| Workflow / Approval / Audit / Security basics | ~75% |
| AR / AP (subledger side: customers, suppliers, payments) | ~60% |
| AR / AP (document side: actual invoices) | **~65%** (multi-line, per-line tax, Discount Engine, balanced multi-line posting; no multi-currency, notes not tax-aware) |
| Sales (order-to-cash workflow) | ~75% (quote/order/reserve/deliver/invoice done; no returns, credit check at order, price-list lookup) |
| Purchasing (requisition-to-pay) | ~75% (strong, lives in Inventory module) |
| Inventory costing | ~85% (cost layers and landed cost allocation; no landed-cost reversal) |
| Multi-currency (GL level) | ~70% |
| Multi-currency (document level) | 0% |
| Multi-tenancy / SaaS | 0% |
| Discount Engine | ~90% (no discount-approval workflow, no separate discount GL account) |
| Reporting / Financial Statements (frontend) | ~70% |
| Dashboards / KPIs | ~10% |

**Overall (module-weighted): roughly 60% of the architecture spec is implemented**, but that number is
generous — it counts breadth (51 controllers, 80+ entities) heavily. If instead you weight by
*transaction-document correctness* (the thing an actual accountant would need to trust before going
live — real invoices with lines, tax, discount, multi-currency), the honest number is closer to
**50%**: invoices now have lines, real tax and a configurable discount engine, but not multi-currency.

## 5. Suggested next priorities (in spec's own dependency order, §229)

1. ~~Rebuild `SalesInvoice`/`PurchaseInvoice` as proper line-item aggregates with per-line tax and discount,
   wired to the existing `TaxCode`/`TaxGroup` engine.~~ **Done 2026-09-24** (migration
   `AddSalesPurchaseInvoiceLines` backfills each pre-existing invoice as one untaxed line).
2. ~~Add a real Discount Engine (§42-43) — fixed/percentage, item/invoice-level, calculation order config.~~
   **Done 2026-09-24** (migration `AddDiscountEngine` backfills every existing line's discount as its
   manual Line-stage discount and its taxable amount as its net).
3. ~~Add `SalesOrder`/`Quotation`/`DeliveryNote` to complete Order-to-Cash.~~ **Done 2026-09-25** (migration
   `AddSalesOrderToCash`: six new tables plus three nullable source-link columns on sales invoices and lines).
4. Add Landed Cost allocation on Goods Receipt.
5. Decide multi-tenancy now, not later — introducing a `Tenant` layer above `Company` after hundreds of
   entities already reference `CompanyId` directly is exactly the "rewrite the financial core" scenario
   §230 says to avoid.
6. Build the CEO/CFO KPI dashboard — data sources for it already exist.

---
*Generated from a direct code audit (entities, controllers, doc-comments, git history) — not from commit
messages or self-reported status alone. Re-run this audit after major changes to keep it accurate.*
