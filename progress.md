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
> is a deliberately simplified placeholder.** `SalesInvoice.cs` and `PurchaseInvoice.cs` both carry an
> explicit doc-comment admission: *"Only a single receivable/revenue line pair is supported so far —
> no line items, no tax, no multi-currency."* That one fact caps how much of the spec can be "done"
> no matter how much else is built around it, so treat the percentage below as real, not rounded up.

---

## 1. Scorecard by module (spec §155 grouping)

| Module | Status | Evidence |
|---|---|---|
| **General Ledger / Chart of Accounts** (§2) | 🟢 Done | `Account`, `AccountType`, hierarchical parent/child, header vs posting accounts |
| **Journal Entry lifecycle** (§3, §58) | 🟢 Done | `JournalEntryStatus` (Draft→Pending→Approved→Posted→Reversed), maker-checker enforced (commit `fix(billing): enforce Journal Entry maker-checker segregation of duties`) |
| **Financial Dimensions** (§7) | 🟢 Done | `JournalEntryLine` carries all 13: Account, Company, Branch, Department, CostCenter, ProfitCenter, Project, BusinessUnit, Employee, SalesChannel, Region, Contract, CustomDimension |
| **Fiscal Years/Periods** (§4) | 🟢 Done | `FiscalYear`, `FiscalPeriod`, `FiscalYearStatus`, `FiscalPeriodStatus` |
| **Cost/Profit Centers** (§8-9) | 🟢 Done | `CostCenter`, `ProfitCenter` entities + controllers |
| **Accounts Receivable** (§10-13) | 🟡 Partial | `Customer` (credit limit, terms, aging), `CustomerPayment` + allocation/refund/credit-application, `CustomerCreditNote`. **But** `SalesInvoice` is single-line, no tax, no multi-currency — no real invoice document model |
| **Accounts Payable** (§14-15) | 🟡 Partial | `Supplier`, `SupplierPayment` + allocation/refund, `SupplierDebitNote`, supplier procurement status. **Same gap**: `PurchaseInvoice` is single-line, no tax |
| **Sales workflow (Quote→Order→Deliver→Invoice)** (§16-19) | 🔴 Not started | No `SalesOrder`, `Quotation`, or `DeliveryNote` entities anywhere in the codebase. Sales team/territory/salesperson/commission entities exist, but the order-to-cash pipeline itself doesn't |
| **Purchasing (Requisition→RFQ→PO→GRN→3-way match)** (§20-21) | 🟢 Done (in Inventory module) | `PurchaseRequisition`, `RequestForQuotation`, `SupplierQuotation`, `PurchaseOrder`, `GoodsReceipt` all exist under `Entities/Inventory`; billing has 3-way match + GRNI clearing (commits: "enforce the three-way match", "clear GRNI liability by linking purchase invoices to goods receipts") |
| **Inventory** (§22-27, incl. costing) | 🟢 Done (separate module) | Full warehouse/lot/serial/valuation module exists under `his-inventory`/`Entities/Inventory`, including `InventoryCostLayer` (FIFO layers, §130). **Gap**: no dedicated Landed Cost entity found (§131) |
| **Expenses / Petty Cash** (§28-29) | 🟢 Done | `PettyCashFund`, `PettyCashTransaction` |
| **Cash & Bank** (§30-31) | 🟢 Done | `BankAccount`, `BankTransaction`, cash flow category |
| **Cheques** (§33) | 🟢 Done | `Cheque` full lifecycle: Deposit → Clear / Bounce / Cancel, with reversal journal linkage |
| **Bank Reconciliation** (§34-35) | 🟢 Done | `BankReconciliation`, `BankStatementLine`, `BankStatementLineMatch`; Excel + CSV import (commit `spec §35`) |
| **Fixed Assets** (§36-38) | 🟢 Done | `AssetCategory`, `AssetClass`, `FixedAsset` (Dispose/Transfer/Revalue/Merge/Impair), `DepreciationEntry` with Straight-Line, Declining, Double-Declining, Units-of-Production (commit `spec §38`) |
| **Tax Engine** (§39-41) | 🟢 Done | `TaxCode`, `TaxGroup` + compounding (`TaxGroupMember`), `TaxTransaction`, tax reconciliation page. **Caveat**: not yet wired into invoice lines (see AR/AP gap above) |
| **Discount Engine** (§42-43) | 🔴 Not started | No discount entity/engine found anywhere in the domain model |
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
| **Landed Cost / Additional Charges** (§131-132) | 🔴 Not started | No landed-cost allocation entity found in Inventory or Billing |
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

1. **Sales/Purchase invoices are placeholders, not real documents.** No line items, no per-line tax, no
   per-line discount, no multi-currency on the transaction itself. This is the single biggest blocker to
   calling AR/AP "done" — most of §10-19 and §39-43 depend on this.
2. **No Sales Order / Quotation / Delivery Note.** The Order-to-Cash pipeline (§16, §187) doesn't exist;
   only direct invoicing does.
3. **No Discount Engine** (§42-43) at all.
4. **No Landed Cost allocation** (§131) despite Purchase Orders and Goods Receipts existing.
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
| Tax Engine (as a standalone engine) | ~75% (not yet wired to invoice lines) |
| Workflow / Approval / Audit / Security basics | ~75% |
| AR / AP (subledger side: customers, suppliers, payments) | ~60% |
| AR / AP (document side: actual invoices) | **~20%** (single-line, no tax/discount/currency) |
| Sales (order-to-cash workflow) | ~10% (invoicing only, no quote/order/delivery) |
| Purchasing (requisition-to-pay) | ~75% (strong, lives in Inventory module) |
| Inventory costing | ~70% (cost layers yes, landed cost no) |
| Multi-currency (GL level) | ~70% |
| Multi-currency (document level) | 0% |
| Multi-tenancy / SaaS | 0% |
| Discount Engine | 0% |
| Reporting / Financial Statements (frontend) | ~70% |
| Dashboards / KPIs | ~10% |

**Overall (module-weighted): roughly 55-60% of the architecture spec is implemented**, but that number is
generous — it counts breadth (51 controllers, 80+ entities) heavily. If instead you weight by
*transaction-document correctness* (the thing an actual accountant would need to trust before going
live — real invoices with lines, tax, discount, multi-currency), the honest number is closer to
**35-40%**, because the core revenue/expense documents are still single-line placeholders.

## 5. Suggested next priorities (in spec's own dependency order, §229)

1. Rebuild `SalesInvoice`/`PurchaseInvoice` as proper line-item aggregates with per-line tax and discount,
   wired to the existing `TaxCode`/`TaxGroup` engine.
2. Add a real Discount Engine (§42-43) — fixed/percentage, item/invoice-level, calculation order config.
3. Add `SalesOrder`/`Quotation`/`DeliveryNote` to complete Order-to-Cash.
4. Add Landed Cost allocation on Goods Receipt.
5. Decide multi-tenancy now, not later — introducing a `Tenant` layer above `Company` after hundreds of
   entities already reference `CompanyId` directly is exactly the "rewrite the financial core" scenario
   §230 says to avoid.
6. Build the CEO/CFO KPI dashboard — data sources for it already exist.

---
*Generated from a direct code audit (entities, controllers, doc-comments, git history) — not from commit
messages or self-reported status alone. Re-run this audit after major changes to keep it accurate.*
