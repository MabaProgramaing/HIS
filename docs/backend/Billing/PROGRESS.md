# Enterprise Financial ERP (Billing) — Implementation Progress

Tracks implementation of [`enterprise-financial-erp-master-architecture-prompt.md`](enterprise-financial-erp-master-architecture-prompt.md)
(identical copy at [`docs/frontend/his-billing/enterprise-financial-erp-master-architecture-prompt.md`](../../frontend/his-billing/enterprise-financial-erp-master-architecture-prompt.md)).
This single file is the canonical tracker for **both** sides — backend `Billing` domain/API and
frontend `his-billing` app — because the spec's own §229 "Sequence of Implementation" and Final
Instruction mandate building backend-first (Domain → Accounting Rules → Entities → Database →
Financial Events → Posting Engine → Workflows → APIs → UI), so UI work only starts once enough of
the backend sequence exists to build against.

Started: 2026-08-25.

## How to read this document

- The spec is 237 numbered sections (§1-§237) describing an SAP/Dynamics/Oracle-class enterprise
  financial & ERP core. §229 gives its own recommended engineering order (19 steps); §232 groups
  that into 5 phases. This tracker uses that same structure so status here maps directly back to
  spec section numbers.
- Status values: `Not Started` / `In Progress` / `Done`. A step is `Done` only once it's built,
  compiled, and covered by passing tests per the verification standard for this project — not
  once code "looks right".
- **Scope reality check**: as of the baseline below, nothing for Billing existed anywhere in this
  codebase — no backend domain code, no API, no GL/Chart of Accounts of any kind system-wide, and
  an empty placeholder frontend shell. This spec describes years of engineering work for a
  commercial-grade ERP. This tracker exists so that reality is visible at a glance across sessions,
  not to imply near-term completion.

## Baseline (2026-08-25, before this initiative)

Confirmed by direct codebase inventory:

- Backend: no `Billing` folder anywhere in `GreenLand.Domain`, `GreenLand.Application`,
  `GreenLand.Persistence`, or `GreenLand.API`. No Chart of Accounts, General Ledger, Journal Entry,
  Currency, Exchange Rate, or Tax entity exists **anywhere in the system**, not just outside
  Billing — confirmed by code comments on HR's `PayrollAccountMapping`/`PayrollJournalEntry`
  ("no Chart of Accounts entity exists anywhere in this build to foreign-key against" /
  "no GL/accounting system exists anywhere in this build to post into"). HR's
  `PayrollJournalEntry`/`PayrollJournalLine` is a payroll-scoped export artifact, not a real ledger.
- Frontend: `his-billing` has exactly one route (`HomePage`) whose body reads "This module's
  features are not built yet — this is the foundation shell." No feature folders, services,
  models, or API client code.

## Master roadmap — §229 Sequence of Implementation, grouped by §232 Phases

| # | Step (§229) | Key spec sections | Status |
|---|---|---|---|
| **Phase 1 — Financial Core** | | | |
| 1 | Domain Model (Financial Core) | §1-3 Accounting Philosophy, GL, JE Lifecycle | **In Progress** |
| 2 | Accounting Model | §1, §2, §6, §7, §8, §9, §11, §156-158 | **In Progress** — double-entry balance rule, JE lifecycle, and reversal-based correction now run for real through the API, not just domain unit tests; §6 Financial Statements now has its first report (Trial Balance), the rest (Balance Sheet, P&L, Cash Flow, etc.) still not started; §7-9 Dimensions/Cost/Profit Centers only partly built |
| 3 | Database Architecture | §93, §150, §219, §220 | **In Progress** — `billing` schema + all 9 tables (6 Step-1 + `ExchangeRates` + `BillingCostCenters` + `ProfitCenters`) migrated (see below) |
| 4 | Accounting Rules | §83-84, §114, §175 | **In Progress** — posting-account-only and active-account checks enforced on every line, plus real exchange-rate-based conversion for non-base-currency lines; §83's Accounting Rules Engine now real: a `PostingRule` configures which Debit/Credit/Tax accounts a business event posts to, resolved by `CreateSalesInvoiceCommand`/`CreatePurchaseInvoiceCommand` whenever a caller leaves an account unspecified (an explicit account always overrides it) -- admin-managed data instead of a hardcoded handler; §84 Posting Profiles (mapping by Customer Group/Item Category/Tax Code/Payment Method, so the same event resolves differently per transaction) and wiring the remaining auto-posting commands (payments, cheques, deposits, depreciation, ...) into the same engine are not part of this slice |
| 5 | Posting Engine | §85-88, §165-167, §172-174 | **In Progress** — Create/Submit/Approve/Post/Cancel/Reverse working end-to-end against the live API, period-closed gate enforced at Post time; §165-167's own Financial Events/Outbox Pattern is real and already load-bearing, not theoretical -- `InventoryCostToJournalHandler` subscribes to Inventory's own outbox-published `Inventory.Cost.Posted.v1` event and posts a real system Journal Entry via `PostSystemJournalEntryCommand` (no billing permission required of the triggering caller), guarded against redelivery by `IInboxGuard` (§166) and versioned by its own "v1" suffix (§167) -- this row previously read "no Financial Events/Outbox Pattern... only manual JE creation exists", which was stale the moment that Inventory-integration slice shipped (see Step 10's own row) and had simply not been corrected here. What is still genuinely missing: only Inventory triggers a posting this way today -- no other module (HR payroll, Pharmacy, ...) has its own event wired to this same pathway yet, and there is no generic "any module can define a posting rule for its own event" self-service mechanism, only this one purpose-built handler. **Synced from a parallel session:** §82/§176-177 recurring journals and journal templates are now built -- a `RecurringJournalTemplate` (balanced lines with dimensions) is a plain on-demand template without a frequency, or a real recurring journal with one (Daily/Weekly/Monthly/Quarterly/Yearly/every N days); a nightly Hangfire job generates every due occurrence, catching up after downtime, idempotent (§164) via a unique (template, occurrence) index on `RecurringJournalRun` |
| 6 | Financial Dimensions | §7, §8, §9 | **Done** — every dimension spec §7 lists now exists and is wired into `JournalEntryLine`, validated, and returned on reads: Cost Center (hierarchical) and Profit Center from before, plus Company, Branch, Department, Project, Business Unit, Employee (Billing's own, distinct from HR's), Sales Channel, Region, Contract and Custom Dimension, each its own reference table with its own admin CRUD (create, activate/deactivate, list) and permission pair, matching the Cost/Profit Center pattern exactly |
| 7 | Fiscal Periods | §4, §5, §116-119 | **In Progress** — full CRUD + lifecycle (Open/SoftClosed/Closed/Locked) working end-to-end (§4); `CloseFiscalYear` now performs real §117 Year-End Closing -- if the year has any Revenue/Expense activity, posts one Closing Journal Entry (Dr every Revenue account/Cr every Expense account to zero them, Dr/Cr the net difference to a caller-chosen Retained Earnings account) before marking the year Closed; §5 Opening Balances needs no separate mechanism since every balance is already derived live from full journal entry history rather than stored, so a closed year's cumulative figures are correct automatically ("New Fiscal Year Opening" from §117's own list). §118 Accruals lets a caller recognize an Expense/Revenue amount before the real invoice arrives (posts immediately, reversible once the invoice arrives); §119 Prepayments/§120 Financial Scheduling Engine let a caller distribute a lump-sum Prepaid Expense or Deferred Revenue across future periods via a schedule of lines, each recognized (posted) independently -- built minimally and inline rather than as the generic engine §120 could otherwise be read to require. §116's Period-End Closing Checklist is now real -- a `PeriodClosingChecklist` seeds a fiscal period with the exact twelve fixed tasks spec §116 lists, in order, each a pointer to the screen that already does the actual work (Bank Reconciliation, AR/AP Aging, Run Depreciation, Currency Revaluation, Tax Summary, Trial Balance, ...); the checklist itself performs none of them, only tracks that a person did, and refuses to check Period Close until every other task already is |
| 8 | Security / Audit | §55-64, §103, §192-195 | **In Progress** — 14 permissions exist across Accounts/Currencies/Fiscal Years/Fiscal Periods/Journal Entries, including maker-checker-style separation (`journal-entries:write` for drafting vs. `journal-entries:approve` for approve+post) and 2 distinct high-privilege Reopen permissions; Reopen actions write a real audit trail entry. §58's Creator-cannot-be-Approver rule is now actually enforced on Journal Entry approval (it always claimed to be, in its own doc comment, but nothing had ever checked it) -- the same segregation-of-duties check `PurchaseInvoice.OverrideMatch` already enforces for its own maker-checker pair. §55's full configurable multi-threshold Approval Workflow Engine is a separate, much larger undertaking -- a generic, data-driven Workflow engine already exists in this codebase (`WorkflowDefinition`/`WorkflowInstance`/`WorkflowApprovalPolicy`, with HR's own leave-approval flow migrated onto it on 2026-08-28), and wiring Billing's own documents into it as a new `WorkflowEntityType` is the natural path, not a bespoke Billing-only engine -- but that integration itself is substantial enough to deserve its own dedicated slice, not squeezed into this one. **Synced from a parallel session:** §59-61/§199 sensitive financial permissions are now separately grantable -- `billing:cost:view`, `billing:margin:view`, `billing:net-profit:view`, `billing:bank-balance:view`, `billing:reports:export`; a query holding such a figure returns it as `null` to a caller without the grant (income statement's net income, cash forecast's cash position/bank positions/projection, the dashboard) rather than refusing the whole report, and the CSV export filter refuses any billing export without `billing:reports:export` (audited as `billing.export`). No RBAC data-scoping (§60, by branch/department/project) yet |
| **Phase 2 — Sales + Purchasing + Inventory** | | | |
| 9 | AR / AP | §10-15, §78-81, §104 | **In Progress** — AR (Customer + Sales Invoice) and AP (Supplier + Purchase Invoice) both auto-posting, plus Customer/Supplier Payments settling invoices in full or in part (Draft→Posted→PartiallyPaid→Paid), across multiple invoices in one payment (spec §80 Payment Allocation, both directions), cancellable (reverses the journal entry, rolls back the invoices' paid amounts -- spec §79's `Cancelled` status), and payment-on-account/Supplier Advances now fully round-trip three ways -- record an advance with no invoice yet, apply its remaining credit against a real invoice, or refund the remaining credit back out as cash (spec §80, §14, §81's Customer/Supplier Refund), each posting its own balanced entry (spec §78 Payment Engine); AR/AP Aging (bucketed by days past due), Customer Credit Limit Enforcement (checked at invoice-post time), and Customer Credit Notes / Supplier Debit Notes (non-cash balance reductions, spec §10/§14, cancellable the same way payments are), and AR/AP Subledger-to-GL Reconciliation (spec §88, verified live at exactly zero difference across every posting this session ever made) now built; a payment cannot reuse a bank/wire reference or cheque number already recorded for the same customer or supplier (spec §102 Duplicate Payment; a cancelled payment frees its reference); a `PurchaseInvoice` can now also link to one of Inventory's own `PurchaseInvoiceReference` three-way-match records and clear the GRNI liability that record's receipt accrued (see Step 10's own row and the "GRNI Clearing" vertical slice below). **Synced from a parallel session (2026-09-24 to 2026-09-26, see "Vertical slices synced from a parallel session" below for detail):** both invoices are now real multi-line documents (`SalesInvoiceLine`/`PurchaseInvoiceLine`: item or service description, qty, price, discount, own revenue/expense account, tax code or group), posting a balanced entry grouped by account plus a `TaxTransaction` per taxed line -- the single-amount placeholder and "no line items/tax" gap this row used to list is closed; Customer Credit Notes / Supplier Debit Notes now reverse their proportional share (amount / invoice total) of every revenue/expense account *and* every tax transaction the invoice recorded, not just the balance (spec §184-185); a Credit Management Engine (§13, §124-125) checks exposure (outstanding + un-invoiced confirmed sales orders) at order submission/confirmation and invoice posting, with a configurable Warn/Block/Require-Approval action and an override permission. Still no Overpaid/Refunded status (spec §79 lists these but they're not modeled -- `SalesInvoice.ApplyPayment` still deliberately rejects overpayment), still single-currency invoices (spec §44-45, now the largest remaining document-side gap) |
| 10 | Inventory (accounting integration) | §22-27, §129-131, §190-191 | **In Progress** — a concurrent Inventory-side effort landed `InventoryPostingAccountMap` (facility-overridable GL account mapping by posting purpose) and `InventoryCostToJournalHandler` (a Billing-side handler reacting to Inventory's own `Inventory.Cost.Posted.v1` event, posting Dr Inventory Asset/Cr GRNI on receipt, Dr Consumption Expense/Cr Inventory Asset on issue); this session found and fixed two defects that had kept that bridge from ever actually firing in practice (see "Bug fixes" below) and built GRNI Clearing on top of it (see "Vertical slice" below). **Synced from a parallel session:** §131-132 Landed Cost is now built -- a `LandedCostAllocation` spreads shipping/customs/insurance/handling charges over a shipment's received lines by quantity, weight, value, volume or a custom factor, raising the receipt line's landed unit cost, the FIFO `InventoryCostLayer`, and the running average (charges are credited to GRNI or a posting-rule accrual, never AP directly; a receipt carrying landed cost can no longer be voided). §129-130's FIFO/Weighted-Average selection and Cycle Count variance posting still not built |
| 11 | Sales | §16-19, §124-125, §184 | **In Progress** — Price Lists (§17-18): named per-currency price lists with per-item tiers by minimum quantity and effective date range, resolving deterministically (highest qualifying tier, most recent among ties); the first Billing entity to reference Inventory's `Item` (read-only, no changes to Inventory itself). Sales Representatives (§19): salespeople with a flat commission rate, attributable to a `SalesInvoice` after the fact, with Revenue/Commission by Salesperson computed from actually-posted invoices for a fiscal period; Sales Targets/Target Achievement (§19) compares a `SalesTarget` for one salesperson/fiscal period against that exact same period's Revenue by Salesperson figure; Commission Rules (§19) let a salesperson optionally have tiered `CommissionRule`s (highest-qualifying revenue threshold wins, the same resolution Price Lists' own tiers already use) instead of their flat rate, backward-compatible for every salesperson with none; Sales Territories and Sales Teams (§19) are two independent, structurally identical reporting dimensions a salesperson can be assigned to after the fact -- neither nested under the other -- each with its own Performance rollup summing every assigned salesperson's actually-posted revenue for a fiscal period; Gross Profit by Salesperson not built (needs Inventory Valuation, spec §235.Q) is now the only unbuilt item spec §19 lists. **Synced from a parallel session:** §16's Quotation → Sales Order → Reservation → Delivery Note → Invoice pipeline is now built -- `Quotation` (Draft/Sent/Accepted/Rejected/Expired, numbered revisions), `SalesOrder` (Draft→Submitted→(PendingApproval)→Confirmed→Reserved→PartiallyDelivered→Delivered→Invoiced, status derived from per-line quantities, approval optionally routed through the generic Workflow engine), reservation via Inventory's own hard `StockReservation` (FEFO), and `DeliveryNote` issuing from the reservation first then Available stock; "Invoice from Delivery"/"Direct Invoice" draft a `SalesInvoice` through the normal path, re-priced by the Discount Engine and refused if pricing drifted from what was agreed unless explicitly accepted. Sales Returns (the rest of §16/§185) still not built |
| 12 | Purchasing | §20-21, §122-123, §185 | **In Progress** -- Inventory owns the front half of the purchasing workflow (`PurchaseRequisition`, quotations, `PurchaseOrder` and its approval, goods receipt, the three-way-match data and tolerances, supplier scorecard), so Billing deliberately builds none of it (a Billing-namespaced `PurchaseOrder` collided at compile time on 2026-08-28 and was reverted). What Billing owns is enforcement and the money side, now built: **§21 three-way-match enforcement** -- a purchase invoice linked to a goods receipt cannot post while the match has a quantity/price variance, is unmatched, or was keyed for a different sum than the captured supplier invoice, unless a person with `billing:purchase-invoices:override-match` (a different person from whoever created the invoice) accepts it with a recorded reason; tolerances come from the reference itself. **§122 procurement controls** -- a supplier can be Approved / On hold / Blacklisted (reason required); anything other than Approved blocks new invoices, posting of drafts, payments and advances. **§123 invoice accuracy** -- per supplier, the share of goods-received invoices that matched cleanly. **§102 duplicate supplier invoice** -- a purchase invoice can carry the number printed on the supplier's own invoice, and the same one (however punctuated) cannot be entered twice for a supplier while the first is live; a cancelled or voided one does not block its corrected replacement. **§54 budget control on invoice posting** -- posting a purchase invoice now meets the same year-to-date budget rule as a hand-posted entry (refused whole, left a Draft). **§122 purchase limit** -- a supplier can carry the most that may be owed to it at once; posting an invoice that would take what is owed (posted and part-paid balances plus the invoice) past it is refused. Outgoing cheques are budget-controlled too (issuing is a decision); recording an already-happened withdrawal or accrual deliberately is not. Not built: §20's RFQ/quotation comparison and PO approval on the Billing side (Inventory's), approval limits (a limit on what one person may approve -- needs a decision on where those limits live), and §185 purchase-return accounting beyond what the inventory bridge already does (receipt void/supplier return reverse GRNI) -- no automatic debit note from a supplier return |
| 13 | Cash / Bank | §28-35, §180-183 | **In Progress** — `BankAccount` subledger (linked to an active, posting, cash-flagged GL `Account`, mirroring how Customer/Supplier sit above AR/AP) plus Deposit/Withdrawal/Transfer, each auto-posting its own Journal Entry (spec §30-31); Bank Reconciliation (§34) matches one or more transactions against a manually-entered statement line (one-to-many, their combined signed amount must equal the line's own amount) and computes the standard adjusted-balance formula; Petty Cash (§29) is a full imprest cycle -- Fund/Expense/Replenish/Settle, with Expense deliberately posting nothing to the GL until a Replenishment reimburses it; Cheques (§33) now support both directions with a shared lifecycle (Recorded/Deposited/Cleared/Bounced/Cancelled) -- Outgoing posts at issuance, Incoming only at Deposit, and Bounce/Cancel reverse whatever was actually posted; Bank Statement Import (§35) bulk-imports CSV or Excel (.xlsx) files through an extensible `IBankStatementParser` abstraction (multiple parsers registered, resolved by a `Format` field), reusing the exact same statement-line validation the manual-entry path already uses, all-or-nothing; Cash Forecast (§32 Treasury) reports current cash position across bank accounts plus a forward-looking forecast bucketing every open Sales/Purchase Invoice balance by days until due, the mirror of AR/AP Aging's own backward-looking buckets, with a 30/60/90-day projected position; OFX/QIF/live Bank API import are spec-listed, not built (each a further `IBankStatementParser` implementation the same way Excel was added) |
| **Phase 3 — Advanced Finance** | | | |
| 14 | Tax | §39-41 | **In Progress** — `TaxCode` holds a named rate effective over a date range (§39 Tax Codes/Tax Effective Dates); recording a `TaxTransaction` posts just the tax portion of a transaction whose taxable base is assumed already posted elsewhere, immediately, as either Output tax (collected on a sale, a liability) or Input tax (paid on a purchase, reclaimable); Tax Summary (§41) reports Total Output/Input Tax and Net Tax Payable cumulative from the fiscal year's start, and Tax Reconciliation (§41) compares what the Tax module believes it posted per account against that account's real cumulative GL balance, verified live to catch a real injected discrepancy and confirmed clean afterward; `TaxGroup` (§39 Multiple/Compound Taxes, Tax Groups) bundles several tax codes applied together, each posting its own Journal Entry (so Tax Reconciliation still resolves one account per member) with optional compounding (a later member's tax computed on the base plus every earlier compound member's tax). **Synced from a parallel session:** the Tax Engine is now wired into real invoice lines (tax accounts resolved from the posting rule's own `TaxAccountId` or an explicit override, `TaxTransaction` stores its own tax account and the invoice line it was charged on); a zero-rated line now records a `TaxTransaction` with zero tax (previously unrepresentable, since the entity only held positive tax) so the tax summary reports taxable and zero-rated totals separately; a credit/debit note now reverses its proportional share of every tax transaction the original invoice recorded, posted back to the same tax account. §39's Withholding Tax, Reverse Charge, and Tax Rules not modeled, §40's Country/Company/Branch/Customer/Supplier/Item/Item Category/Transaction Type configurability not modeled (only Tax Date is) |
| 15 | Assets (Fixed Assets) | §36-38 | **In Progress** — Fixed Asset Register with four depreciation methods (§38): straight-line, declining balance (150%), double declining balance (200%) and units of production, all through one calculator that never takes an asset below its residual value (the declining methods switch to straight-line over the remaining months, so the asset reaches its residual value exactly at the end of its life); registering an asset posts nothing (acquisition assumed already recorded elsewhere), `RunDepreciation` posts Dr Depreciation Expense/Cr Accumulated Depreciation each period (clamped to the residual value on the final run), `Dispose` writes the asset off the books entirely with no proceeds (Write-Off); `Sell` books real sale proceeds plus a Dr/Cr gain-or-loss plug against net book value; `RecordAssetImpairment` posts a one-off write-down (Dr Impairment Loss/Cr Accumulated Depreciation, the same contra-asset account depreciation uses) without disposing the asset, feeding back into `RunDepreciation`'s own remaining-depreciable clamp; `TransferFixedAsset` reassigns the asset's current Cost Center after the fact (a location change only, nothing posts to the GL, no separate transfer-history ledger); `RevalueFixedAsset` adjusts the asset's carrying value up or down by directly mutating `AcquisitionCost` (Dr/Cr the asset's own cost account against a caller-chosen Revaluation Adjustment account), with `MonthlyDepreciationAmount`/`NetBookValue` and `RunDepreciation`'s own clamp all recalculating automatically since they already read `AcquisitionCost` live rather than a cached value; `SplitFixedAsset` divides an Active asset with no depreciation/impairment/revaluation history yet into two or more independently-tracked children (each inheriting the original's GL accounts, acquisition date, and cost center; the parts' costs must sum exactly to the original's own cost; the original becomes Disposed); `MergeFixedAssets` combines two or more such assets the other way (sources must share all three GL accounts; the merged asset's cost is the sources' costs summed, each source becomes Disposed) -- both post no Journal Entry since the total booked value is unchanged. Every spec §37 Asset Operation is now covered; §36's Asset Categories and Asset Classes now exist as their own reference entities (a class always belongs to one category), set on `FixedAsset` at registration -- a class alone is enough, its own category filled in automatically -- and validated against each other (a class from a different category than the one also specified is refused); not yet wired into `SplitFixedAsset`/`MergeFixedAssets`, which still don't propagate them to the assets they create |
| 16 | Budget | §51-54 | **In Progress** — a `Budget` holds monthly per-account (optionally per-cost-center, department, branch and/or project) planned amounts via `BudgetLine`, at three versions (§52): `Original` (fixed once approved), `Revised` (replaces the budget it revises for control and reporting, copying its lines as a starting point) and `Forecast` (an estimate that never controls spending, also copied from a source); Latest Estimate and Scenario A/B not modeled -- the spec lists them alongside Forecast with no described difference, and Forecast already covers "an estimate that isn't the plan"; Budget vs Actual (§53) compares budgeted-to-date against real posted GL activity, both cumulative from the fiscal year's start through a selected period, with variance $ and %, drill-down (one row per account/cost-center/department/branch/project combination), and period comparison (call again with a different period) all satisfied; Budget Control (§54) blocks `PostJournalEntryCommand` when posting would push a budgeted account/dimension-scope combination past its fiscal-year-to-date budgeted amount, summed across every *controlling* budget that targets it -- a revision replaces the budget it revises rather than adding to it, and a forecast is never summed -- and applied to purchase invoice posting and outgoing cheques as well as hand-posted entries; warning and requiring-approval (the spec's other two listed modes) not built, and the other auto-posting commands (deposits, payments, accruals, ...) are deliberately not gated, since they record what has already happened |
| **Phase 4 — Analytics + Automation** | | | |
| 17 | Reporting | §68-77, §196-203 | **In Progress** — five of spec §6's Financial Statements now exist: Trial Balance, Balance Sheet, Income Statement, Cash Flow Statement (direct method), and Statement of Changes in Equity, correctly counting Posted and Reversed entries while excluding Cancelled ones, sharing a common `PeriodToDateActivity` calculator with two scopes -- `ComputeAsync` (fiscal-year-to-date, correct for temporary Revenue/Expense accounts) and `ComputeSinceInceptionAsync` (across every fiscal year up through the selected period, correct for permanent Asset/Liability/Equity accounts, which carry forward regardless of the fiscal-year boundary); also AR/AP Aging and AR/AP Subledger-to-GL Reconciliation (spec §12, §88), both point-in-time snapshots rather than fiscal-period-scoped. Balance Sheet now balances across fiscal-year boundaries too: Assets/Liabilities/Equity use the since-inception scope, and its computed "Current Year Earnings" line (Revenue minus Expense, also since-inception rather than fiscal-year-scoped, so an earlier still-Open year's own unclosed income still surfaces correctly even from a later year's own report) is what makes Assets = Liabilities + Equity hold before `CloseFiscalYear` posts its real Closing Journal Entry -- once it does, the line naturally reads zero, no branching on any fiscal year's status needed. Cash Flow's `BeginningCash` also now carries forward for real the same way (every prior fiscal year's own cash activity, summed live, not a stored opening balance) so `EndingCash` matches the true cumulative cash position. All five Financial Statements now verified live against two real fiscal years of this session's own accumulated data, including the specific case of an earlier fiscal year left deliberately un-closed: Trial Balance now uses the since-inception scope uniformly across every account type (its own debit-equals-credit check needs one consistent scope for the whole entry, not a per-account-type split), and Statement of Changes in Equity's own per-Equity-account `BeginningBalance` is now a real since-a-specific-date figure (`PeriodToDateActivity.ComputeTotalsBeforeDateAsync`, the same building block Cash Flow's own `BeginningCash` now shares after being refactored out of its own private helper) rather than the hardcoded zero it started as; `PeriodActivity` there stays correctly scoped to just the selected fiscal year, since that is the entire point of a "changes during the year" statement. **Synced from a parallel session:** §74-77/§201-203 now have a real CEO/CFO dashboard (`/dashboard`) -- one read-only query (no new read model) aggregating the posted ledger plus open invoice subledgers into year-to-date Revenue/Expenses/Cost of Sales/Gross Profit/Net Profit/Receivables/Payables/Cash tiles, 12-month trend charts, top customers/suppliers, AR/AP aging, budget vs actual, and health ratios (current/quick ratio, working capital, gross/net margin, DSO, DPO, overdue AR/AP %); every tile links back to the report it's drawn from; cost/margin/net-profit/cash figures are masked for viewers without the §61 sensitive-permission grants. Drill-down still stops at the report (not account → journal → source document); no branch/department/product cuts or inventory KPIs; the rest of §68-77's broader Reporting Engine not started |
| **Phase 5 — Enterprise Extensions** | | | |
| 18 | UI | §138-140 | **In Progress** — 37 routed pages across 27 feature folders in `frontend/his-billing`: every accounting area built so far has a real screen (GL, AR/AP, payments, bank/petty cash/cheques, price lists, sales performance, fixed assets, budgets, accruals/prepaid schedules, tax) plus 11 report pages (Trial Balance, Balance Sheet, Income Statement, Cash Flow, Changes in Equity, AR/AP Aging, AR/AP/Tax Reconciliation, Cash Forecast). (This row previously read "seven real screens" and had simply not been kept in sync as slices shipped.) No dashboards and no generic report builder |
| 19 | Integrations | §95-101, §208-210 | **In Progress** -- **§99 client applications and API keys** and **§98 webhooks are built.** An external system (POS, e-commerce, bank feed) is a `ClientApplication` holding scopes and authenticates with an `X-Api-Key` header. Keys are 256-bit random, stored only as a SHA-256 hash with a public prefix, shown once at issue; they can be issued with an expiry, **rotated** (old key keeps working for a chosen grace window, never longer than it already would) and **revoked** (reason required, immediate); deactivating the application kills all its keys at once. Scopes are an allowlist of Billing permissions that excludes every approve / reverse / reopen / override-match / set-status / cancel permission, and a key is refused outright anywhere outside `/billing`. Every issue/rotate/revoke/scope change and every rejected key is audited. **Webhooks:** Billing facts (sales invoice posted / paid, customer payment received, purchase invoice posted, supplier payment made) go through the outbox to a fan-out that queues one signed delivery per subscription, in the same transaction as the change, so a slow or dead receiver can never hold up posting; a background worker delivers with backoff (1m, 5m, 30m, 2h, 6h) and parks a delivery after 6 attempts for a person to retry. An application is only told about data its scopes let it read, and only while active. HMAC-SHA256 signed with a secret that is derived, not stored, and shown once; https-only with a server-side-request-forgery guard checked both when saved and at connect time. Delivery history is pruned automatically (daily, plus an on-demand endpoint) once a delivery is old enough nobody would still be looking at it -- 30 days for a success, 90 for a parked failure -- so the table stays bounded. **In-app alerts (§100):** an Alerts page and navigation badge, worked out from live data on each request (so an alert vanishes the moment its cause is dealt with): overdue sales invoices, supplier payments due within 7 days or overdue, cheques reaching their date, customers over their credit limit, journal entries waiting for approval, and inventory movements that never reached the ledger; each section only shown to someone who could open the records behind it. **Access limits:** per application, an IP allow-list (addresses or CIDR ranges, IPv4 and IPv6; blank means anywhere) and a requests-a-minute limit shared by all its keys (default 600). Admin UI: Integrations, Webhooks, Alerts and Notifications pages. **Notification engine (§101, everything that needs no outside account):** a daily 06:00 run (and a "Check now" button) tells each person about the alerts their permissions let them see, once a day per channel, in English or Arabic, on the channels they chose -- in-app (on by default) and email (through the existing mail service), with SMS / WhatsApp / push built as pluggable ports that say "no provider configured" until an account is registered. A per-person inbox and preferences page. **Not built:** the final hop of SMS, WhatsApp and push (needs a provider account and credentials), admin-editable templates (the wording is built in, Ar/En), alerts for budget exceeded / large discount / suspicious transaction / payment failed (no data behind them yet), the §98 events that need data Billing does not own (PO approved, stock low), OAuth, §208-210 |

Cross-cutting concerns that apply across *every* step above, per spec (not a single step to
"finish" and move past): Multi-Currency (§44-46, **mostly done** — real `ExchangeRate` lookup and
conversion runs on every Journal Entry line, and §46's Period-End Currency Revaluation posts a
real Unrealized FX Gain or Loss for any account's own foreign-currency exposure, see the vertical
slice below; a customer/supplier advance settling an invoice in the same currency, or refunded later,
realizes its own exchange gain/loss the same way a payment already did (2026-09-27, see
"multi-currency leftovers" below) -- receivables/payables price at their own buying/selling rate
rather than the average; every §44 currency role (Base, Transaction, Reporting, Customer, Supplier,
Bank Account) now exists, Reporting Currency closed 2026-09-28. Genuinely left: §45's Daily Rate/API
Rate as an *automated* external feed -- only Manual entry and the effective-dated stored rate lookup
exist, no scheduled fetch job or third-party rate API integration), Multi-Company/Consolidation (§47-50),
Idempotency/Concurrency (§89-91), Master Data Management (§105-111), Business Document State Machines (§112),
Validation Engine (§113), Reference System (§159), Change History
(§161), Background Jobs/Outbox (§162-167), API Versioning (§168), Error Handling (§169-171), CQRS
Readiness (§152), DDD (§153).

**Discount Engine (§42-43) is now done** -- synced from a parallel session, see "Vertical slices synced
from a parallel session" below: `DiscountRuleSet`/`DiscountRule` cover all 15 spec-listed discount
kinds (Fixed/%, Line/Item/Invoice stage, Customer/Group/Supplier/Quantity/Volume/Wholesale/Seasonal/
Promotion/Coupon/Contract), and `DiscountCalculationPolicy` makes §43's calculation order (and the
tax-before/after-discount choice) admin-editable configuration rather than a hardcoded order.

**Money/DB Precision & Rounding (§92-94) is now done** -- synced from the same parallel session: a
`RoundingPolicy` (one admin-edited row) names a rounding rule (decimals + method) per figure kind
(pricing, line/invoice discounts, tax, exchange rates, currency conversion), read by the Discount
Engine, tax resolver, `JournalEntryBuilder`, and currency revaluation; no row reproduces the prior
hardcoded behavior exactly.

**Reconciliation Center (§115) is now done** -- see the vertical slice below: one dashboard combining
AR, AP, Tax, and (new) Fixed Asset subledger-to-GL reconciliation, plus the (new) global Bank
unreconciled figure. Inventory's own reconciliation difference, spec §115's sixth bullet, has no
section there -- Inventory owns that workflow entirely, the same boundary the Period Closing
Checklist's own Inventory tasks already draw.

**Document Numbering (§65-67) is partly done** -- see the vertical slice below: Sales and Purchase
Invoice now get real sequential numbers (`INV-2026-000001`) scoped by fiscal year, replacing the
`$"INV-{date}-{id-suffix}"` string every document-creating handler in this module used before.
**Synced from a parallel session:** `NumberingDocumentType` was extended to cover the Order-to-Cash
documents too (`Quotation`, `SalesOrder`, `DeliveryNote`), so every document a customer is actually
handed carries a real sequential number, not just the invoice. Every other, purely internal document
type (Journal Entries, Payments, Cheques, Bank Transactions, Petty Cash, Prepaid Schedules, Accruals,
Fixed Asset operations, Credit/Debit Notes) still uses the same ad-hoc string; retrofitting them was
deliberately left for a later pass rather than one large, harder-to-review sweep across the entire
module, and none of them are externally visible to a customer/supplier/tax authority the way an
invoice, quotation, order, or delivery note is.

## Final Required Deliverables (§235 A-Z)

The spec's own most concrete checklist — what "done" looks like for the *architecture*, separate
from writing every line of code:

- [ ] A. Complete Module Map
- [ ] B. Domain Model
- [ ] C. Database Schema
- [ ] D. Accounting Architecture
- [ ] E. Posting Rules
- [ ] F. Financial Events
- [ ] G. State Machines
- [ ] H. Security Architecture
- [ ] I. Audit Architecture
- [ ] J. Approval Workflow Architecture
- [ ] K. Reporting Architecture
- [ ] L. API Architecture
- [ ] M. Concurrency Strategy
- [ ] N. Idempotency Strategy
- [ ] O. Multi-Tenant Strategy
- [ ] P. Multi-Currency Strategy
- [ ] Q. Inventory Valuation Architecture
- [ ] R. Tax Engine
- [ ] S. Discount Engine
- [ ] T. Document Numbering
- [ ] U. Reconciliation Engine
- [ ] V. Background Processing
- [ ] W. Integration Architecture
- [ ] X. Testing Strategy
- [ ] Y. Deployment Strategy
- [ ] Z. Implementation Roadmap

## Step 1 detail — Domain Model (Financial Core)

What exists now, backend `src/Core/GreenLand.Domain/Entities/Billing/`:

- [x] `AccountType` (§2) — Asset/Liability/Equity/Revenue/Expense
- [x] `NormalBalance` (§1) — derived on `Account`, never stored redundantly
- [x] `Account` (§2) — hierarchical Chart of Accounts via `ParentAccountId`; posting vs.
      non-posting/header accounts
- [x] `Currency` (§44) — ISO 4217 code, decimal places, single base-currency flag
- [x] `FiscalYear` (§4) — Open/Closed/Locked lifecycle, high-privilege Reopen
- [x] `FiscalPeriod` (§4) — Open/SoftClosed/Closed/Locked lifecycle, `CanAcceptPostings` gate
- [x] `JournalEntry` (§1-3) — Draft/PendingApproval/Approved/Posted/Reversed/Cancelled lifecycle;
      balance invariant enforced in base currency before Post; reversal-based correction via
      `CreateReversal` (§157-158); source-document traceability fields (§87)
- [x] `JournalEntryLine` (§1-2, §44) — exactly-one-side debit/credit invariant; transaction currency
      + base currency amounts carried separately for multi-currency (§44-46)
- Tests: `backend/tests/GreenLand.Domain.Tests/Entities/Billing/` — 30 tests covering the balance
  invariant, full lifecycle, reversal, period lock gating, and account hierarchy. All passing;
  full domain suite (305 tests) green; `GreenLand.Domain` and `GreenLand.Application` build clean.

Explicitly **not yet done** (do not read the above as "GL is done" — see §231 No Simplification
Rule, this is one slice of Step 1, not all of it):

- [ ] Financial Dimensions on `JournalEntryLine` (§7: Company/Branch/Department/Cost Center/Profit
      Center/Project/... — none of those dimension entities exist yet)
- [ ] Cost Centers (§8) / Profit Centers (§9) entities
- [ ] Money value object / configurable rounding engine (§92-94) — lines currently use plain
      `decimal`, matching this codebase's existing convention (see HR's `PayrollJournalLine`), but
      the spec's Rounding Engine and per-currency decimal-precision configuration are not built
- [ ] EF Core configuration + migration (no `Billing` schema exists in the database yet — nothing
      here is persisted)
- [ ] Application layer (no commands/queries, no posting-engine service, no account-lookup
      validation that a `JournalEntryLine.AccountId` is actually a posting account)
- [ ] API controllers (no `Billing` controller folder exists)
- [ ] Company/Branch (§47-48) scoping on any of the above (Multi-Company is called out as
      foundational, not deferrable, in §231/§237 — will need to land before or alongside AR/AP)

## Vertical slices done end-to-end: Accounts, Currencies, Fiscal Years/Periods

Rather than complete every layer for the whole GL before showing anything, full slices were taken
top-to-bottom through all the layers Step 1-3 span, for 3 of the 6 Step-1 entities:

- **Persistence**: `Configurations/Billing/*Configuration.cs` for all 6 Step-1 entities; migration
  `20260825110727_AddBillingFinancialCore` creates the `billing` schema and all 6 tables, applied
  to the local dev database.
- **Application**: `Features/Billing/{Accounts,Currencies,FiscalYears,FiscalPeriods}/` —
  create/list for all three, plus lifecycle commands: `SetAccountActive`; `SetCurrencyActive`
  (rejects a second base currency rather than silently reassigning the flag, per spec §157);
  `Close/Lock/ReopenFiscalYear` and `SoftClose/Close/Lock/ReopenFiscalPeriod` (mirroring
  `PurchaseOrder`'s Submit/Approve/Cancel command-per-verb pattern). Every `Reopen*` command uses
  a **distinct** `*:reopen` permission from the routine `*:write` one, and writes a real
  `AuditEvent` row — spec §4 calls reopening a closed period/year out explicitly as a
  high-privilege, audited action, not something the routine write permission should cover.
- **API**: `Controllers/Billing/{AccountsController,CurrenciesController,FiscalYearsController}` —
  `FiscalYearsController` nests `.../fiscal-years/{id}/periods/...` for periods, mirroring
  `WarehouseLocationsController`'s nested-under-parent routing.
- **Permissions**: 10 total — `billing:accounts:{read,write}`, `billing:currencies:{read,write}`,
  `billing:fiscal-years:{read,write,reopen}`, `billing:fiscal-periods:{read,write,reopen}`.
- **Frontend**: `his-billing` now has 3 real screens — Chart of Accounts, Currencies, and a
  Fiscal Years & Periods master/detail page (select a year to manage its periods) — each reachable
  from the module nav.

**Not** part of these slices: `JournalEntry`/`JournalEntryLine` still have tables and domain logic
but no application layer, API, or UI (there's still no way to create or post a journal entry
through the app), the posting engine, financial dimensions, and everything in Steps 4+.

## Vertical slice done end-to-end: Journal Entries (the posting engine)

The fourth slice, and the first to actually touch Step 4-5 (Accounting Rules / Posting Engine)
rather than just master data:

- **Application**: `Features/Billing/JournalEntries/` — `CreateJournalEntry` (batch-creates a Draft
  with all its lines in one call, like `PurchaseOrder`'s `CreatePurchaseOrder`, not one `AddLine`
  call per line); `SubmitJournalEntryForApproval`, `ApproveJournalEntry`, `PostJournalEntry`,
  `CancelJournalEntry`, `ReverseJournalEntry`; `ListJournalEntries`/`GetJournalEntryById`.
- **Accounting rules actually enforced now, not just modeled**: every line's account must exist,
  be `IsActive`, and be a posting (not header) account -- exactly the gap called out as "not yet
  done" after the Step 1 domain-only slice. Every line's currency must be the configured base
  currency; anything else is rejected with a clear "exchange rate engine not built yet" error
  (spec §231 No Simplification Rule -- flagged, not silently accepted as if it worked). The
  fiscal-period-accepts-postings gate (spec §116-117) is checked at **Post** time, not at
  Draft/Submit/Approve time, since the period could be closed by someone else in between.
- **Reversal is auto-posted, not left as another Draft**: `ReverseJournalEntry` builds the
  debit/credit-swapped mirror via `JournalEntry.CreateReversal`, then drives it straight through
  Submit → Approve → Post in the same handler call and marks the original Reversed -- a design
  choice (documented in the handler) that a system-generated correcting entry mirroring an
  already-balanced Posted original doesn't need a human to re-review it line by line the way a
  novel entry does.
- **Permissions**: 4 more — `billing:journal-entries:{read,write,approve,reverse}`, with `approve`
  kept distinct from `write` specifically so the person drafting an entry isn't necessarily the one
  who can approve/post it (maker-checker, spec §58).
- **API**: `Controllers/Billing/JournalEntriesController` — full CRUD + `/submit`, `/approve`,
  `/post`, `/cancel`, `/reverse`.
- **Frontend**: a Journal Entries screen with a dynamic line-item form (add/remove rows, live
  running debit/credit totals with an unbalanced warning) and per-status lifecycle action buttons
  in the list (Submit/Approve/Post/Cancel/Reverse), reachable from the module nav.

**Not** part of this slice (at the time it was written; the exchange rate engine below closes one
of these): financial dimensions on lines, the exchange rate engine (non-base currencies were
rejected, not converted), a configurable Accounting Rules Engine / Posting Profiles (today's rules
are hardcoded in `CreateJournalEntryCommandHandler`, not data-driven per spec §83-84), and
Financial Events / Event Outbox (spec §165-167) — no other module can trigger a posting yet,
only a human manually creating a Journal Entry through this screen or the API directly.

## Vertical slice done end-to-end: Exchange Rates (multi-currency posting)

The fifth slice, closing the "non-base currencies are rejected" gap called out above.

- **Domain**: `ExchangeRate` (`CurrencyCode`, `Rate`, `EffectiveDate`, `Source`) — never edited or
  deleted once recorded (spec §157); correcting a rate means adding a new one with a later
  effective date, enforced by a unique `(CurrencyCode, EffectiveDate)` index rather than allowing
  a second row to silently overwrite the lookup for that date.
- **`CreateJournalEntryCommandHandler` now converts instead of rejecting**: for each non-base
  currency used on a line, it looks up the rate effective on or before the entry's date (an
  "as-of" lookup, not just "the latest rate," so a back-dated entry uses the rate that was
  actually in force then) and computes the base-currency debit/credit from it, rounded to the
  base currency's own decimal places. A currency with no rate effective by that date is still
  rejected, now with a specific "no exchange rate for X effective on or before Y" error instead of
  a blanket "unsupported currency."
- **API**: `Controllers/Billing/ExchangeRatesController` — `GET/POST /api/v1/billing/exchange-rates`.
- **Permissions**: `billing:exchange-rates:{read,write}`.
- **Frontend**: an Exchange Rates screen (list + create form, non-base currencies only in the
  picker); the Journal Entry line form now has a per-line currency dropdown instead of being
  hardcoded to the base currency, with the page's descriptive copy updated to match (previously
  claimed "only base-currency lines" are accepted, which was true then and is stale now).

**Not** part of this slice: FX gain/loss (realized or unrealized, spec §46), period-end currency
revaluation, buy/sell/average rate variants (only a single `Rate` per currency/date exists), and
still no configurable Rounding Engine (spec §94) — rounding is a fixed `MidpointRounding.AwayFromZero`
call in the handler, not a configurable policy.

## Vertical slice done end-to-end: Period-End Currency Revaluation (spec §46)

Closes the "FX gain/loss / period-end revaluation" gap the Exchange Rates slice above deliberately
left open, and flagged as the next candidate across many session logs since. Revalues one account's
own foreign-currency exposure against the current exchange rate and posts the Debit-minus-Credit
change as an Unrealized FX Gain or Loss -- the standard month-end close procedure for a Balance
Sheet account carrying a real foreign-currency balance (a foreign bank account, a foreign loan
booked via a manual Journal Entry, ...).

- **Scoped to the concrete, GL-native half of spec §46** -- Unrealized Gain, Unrealized Loss, and
  Period-End Currency Revaluation. **Not** part of this slice: *Realized* FX Gain/Loss, which in a
  real accounting system arises when a foreign-currency-denominated AR/AP invoice is settled at a
  different rate than it was booked. Sales/Purchase Invoice and Customer/Supplier Payment carry no
  currency field at all in this codebase today (every one of them is base-currency only) -- adding
  one would be a genuine architecture decision touching invoice creation, payment matching, Budget
  Control, Aging, and three-way-match all at once, not a pure addition, so it was deliberately not
  guessed at here.
- **`CurrencyRevaluationEntry`** (mirrors `DepreciationEntry`'s own "one immutable row per run"
  shape): records `AccountId`, `CurrencyCode`, `PeriodEndDate`, the foreign balance revalued, the
  rate used, and the signed `AdjustmentAmount` actually posted. A unique index on
  `(AccountId, CurrencyCode, PeriodEndDate)` blocks re-running the same combination twice, the same
  guard `RunDepreciationCommandHandler` already uses per `(FixedAssetId, PeriodEndDate)`.
- **A later run nets against every prior one, not the original booking** -- the load-bearing
  correctness property, proven by a dedicated regression test. `CurrentBookedBase` is the real
  transaction lines' own base-currency total *plus* the running sum of every past
  `AdjustmentAmount` for that (account, currency) pair; a prior revaluation is booked purely in the
  base currency (it isn't a real currency movement) so it never shows up again as foreign-currency
  activity, and would otherwise be double-counted or ignored by the next run.
- **One universal sign rule, no branching on the account's own Debit-normal/Credit-normal type** --
  every balance here is Debit-minus-Credit (the same convention `GetTaxReconciliationQueryHandler`
  already established); a positive adjustment always means Debit the account / Credit the Gain
  account, and negative always the reverse, and this is independently correct for both a
  Debit-normal account (an asset genuinely became more valuable -- a gain) and a Credit-normal one
  (a liability genuinely became cheaper to settle in base-currency terms -- also a gain), so
  `Account.NormalBalance` never needs to be consulted.
- **A run that finds nothing to adjust is rejected**, not silently skipped -- `CurrencyRevaluation
  .NoAdjustmentNeeded` -- so the revaluation history table only ever holds real postings, mirroring
  how `RunDepreciationCommandHandler` rejects rather than no-ops a fully-depreciated asset.
- **API**: `Controllers/Billing/CurrencyRevaluationsController` — `GET/POST /api/v1/billing/currency-revaluations`.
- **Permissions**: `billing:currency-revaluation:{read,write}` (new, not folded into the existing
  Exchange Rates permission pair, matching how every other named sub-feature this session has
  gotten its own pair).
- **Frontend**: a new Currency Revaluation screen (run form -- account, currency, fiscal period,
  period end date, and separate Gain/Loss accounts -- plus a history table tagging each run Gain or
  Loss), linked from the nav next to Exchange Rates.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- 5 new
  `CurrencyRevaluationLifecycleTests` (a rate strengthening from 1.10 to 1.20 posts a +100 Gain;
  re-running the identical period end is rejected; a second period's rate then weakening to 1.05
  nets against the running total -- 1100 booked + 100 prior gain = 1200, so the correct loss is 150,
  not 50 against the original 1100 booking; an unchanged rate is rejected as nothing to revalue; the
  base currency itself is rejected outright). Migration `AddCurrencyRevaluationEntries` (one new
  table) applied to the live database. `nx run his-billing:build:production` clean, new
  `currency-revaluation-list-page` lazy chunk. Full Application regression suite: 2672/2673 passing
  (the one pre-existing, already-flagged EMR seed-coverage failure, unrelated). Live end-to-end
  against the running API: created a real foreign-currency posting account, posted a real manual
  Journal Entry booking 1000 units of a test currency at 1.10 (1100 base), recorded a period-end
  rate of 1.25, ran the revaluation and confirmed it posted exactly Dr the account 150 / Cr an
  Unrealized Gain account 150 (1000 x 1.25 = 1250 target vs 1100 booked), confirmed re-running the
  same period end was rejected as a duplicate, and confirmed the revaluation history endpoint
  reported the one run with its exact +150 adjustment -- then deactivated the test account, gain/
  loss accounts, and currency afterward (the two posted Journal Entries themselves are immutable
  ledger records, left in place by design, the same as every other posted transaction in this
  codebase). Confirmed the identical history rendering correctly in a real browser session at
  `localhost:8090/billing/currency-revaluation` after logging in as `admin`.

## Vertical slice done end-to-end: Period-End Closing Checklist (spec §116)

Closes the one remaining gap the Fiscal Periods step's own row had flagged since it was written:
spec §116's Period-End Closing Checklist -- the broader procedural month-end workflow across Bank
Rec/AR/AP/Inventory/Depreciation/Accruals/Prepayments/FX/Tax/Trial Balance review, distinct from the
GL mechanics those individual screens already perform. Every one of those eleven underlying
procedures already existed by the time this slice started (the last of them, FX Revaluation, shipped
immediately before this one); this slice's whole job is tying them together into one trackable list.

- **The checklist performs none of the underlying work itself** -- it is deliberately a thin
  tracking layer, not a re-implementation of Bank Reconciliation, Depreciation, or any of the other
  eleven screens. Checking a task off only records that a person went and did it (who, when, and an
  optional note); the actual work still happens on that task's own dedicated screen, exactly as spec
  §116 frames it ("a Workflow or Checklist", not "an engine that performs the close").
- **`PeriodClosingChecklist`/`PeriodClosingChecklistItem`** (mirrors `TaxGroup`/`TaxGroupMember`'s
  owned-collection shape): one checklist per fiscal period (`CreateForPeriod` seeds exactly the
  twelve fixed tasks spec §116 lists, in that order, all uncompleted) -- a unique index on
  `FiscalPeriodId` blocks a second checklist for the same period, the same guard `TaxGroup.Code`'s
  own uniqueness provides at the database level.
- **`PeriodClosingTaskType.PeriodClose` is gated behind every other task** -- `CompleteItem` refuses
  it while any sibling task is still open, so a real closing procedure can't be short-circuited by
  jumping straight to the last step. It still doesn't perform the close itself; a person does that
  afterward with the existing Fiscal Period Soft-Close/Close actions this codebase already had.
- **Reopening is gated the other way**: reopening any earlier task while Period Close is already
  checked is refused first (it would leave "everything is done" standing on a task that no longer
  is) -- `PeriodClose` must be reopened before an earlier task can be.
- **Named "PeriodClosing" as the feature folder, not "PeriodClosingChecklist"** -- a folder (and so
  namespace segment) with the exact same name as the domain type it contains risks the same class of
  problem this session's own `PurchaseOrder` naming collision caused on 2026-08-28, so it was
  side-stepped from the start rather than hit and fixed after the fact.
- **`InventoryValuation`/`InventoryReconciliation` point outside Billing entirely** -- Inventory owns
  both (the same "Billing enforces, Inventory owns the workflow" boundary the Purchasing step already
  draws), so their checklist entries have no linked screen in this frontend, only the task itself to
  check off once a person has gone and verified them wherever Inventory exposes that.
- **API**: `Controllers/Billing/PeriodClosingChecklistsController` — `GET/POST /api/v1/billing/period-closing-checklists`, `PUT .../{id}/items/{taskType}/complete`, `PUT .../{id}/items/{taskType}/reopen`.
- **Permissions**: `billing:period-closing-checklist:{read,write}` (new pair).
- **Frontend**: a new Period Closing Checklist screen -- a fiscal-period picker, a "Create Checklist"
  prompt when none exists yet, and the twelve-task list itself, each with an "open" link to its own
  screen where one exists, a notes field on completion, and a Reopen action once checked.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- 6 new
  `PeriodClosingChecklistLifecycleTests` (seeding all twelve tasks in exact spec order; a duplicate
  checklist for the same period rejected; Period Close rejected before the other eleven are done;
  the full happy path -- eleven tasks then Period Close -- succeeding and reporting fully complete
  with the right notes/completedBy; double-completing one task rejected; and the reopen gate --
  reopening an earlier task while Period Close is checked rejected until Period Close itself is
  reopened first). Migration `AddPeriodClosingChecklist` (two new tables) applied to the live
  database. `nx run his-billing:build:production` clean, new `period-closing-page` lazy chunk. Full
  Application regression suite: 2678/2679 passing (the one pre-existing, already-flagged EMR
  failure). Live end-to-end against the running API: created a real fiscal year/period, confirmed
  getting its checklist before creation 404s, created one, confirmed a second create for the same
  period is rejected as a conflict, confirmed all twelve tasks seed uncompleted in spec order,
  confirmed completing Period Close first is rejected, completed the other eleven with real notes,
  confirmed Period Close then succeeds and the checklist reports fully complete with the exact
  notes/completedBy recorded, then confirmed reopening an earlier task while Period Close was still
  checked was rejected until Period Close itself was reopened first. The fiscal year/period created
  for this test were left in place afterward -- unlike most of this session's other test data,
  neither has a deactivate or delete action anywhere in this codebase (by design: a fiscal year is
  permanent reference data once created, the same reasoning Journal Entries are never deleted).
  Confirmed the identical checklist state rendering correctly in a real browser session at
  `localhost:8090/billing/period-closing` after logging in as `admin`.

**Not** part of this slice: the checklist doesn't auto-detect whether a task is genuinely done (e.g.
checking Bank Reconciliation against whether an actual `BankReconciliation` record exists for that
period) -- it's an honesty-based manual sign-off, the same as a paper closing checklist a real
accounting team would use, not a validation engine. Auto-detection would need bespoke logic per task
type against eleven structurally unrelated subledgers, a much larger and more brittle undertaking
for a feature spec §116 itself describes as a checklist, not an auditor.

## Vertical slice done end-to-end: Reconciliation Center (spec §115)

One dashboard combining every subledger-to-GL reconciliation this codebase builds, closing spec
§115's own gap. AR, AP, and Tax reconciliation already existed as separate report pages; this slice
adds the two pieces spec §115 lists that didn't exist yet -- Fixed Asset reconciliation and a global
Bank unreconciled figure -- and combines all four (plus Bank) into one screen.

- **Fixed Asset reconciliation is new** (`GetFixedAssetReconciliationQuery`): unlike AR/AP's single
  receivable/payable account, a fixed asset touches *two* account roles -- the Asset account
  (register total = sum of Active assets' own acquisition cost) and the Accumulated Depreciation
  account (register total = accumulated depreciation plus accumulated impairment, both derived from
  their own append-only ledgers exactly as `ListFixedAssetsQueryHandler` already computes them) --
  each compared against that account's own cumulative GL balance. Disposed assets are excluded from
  the register side deliberately: their own Dispose/Sell posting already zeroed out their GL effect,
  so counting them again would manufacture a difference that was never real, the same reasoning AR/AP
  reconciliation already applies by only counting open invoices.
- **A real sign bug caught by its own test before this ever reached the API**: the Accumulated
  Depreciation side was first written as a *positive* register total, but that account is credited by
  depreciation, so its own GL balance is negative in this codebase's Debit-minus-Credit convention --
  comparing a positive register figure against a negative GL figure doubled the apparent difference
  instead of reporting zero. A dedicated regression test (register exactly matching GL after a real
  depreciation run) caught this immediately; fixed by subtracting the contra total instead of adding
  it.
- **Bank unreconciled is new** (`GetBankUnreconciledSummaryQuery`): across every active bank account,
  every transaction that has never been matched into any `BankReconciliation`'s own statement lines --
  a current, global figure, unlike `GetBankReconciliationQuery`'s own "outstanding as of one specific
  statement date" scope, which is what a dashboard actually needs.
- **The dashboard composes the existing handlers directly rather than duplicating their logic** --
  `GetReconciliationCenterQueryHandler` instantiates `GetArReconciliationQueryHandler`,
  `GetApReconciliationQueryHandler`, `GetTaxReconciliationQueryHandler`, and the two new handlers
  above and calls `Handle()` on each; every one of them is a pure, stateless read (just `dbContext` in,
  a DTO out), so this skips only the outer pipeline's own permission check, which the composing
  query's own `IRequirePermission` already covers for the four sharing its exact permission code.
- **Bank is the one section gated by its own, different permission** -- omitted (null) rather than
  failing the whole call for a caller who lacks `billing:bank-reconciliations:read`, the same "each
  section only shown to someone who could open the records behind it" rule the Alerts dashboard
  already follows.
- **API**: two new endpoints on the existing `ReportsController` (`fixed-asset-reconciliation`,
  `reconciliation-center`) and one on `BankReconciliationsController` (`unreconciled-summary`). No
  new permissions -- all four reconciliation sections reuse `billing:journal-entries:read`, matching
  how AR/AP/Tax reconciliation already share it (reconciliation reports are gated by GL read access,
  not a subledger's own permission), and Bank reuses its own existing read permission.
- **Frontend**: a new Reconciliation Center page -- a compact difference summary + link to the
  existing detail page for AR/AP/Tax (which already have one each), and full line-level detail
  rendered inline for Fixed Assets and Bank (which don't have a dedicated page of their own yet).
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- 6 new tests (3
  for Fixed Asset reconciliation, including the sign-bug regression and the disposed-asset-exclusion
  proof; 1 for Bank unreconciled correctly excluding a matched transaction; 2 for the dashboard's own
  permission-gated Bank section). No migration needed -- pure read-only reporting over existing
  tables. `nx run his-billing:build:production` clean, new `reconciliation-center-page` lazy chunk.
  Full Application regression suite: 2687/2688 passing (the one pre-existing EMR failure). Live
  end-to-end against the running API: confirmed all three new endpoints return real data from this
  session's own accumulated dev database, and -- the one property that actually needed proving --
  confirmed the dashboard's own composed `fixedAsset`/`bank` figures are byte-for-byte identical to
  calling each individual endpoint directly, so the composition introduces no drift of its own.
  Confirmed the identical figures rendering correctly in a real browser session at
  `localhost:8090/billing/reconciliation-center` after logging in as `admin`.

**Not** part of this slice: Inventory's own reconciliation difference (spec §115's sixth bullet) --
Inventory owns that reconciliation entirely, the same boundary the Period Closing Checklist's own
Inventory tasks already draw.

## Vertical slice done end-to-end: Document Numbering Engine (spec §65-67)

Real sequential document numbers -- `INV-2026-000001`, `INV-2026-000002`, ... -- for Sales and
Purchase Invoice, replacing the `$"INV-{date:yyyyMMdd}-{id[^8..]}"` id-suffix string every one of the
44 document-creating handlers in this module used before this. Spec §65 explicitly rules that pattern
out ("don't use an auto-increment-style id as a business document number"); this closes the gap for
the two document types an external customer/supplier/tax authority actually sees the number of.

- **Scoped by fiscal year, not globally continuous** -- a `NumberingSequence` row is
  `(DocumentType, FiscalYearId)`, so a new fiscal year naturally resets the count (spec §67's own
  "fiscal year reset") by simply having no row yet, rather than needing an explicit year-end reset
  step that could be forgotten.
- **Lazily created with sensible defaults, not a required upfront admin step** -- the first invoice
  of a fiscal year silently provisions its own sequence ("INV"/"PINV", 6-digit padding, starting at 1)
  the moment it's needed. An administrator can still pre-configure a different prefix/padding/starting
  value ahead of time via `CreateNumberingSequenceCommand`, but nothing requires it -- the same reason
  this didn't break any of this module's own dozens of pre-existing invoice-creation tests, none of
  which ever set one up.
- **A gap-free guarantee that costs nothing extra**: the sequence's own `NextValue` is mutated in
  memory the moment a number is resolved, but only actually persisted in the exact same
  `SaveChangesAsync` call that creates the invoice itself -- so a document that fails validation after
  its number was resolved (e.g. a zero amount) never actually consumes it, proven by a dedicated
  regression test (a failed attempt followed by a successful one still gets `000001`, not `000002`).
- **Concurrency safety relies on the row's own optimistic-concurrency token** (`RowVersion`), the
  same DB-level guarantee HR's own, structurally identical `NumberingSequence` entity already leans
  on for the identical problem (spec §67's "concurrent document creation"/"duplicate prevention"),
  rather than a bespoke distributed lock.
- **Named `BillingNumberingSequences`, not `NumberingSequences`, and its DbSet property the same** --
  HR already has its own `NumberingSequence` entity (a different shape, scoped by facility rather than
  fiscal year), and Postgres schemas keep `"billing"."NumberingSequences"` and
  `"hr"."NumberingSequences"` apart fine, but the SQLite fixture every test in this codebase runs
  against has no real per-schema table namespace -- caught immediately by every new test failing with
  `table "NumberingSequences" already exists` the first time this ran, fixed the same way
  `BillingCostCenters` already avoids the identical collision with HR's own `CostCenter`.
- **Only wired into the two invoice-creation handlers this slice covers** -- `CreateSalesInvoiceCommandHandler`
  and `CreatePurchaseInvoiceCommandHandler` now resolve a real number instead of building the ad-hoc
  string inline, which also let `IDateTimeProvider` be dropped from both constructors entirely (it was
  only ever used for that string). The other 42 handlers using the same ad-hoc pattern are untouched.
- **API**: `Controllers/Billing/NumberingSequencesController` — `GET/POST /api/v1/billing/numbering-sequences`.
- **Permissions**: `billing:numbering-sequences:{read,write}` (new pair).
- **Frontend**: a new Numbering Sequences screen (list with a live preview of the next number each
  sequence will produce, plus a form to pre-configure one).
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- 6 new
  `DocumentNumberingTests` (two invoices in the same fiscal year getting `000001`/`000002`; a
  different fiscal year starting its own count at `000001` rather than continuing; a failed-then-
  successful attempt proving no gap is left behind; a pre-configured custom prefix/padding taking
  effect; a duplicate sequence configuration for the same document type and year rejected; the list
  query reflecting the real next value after one use). Migration `AddBillingNumberingSequences` (one
  new table) applied to the live database. `nx run his-billing:build:production` clean, new
  `numbering-sequence-list-page` lazy chunk. Full Application regression suite: 2692/2694 passing (the
  one pre-existing EMR failure, plus the previously-flagged flaky Webhook ordering test recurring once
  more -- confirmed unrelated to this change, already tracked separately). Live end-to-end against the
  running API: created a real fiscal year, created two real sales invoices, and confirmed they came
  back numbered exactly `INV-2032-000001` and `INV-2032-000002`; confirmed the sequence's own listed
  `nextValue` read `3` afterward; confirmed pre-configuring a second sequence for the same document
  type and fiscal year was rejected as a conflict. Confirmed the identical sequence and its live
  preview rendering correctly in a real browser session at `localhost:8090/billing/numbering-sequences`
  after logging in as `admin`.

**Not** part of this slice: the remaining 42 ad-hoc-numbered document types (Journal Entries,
Payments, Cheques, Bank Transactions, Petty Cash, Prepaid Schedules, Accruals, Fixed Asset operations,
Credit/Debit Notes) -- none of them are externally visible to a customer, supplier, or tax authority
the way an invoice number is, and retrofitting all of them in one pass would be a much larger,
harder-to-review sweep across nearly the entire module rather than the focused, verifiable slice this
one is. Numbering patterns configurable by Tenant/Company/Branch (spec §66's own list, beyond Document
Type/Fiscal Year) are also not modeled -- Billing's own Company/Branch dimensions exist (Step 6), but
nothing in this codebase's invoices is scoped to one yet, so there is nothing to key a pattern on.

## Vertical slice done end-to-end: Financial Dimensions (Cost Center / Profit Center)

The sixth slice, and the first to touch Step 6.

- **Domain**: `CostCenter` (hierarchical via `ParentCostCenterId`, spec §8) and `ProfitCenter`
  (spec §9, not hierarchical -- the spec doesn't describe profit centers that way). Both are new,
  Billing-specific entities, **not** a reuse of HR's own `CostCenter` -- confirmed by inventory
  that no domain entity in this codebase already references another module's domain type, so
  each module's entities stay independent; HR's `CostCenter` is Facility-scoped for payroll
  specifically, while a GL dimension needs to be usable by any module's journal entries. This is
  a deliberate architecture decision, not an oversight -- documented in both entities' doc comments.
- **`JournalEntryLine`** gained two new optional fields, `CostCenterId`/`ProfitCenterId` (spec §7)
  -- optional so every existing caller kept working unchanged. `JournalEntry.CreateReversal` now
  carries a line's dimensions over to its reversal mirror, so a reversal doesn't lose the cost/
  profit center context.
- **`CreateJournalEntryCommandHandler`** validates any supplied cost/profit center IDs actually
  exist before creating the entry, matching the same pattern already used for accounts and
  currencies.
- **API**: `Controllers/Billing/{CostCentersController,ProfitCentersController}` — standard CRUD +
  `SetActive`. `GetJournalEntryByIdQuery` now returns each line's cost/profit center id *and* code
  (not just the id) so the UI doesn't need a second round-trip to display them.
- **Permissions**: `billing:cost-centers:{read,write}`, `billing:profit-centers:{read,write}`.
- **Frontend**: two new screens (Cost Centers with a parent picker; Profit Centers), and the
  Journal Entry line form gained optional Cost Center / Profit Center dropdowns per line.

**A real bug was caught and fixed during this slice, not just a design note**: the Billing
`CostCenter` table was initially named `"CostCenters"` in the same way as everywhere else in this
codebase -- but HR *already* has a table also named `"CostCenters"` (different Postgres schema,
`hr` vs `billing`, so no collision there). The Application-layer test suite runs against SQLite,
which has no concept of Postgres schemas, so the two `"CostCenters"` tables collided into one name
and 386 of 391 Application tests failed with `SQLite Error 1: table "CostCenters" already exists`
the moment the migration was generated and tests re-run. Fixed by naming Billing's table
`BillingCostCenters` instead (the `DbSet`/API were already correctly disambiguated at the C# level
before this was caught -- only the physical table name collided). Caught by actually running the
test suite after the change, not by only building.

**Not** part of this slice: the other ~10 dimensions spec §7 lists (Company, Branch, Department,
Project, Business Unit, Employee, Warehouse, Sales Channel, Region, Contract, Custom Dimension) --
most of those need Multi-Company (§47-48, not built) or cross-module wiring that doesn't exist yet.

## Vertical slice done end-to-end: Accounts Receivable (Customer + Sales Invoice)

The seventh slice, and the first to touch Phase 2 (Step 9, AR/AP) — the first "Financial Event"
where a document from *outside* the GL (a sales invoice) auto-generates and auto-posts its own
Journal Entry, rather than a human building one by hand on the Journal Entries screen.

- **Domain**: `Customer` (code/name/email/credit limit/payment terms, active/inactive) and
  `SalesInvoice` (Draft/Posted/Voided/Cancelled). `SalesInvoice` deliberately does **not** build its
  own `JournalEntry` in the domain layer — that orchestration (loading the base currency, checking
  the fiscal period, driving the entry through Submit/Approve/Post) is application-layer, matching
  where `CreateJournalEntryCommandHandler` already lives for manual entries.
- **`PostSalesInvoiceCommandHandler`**: the actual auto-posting path — builds a two-line balanced
  entry (Dr Receivable / Cr Revenue) tagged `SourceType: "SalesInvoice"`, `SourceId: <invoiceId>`
  (spec §87 source-document traceability), drives it straight through Submit → Approve → Post in
  one call (same "system-generated, doesn't need line-by-line human re-review" rationale already
  used for `ReverseJournalEntry`), and marks the invoice Posted with the resulting `JournalEntryId`.
  `VoidSalesInvoiceCommandHandler` mirrors this with `JournalEntry.CreateReversal`.
- **Permissions**: `billing:customers:{read,write}`, `billing:sales-invoices:{read,write,post}` —
  `post` kept distinct from `write` (maker-checker: drafting an invoice isn't the same authority as
  posting it to the ledger).
- **API**: `Controllers/Billing/{CustomersController,SalesInvoicesController}` — Create/List/SetActive
  for customers; Create/List/Post/Void/Cancel for invoices.
- **Frontend**: Customers screen (create + activate/deactivate); Sales Invoices screen (create-draft
  form with cascading Fiscal Year→Period pickers and posting-account-only Receivable/Revenue
  pickers, plus a list with per-status Post/Void/Cancel actions).

**Two real bugs were caught this slice, both by actually exercising the code, not by `dotnet build`**:

1. **Production bug**: `ListSalesInvoicesQueryHandler` had `.Join(...resultSelector: new
   SalesInvoiceDto(...)).OrderByDescending(i => i.InvoiceDate)` — ordering by a member of the DTO
   record the query had just constructed, in the same LINQ chain. This compiles fine but EF Core
   cannot translate it, throwing `InvalidOperationException` only when the query actually executes.
   Found via live `curl GET /api/v1/billing/sales-invoices` returning HTTP 500 — the endpoint had
   never been hit by an automated test. Fixed by moving the ordering to before the `.Join(...)`,
   ordering on the raw entity's `InvoiceDate`/`Number` instead of the DTO.
2. **Process gap this bug exposed**: zero Application-layer (SQLite-fixture) tests existed for
   *any* Billing feature before this slice — only Domain unit tests plus manual `curl` checks. That
   is exactly why bug #1 wasn't caught earlier. Retroactively added
   `backend/tests/GreenLand.Application.Tests/Features/Billing/{Customers,SalesInvoices}/` (9 tests)
   following the existing `SqliteInMemoryFixture` + inline-entity-seeding convention from
   `CreatePurchaseOrderCommandHandlerTests`, including `ListSalesInvoicesQueryHandlerTests` — the
   test that would have caught bug #1 had it existed first.
3. **Bug in the new test itself**: the first version of `ListSalesInvoicesQueryHandlerTests` used
   `id => $"INV-{id:N}"[..8]` (first 8 hex chars) as its invoice-number factory for two invoices
   created back-to-back. `AuditableEntity.Id` uses `Guid.CreateVersion7()`, which is time-ordered —
   two GUIDs minted in the same millisecond share their *leading* hex digits, so both invoices got
   the same number and the real SQLite unique index on `SalesInvoices.Number` rejected the second
   `SaveChanges()`. Production code avoids this correctly (`id.ToString()[^8..]`, the *last* 8 chars,
   which are effectively random); the test just hadn't followed that convention. Fixed by using the
   full GUID as the test's number suffix instead of slicing it.

**Not** part of this slice: AP (no vendor/purchase-invoice side at all), line items (one amount per
invoice, no per-line tax/discount), tax, partial payments/aging/credit-limit enforcement (credit
limit is captured as reference data only, not checked), and any other Financial Event source beyond
Sales Invoice (Purchasing, Cash/Bank, Inventory issuance are all still manual-JE-only or untouched).

## Vertical slice done end-to-end: Accounts Payable (Supplier + Purchase Invoice)

The eighth slice, and the AP mirror of the AR slice above -- same shape, opposite side of the
ledger: posting a Purchase Invoice creates a balanced Dr Expense / Cr Payable entry instead of
Dr Receivable / Cr Revenue.

- **Domain**: `Supplier` and `PurchaseInvoice`, structured identically to `Customer`/`SalesInvoice`.
  `Supplier` is deliberately new rather than reusing Inventory's existing `Supplier` entity --
  Inventory's is a lightweight procurement contact (code, name, contact info) with no payment terms
  or AP balance, and no module in this codebase already references another module's domain entities
  (same precedent as Billing's `CostCenter` not reusing HR's). The Billing `Supplier` table is named
  `BillingSuppliers`, not `Suppliers`, to avoid the same SQLite table-name collision across Postgres
  schemas that `CostCenter` hit -- applied proactively this time instead of being caught by a test
  failure after the fact.
- **`PostPurchaseInvoiceCommandHandler`**: the AP mirror of `PostSalesInvoiceCommandHandler` --
  builds a two-line balanced entry (Dr Expense / Cr Payable) tagged `SourceType: "PurchaseInvoice"`,
  drives it through Submit → Approve → Post in one call, marks the invoice Posted.
  `VoidPurchaseInvoiceCommandHandler` mirrors the AR void/reversal path exactly.
- **Permissions**: `billing:suppliers:{read,write}`, `billing:purchase-invoices:{read,write,post}` --
  same maker-checker split as the AR side.
- **API**: `Controllers/Billing/{SuppliersController,PurchaseInvoicesController}`.
- **Frontend**: Suppliers screen (create + activate/deactivate); Purchase Invoices screen
  (create-draft form with cascading Fiscal Year→Period pickers and posting-account-only
  Payable/Expense pickers, plus a list with per-status Post/Void/Cancel actions).

**No new bugs this slice** -- the two lessons from the AR slice (order-before-DTO-projection in the
list query; full-GUID number factories in tests that create multiple invoices in one constructor)
were applied from the start rather than discovered again, and `ListPurchaseInvoicesQueryHandlerTests`
passed on the first run. Application-layer test coverage was written alongside the feature this time
(4 test files, 9 tests) instead of being retrofitted afterward.

**Not** part of this slice: line items, tax, partial payments, supplier aging/statements, supplier
advances/credit notes/debit notes/refunds, purchase returns, supplier reconciliation, and scheduled
payments (all listed under spec §14 but out of scope for this first vertical slice, same
simplifications as the AR side).

## Test coverage gap closed: Application-layer tests for the rest of Billing

Flagged as an outstanding gap across the two AR/AP session-log entries above: Application-layer
(SQLite-fixture) tests existed for AR and AP but for none of the earlier Financial Core features --
Account, Currency, ExchangeRate, FiscalYear, FiscalPeriod, JournalEntry, CostCenter, ProfitCenter --
meaning any EF-query-translation bug in those handlers (the same class of bug the AR slice's
`ListSalesInvoicesQueryHandler` had) had zero automated safety net. Closed by adding 14 new test
files (32 tests) across all 8 remaining features, under
`backend/tests/GreenLand.Application.Tests/Features/Billing/`.

Not exhaustive CRUD coverage for every handler -- scoped to the behavior most likely to actually
break or regress:

- **JournalEntries** (highest priority -- the posting engine): `CreateJournalEntryCommandHandler`
  (balanced multi-line creation, non-posting-account rejection, non-base-currency without a rate
  rejected, non-base-currency *with* a rate correctly converts to base-currency amounts, invalid/
  valid cost center carried onto the line); `PostJournalEntryCommandHandler` (Approved → Posted,
  closed-period rejection); `ReverseJournalEntryCommandHandler` (reversal is Posted with swapped
  debit/credit and the original flips to Reversed); `GetJournalEntryByIdQueryHandler` (dimension
  codes resolved onto each line, not just ids); `ListJournalEntriesQueryHandler` (the
  `e.Lines.Sum(...)` correlated-subquery-in-projection pattern actually translates and totals
  correctly through real SQLite -- a different EF-translation shape than the bug already found, so
  worth confirming rather than assuming it's fine by analogy).
- **ExchangeRates**: valid creation, base-currency rejection, duplicate-effective-date conflict.
- **Currencies**: valid creation, duplicate code, second-base-currency rejection (spec §157 Never
  Allow Silent Financial Mutation).
- **FiscalYears**: valid creation, duplicate code; `ReopenFiscalYearCommandHandler` specifically,
  since it's the one handler in this batch with a side effect beyond the DB write -- confirmed it
  actually calls `IAuditService.RecordAsync` with the fiscal year's id in the metadata, and that an
  invalid transition (reopening an already-Open year) fails *without* writing an audit event.
- **FiscalPeriods**: Open → Closed transition and that `CanAcceptPostings` flips correctly with it,
  already-Closed → Closed rejected.
- **Accounts**: valid creation, duplicate code, non-existent parent rejected.
- **CostCenters**: valid creation, valid parent/child hierarchy, non-existent parent rejected.
- **ProfitCenters**: valid creation, duplicate code.

Verified for real: `dotnet build` clean; `dotnet test` -- Domain 517/517 (unchanged, no domain code
touched this slice), Application 441/441 (32 new, all passing on first run -- no bugs found this
time, unlike the AR slice's list-handler bug this same gap was meant to catch retroactively). No
migration, API, or frontend changes -- this slice is test-only.

## Vertical slice done end-to-end: Customer / Supplier Payments (settling AR/AP invoices)

The ninth slice, and the piece that closes the biggest functional gap AR/AP was left with: a Posted
invoice previously had no path to actually being paid -- only Void (reverse the whole thing) or
Cancel (Draft only). Considered building FX gain/loss revaluation instead (a flagged candidate from
two slices ago), but investigation showed it would be premature: AR/AP is currently base-currency-
only, so there is no foreign-currency subledger balance to revalue against yet. Also considered
Step 10 (Inventory accounting integration), but investigation showed the Inventory module has no
cost/price field anywhere (`Item`, `PurchaseOrderLine` are purely quantity-based) -- posting a Goods
Receipt to the GL would require inventing a costing/valuation architecture first (spec's own
"Q. Inventory Valuation Architecture" deliverable), a much larger undertaking than a single slice.
Payments (spec §78-80, already cited under Step 9 in the roadmap table) were the best-scoped
next move: fully within Billing's own domain, symmetric to the AR/AP pattern already built twice.

- **Domain**: added a `Paid` status to both `SalesInvoiceStatus` and `PurchaseInvoiceStatus`
  (Draft/Posted/Voided/Cancelled/Paid) and a `MarkPaid(paymentId)` method to each invoice aggregate,
  reachable only from Posted -- there's no Partially Paid intermediate state, matching the
  full-payment-only scope. New `CustomerPayment` and `SupplierPayment` entities (Number, party id,
  invoice id, fiscal period, date, cash account, amount, `JournalEntryId`) -- both immutable once
  created; recording a payment *is* the source financial event (like a bank statement line), not a
  draft awaiting review, so unlike Sales/Purchase Invoices there's no separate write-then-post step
  or maker-checker permission split.
- **`RecordCustomerPaymentCommandHandler`**: loads the invoice, requires it to be Posted, builds a
  balanced Dr Cash / Cr Receivable entry using the *invoice's own* amount (not a caller-supplied
  amount -- this is what actually enforces full-payment-only, rather than a separate amount-match
  validation branch), drives it through Submit → Approve → Post, then creates the `CustomerPayment`
  and calls `invoice.MarkPaid`, all in one call. `RecordSupplierPaymentCommandHandler` mirrors it
  with Dr Payable / Cr Cash. Both post into the *invoice's own* fiscal period (same simplification
  `VoidSalesInvoiceCommandHandler` already makes) since there's no "find the fiscal period for an
  arbitrary date" lookup in this codebase yet.
- **A real ordering puzzle, resolved before it became a bug**: the Journal Entry's `SourceId` can't
  reference the payment's own id, because the JE has to be built (and its id known) before the
  payment record can be constructed (`CustomerPayment.Create` takes the JE's id as a parameter).
  Resolved by tagging `SourceId` with the *invoice* being paid instead -- known upfront, and
  arguably more meaningful for traceability anyway, since this codebase allows at most one payment
  per invoice.
- **Permissions**: `billing:customer-payments:{read,write}`, `billing:supplier-payments:{read,write}`
  -- no `:post` permission on either, since (per above) there's nothing separate to gate.
- **API**: `Controllers/Billing/{CustomerPaymentsController,SupplierPaymentsController}` --
  List + Create only (no Post/Void/Cancel, matching the "recording is posting" design).
- **Frontend**: two new screens (Customer Payments, Supplier Payments) -- a record-payment form
  (invoice picker restricted to Posted invoices client-side, cash/bank account picker restricted to
  posting accounts, date, description) plus a list of past payments. The Sales/Purchase Invoices
  screens' status tags and TypeScript status unions were updated to include `Paid` (rendered as
  `info` severity, distinct from the `success` used for Posted), and their per-status action buttons
  naturally show nothing for a Paid invoice, since Post/Void/Cancel are all gated to other statuses.

**Not** part of this slice (at the time it was written -- partial payments, one of these, closed in
the very next slice below): partial payments, many-to-many Payment Allocation (spec §80 -- one
payment settling several invoices, or one invoice settled by several payments), multiple payment
methods beyond a generic posting account (spec §78 lists Cash/Bank Transfer/Cheque/Card/Wallet/
Gateway as distinct method types; this slice treats them all as "pick a posting account"), Payment
Status beyond binary Posted-or-Paid (no Overpaid/Refunded), and a Refund Engine (spec §81). A Paid
invoice also cannot currently be un-paid or voided -- unwinding a payment would require reversing
both its own Journal Entry and (if desired) the original invoice's, a workflow this slice doesn't
build.

## Vertical slice done end-to-end: Partial Payments (many payments settling one invoice)

The tenth slice, and the "many payments -> one invoice" half of spec §80's Payment Allocation --
deliberately not the full many-to-many model (the reverse direction, one payment settling several
invoices, is still not built), since that's a much bigger data-model change than a single slice
should take on. This directly extends the Payments slice just above rather than introducing new
top-level features.

- **Domain**: added `PartiallyPaid` to both `SalesInvoiceStatus` and `PurchaseInvoiceStatus`
  (Draft/Posted/Voided/Cancelled/Paid/PartiallyPaid, stored as strings so adding a new member needs
  no data migration for existing rows). Replaced `MarkPaid(paymentId)` with `ApplyPayment(amount)`
  on both invoice aggregates: reachable from Posted *or* PartiallyPaid, rejects an amount exceeding
  the remaining `Balance` (`Amount - AmountPaid`) outright rather than accepting an overpayment
  (spec §79's Overpaid status still isn't built), and transitions to Paid once the balance reaches
  exactly zero or PartiallyPaid otherwise. The single `PaymentId` field each invoice had is gone --
  with multiple payments now possible per invoice, a single FK on the invoice doesn't work; the
  reverse lookup goes through `CustomerPayment`/`SupplierPayment`'s own invoice-id FK instead.
- **`RecordCustomerPaymentCommandHandler`/`RecordSupplierPaymentCommandHandler`**: `Amount` is now
  a caller-supplied field on the command (previously always the invoice's full amount), validated
  against the invoice's current `Balance` before attempting the domain call, so the API returns a
  clear `CustomerPayment.ExceedsBalance`/`SupplierPayment.ExceedsBalance` error naming both numbers
  rather than a generic validation failure.
- **Persistence**: the unique index on `CustomerPayments.SalesInvoiceId` /
  `SupplierPayments.PurchaseInvoiceId` (which had enforced "at most one payment per invoice") was
  relaxed to a non-unique index -- multiple payments per invoice are now the whole point. Migration
  `AddPartialPayments` drops `PaymentId`, adds `AmountPaid` (`NOT NULL DEFAULT 0`, so no data loss
  for existing rows), and updates the indexes; the two already-`Paid` demo invoices from the prior
  slice had their `AmountPaid` backfilled to match their `Amount` via a one-off `UPDATE` after the
  migration, since a default of 0 would otherwise leave a `Paid` invoice showing an inconsistent
  zero balance-paid.
- **Frontend**: both invoice list screens gained a Balance column (`Amount - AmountPaid`, computed
  client-side) and `PartiallyPaid` status-tag handling (`warn` severity -- note PrimeNG's `TagSeverity`
  union uses `'warn'`, not `'warning'`, caught by a build failure before it shipped). Both payment
  screens gained an Amount input that auto-fills to the selected invoice's remaining balance when an
  invoice is picked, editable downward for a partial payment; the invoice picker now includes
  PartiallyPaid invoices alongside Posted ones, and shows each invoice's remaining balance in its
  label instead of its full amount.

**Verified for real, including the overpayment-rejection path specifically** (not just the happy
path): `dotnet build`/`dotnet test` clean (Domain 534/534 -- 6 new; Application 453/453 -- 4 new,
all green after fixing the tests that referenced the removed `MarkPaid`/`PaymentId`); `nx run
his-billing:build:development` clean (one real compile error caught and fixed along the way: the
`'warning'` vs `'warn'` TagSeverity mismatch above); migration applied and the two existing Paid
demo invoices backfilled; full flow smoke-tested against the live API -- created a fresh $1000
invoice, posted it, paid $400 (confirmed `PartiallyPaid`, balance $600), attempted a $700 payment
against the $600 remaining balance and confirmed it was rejected with the exact expected error
message, then paid the remaining $600 and confirmed the invoice reached `Paid` with both payment
records present; confirmed via `psql` that both journal entries are independently balanced and
`Posted`; confirmed the Balance column and PartiallyPaid status tag render correctly in the browser
for a live PartiallyPaid invoice.

**Not** part of this slice: the reverse half of Payment Allocation (one payment settling several
invoices), multiple payment methods, Overpaid/Refunded status, and a Refund Engine -- all still
outstanding from the prior slice's exclusions list, unchanged by this one.

## Vertical slice done end-to-end: Payment Allocation (one payment settling multiple invoices)

The eleventh slice, and the second (reverse) half of spec §80's Payment Allocation, completing
both directions -- many payments can settle one invoice (prior slice) and now one payment can
settle several invoices in a single transaction. This is still deliberately not the full
many-to-many model: a payment's allocations must sum to invoices chosen up front, with no
"payment on account" leftover credit for an overpayment.

- **Domain**: added `CustomerPaymentAllocation`/`SupplierPaymentAllocation`, a child-of-aggregate
  entity mirroring the existing `JournalEntry.Lines` pattern (private `List<T>` backing field +
  `IReadOnlyCollection<T>` public property). `CustomerPayment`/`SupplierPayment.Create` now starts
  at `Amount = 0m` with no allocations; the removed single-invoice `Create` overload is replaced by
  `AddAllocation(invoiceId, amount)`, which rejects a duplicate invoice within the same payment and
  accumulates `Amount` as allocations are added.
- **`RecordCustomerPaymentCommandHandler`/`RecordSupplierPaymentCommandHandler`**: the command now
  takes a list of `(InvoiceId, Amount)` allocations instead of a single invoice. Validates every
  invoice exists, belongs to the same customer/supplier, is Posted or PartiallyPaid, and that no
  single allocation exceeds that invoice's own remaining balance -- then builds one Journal Entry
  with a single Cash/Bank line for the summed total and one Receivable/Payable line per allocated
  invoice, so the whole payment posts as one balanced transaction. Hit the same design puzzle as
  the original Payments slice (the JE can't reference the payment's own not-yet-created id) --
  resolved the same way for a single-invoice payment (tag `SourceId` with that invoice's id), but
  for a multi-invoice payment there's no single invoice to tag, so `SourceId` is left `null` in
  that case (there's no ambiguity for a reader: a payment always has its own `Number` for lookup).
- **Persistence**: dropped the single `SalesInvoiceId`/`PurchaseInvoiceId` FK column from
  `CustomerPayments`/`SupplierPayments` in favor of two new child tables. Migration
  `AddPaymentAllocations` was hand-reordered (auto-generated EF migrations don't do this) so the
  new tables are created *before* the old column is dropped, with a raw SQL `INSERT ... SELECT`
  backfill in between -- otherwise the 4 existing demo payments would have silently lost their
  invoice link. Verified via `psql` that all 4 pre-existing payments got a correctly-backfilled
  allocation row after the migration ran.
- **Frontend**: both payment screens changed from "pick one invoice, pay it" to a customer/supplier
  -first flow -- pick the customer, then a checkbox table lists every Posted/PartiallyPaid invoice
  for them with an editable amount input (defaulting to that invoice's remaining balance), a running
  total, and the payment history table now shows every settled invoice's number per payment.

**Verified for real**: `dotnet build`/`dotnet test` clean (Domain 538/538 -- 4 new; Application
453/453, unchanged count but richer multi-allocation coverage replacing the old single-allocation
tests). Migration applied against the live database (17 `billing.*` tables now exist) with the
backfill confirmed via `psql`. Full flow smoke-tested against the live API: created two invoices
($250 and $150) for the same customer, posted both, recorded one $400 payment allocating across
both, confirmed via `psql` the resulting Journal Entry has exactly 3 lines (one Cash debit for
$400, two Receivable credits for $250/$150), is balanced and `Posted`, and has a `null SourceId`;
confirmed both invoices flipped to `Paid`; confirmed the list endpoint returns both invoice numbers
against the one payment. Browser verification of the new checkbox-table UX was blocked this
session by an unrelated environment issue with the local dev-serving setup on this machine (see
session log below) rather than any defect in the feature itself -- the backend/API/DB path is
fully proven; only the live-in-browser click-through of the new UI is unconfirmed.

**Not** part of this slice: "payment on account" leftover credit for an overpayment across several
invoices, multiple payment methods, Overpaid/Refunded status, and a Refund Engine -- all still
outstanding, unchanged by this one.

## Vertical slice done end-to-end: Payment Cancellation

The twelfth slice. Once a payment posts (unlike an invoice or a plain journal entry, it has no
Draft stage -- recording *is* posting), there was previously no way to undo a mistake: a payment
recorded against the wrong invoice, for the wrong amount, or twice by accident could not be
corrected without going around the domain model and editing rows directly. This closes that gap,
adding the `Cancelled` half of spec §79's Payment Status (`Overpaid`/`Refunded`/`Partially Refunded`
remain out of scope -- those need the separate Refund Engine, spec §81).

- **Domain**: new `CustomerPaymentStatus`/`SupplierPaymentStatus` enums (`Posted`/`Cancelled`,
  stored as strings like every other status in this codebase). `CustomerPayment`/`SupplierPayment`
  gained a `Status` field (starts `Posted`) and a `Cancel()` method (only reachable from `Posted`).
  `SalesInvoice`/`PurchaseInvoice` gained `UndoPayment(amount)`, the exact inverse of the existing
  `ApplyPayment(amount)`: reachable from `Paid`/`PartiallyPaid`, decrements `AmountPaid`, and drops
  back to `PartiallyPaid` or all the way to `Posted` once `AmountPaid` reaches zero.
- **`CancelCustomerPaymentCommandHandler`/`CancelSupplierPaymentCommandHandler`**: mirror the
  existing `ReverseJournalEntryCommandHandler` almost exactly -- same shape (caller supplies which
  fiscal period and date the reversal posts into, since the payment's own period may since have
  closed), same mechanism (`JournalEntry.CreateReversal` then immediately
  Submit/Approve/Post, `MarkReversed` on the original). The one thing a plain journal-entry-level
  reversal can't do on its own, since it has no idea a payment or an invoice exists: this handler
  additionally calls `UndoPayment` on every invoice the payment was allocated against, and
  `Cancel()`s the payment itself, all in the same transaction. A distinct
  `billing:customer-payments:cancel`/`billing:supplier-payments:cancel` permission from recording a
  payment -- the same maker-checker-style separation journal entry reversal already uses.
- **Persistence**: migration `AddPaymentCancellation` adds a `Status` column to both payment
  tables, backfilled to `'Posted'` for the existing rows via the `AddColumn` default rather than a
  separate `UPDATE` (simpler than the child-table backfill the previous two migrations needed,
  since this is a same-table column addition with no data reshaping).
- **API**: `POST /billing/{customer,supplier}-payments/{id}/cancel`, taking the same
  `{fiscalPeriodId, entryDate, description}` shape as journal entry reversal, returning the new
  reversal's id.
- **Frontend**: both payment screens' history table gained a Status tag (`success`/`danger`) and a
  Cancel action (danger-styled button, confirmation dialog first) that only shows for a still-`Posted`
  row -- exactly mirroring the Journal Entries screen's existing Reverse button, down to reusing the
  payment's own `fiscalPeriodId` and dating the reversal "today" the same way.

**Verified for real**: `dotnet build`/`dotnet test` clean (Domain 550/550 -- 12 new: 2
Customer/SupplierPayment `Cancel()` tests each, 4 `UndoPayment` tests each on Sales/PurchaseInvoice;
Application 462/462 -- 9 new). Migration applied against the live database; confirmed via `psql`
that all 5 pre-existing payments backfilled to `Status = 'Posted'`. Full flow smoke-tested against
the live API on both AR and AP: created a fresh invoice, posted it, paid it in full, cancelled the
payment, and confirmed via `psql` in one pass that (a) the invoice dropped back to `Posted` with
`AmountPaid = 0`, (b) the payment itself is `Cancelled` (its `Amount` unchanged -- the historical
record isn't erased), (c) the original Journal Entry is `Reversed` and correctly links to (d) a new
`Posted` reversal entry with debit/credit swapped from the original. Confirmed attempting to cancel
an already-cancelled payment is rejected with `CustomerPayment.AlreadyCancelled`. Confirmed the list
endpoint's new `status`/`fiscalPeriodId` fields both come back correctly. `nx run
his-billing:build:development` clean, both payment-list-page chunks grew as expected with the new
Cancel button. Browser click-through of the new Cancel button specifically was not attempted this
session, for the same environment reason noted in the Payment Allocation slice above and expanded
on in the session log below -- root-caused this session to a hard limitation of the remote
browser-automation tool itself (it blocks the dynamic `import()` mechanism every lazy-loaded
Angular route in this app uses), not anything about this feature; the backend/API/DB path covers
every code path this slice adds.

**Not** part of this slice: Overpaid/Refunded/Partially Refunded status, a Refund Engine, and
"payment on account" leftover credit -- all still outstanding, unchanged by this one. Cancelling a
payment does not currently check whether the fiscal period the *original* payment posted into is
still open (only the reversal's target period is checked) -- mirrors the same choice
`ReverseJournalEntryCommandHandler` already made for plain journal entries, not a new gap.

## Vertical slice done end-to-end: Customer/Supplier Advances ("payment on account")

The thirteenth slice: spec §80's "payment on account" leftover-credit concept, and spec §14's
Supplier Advances. Deliberately scoped as a **separate, standalone** command
(`RecordCustomerAdvanceCommand`/`RecordSupplierAdvanceCommand`) rather than an optional leftover
bolted onto `RecordCustomerPaymentCommand` -- that would have meant changing that command's shape
(breaking every existing call site, frontend included) for a feature most payments never use, and
would have created a real correctness trap for `CancelCustomerPaymentCommandHandler`: if a later
"apply this credit to a new invoice" action added a fresh allocation to an *existing* payment's
`Allocations` collection (backed by a separate, later journal entry), cancelling that payment would
try to reverse ledger effects that were never part of the payment's own original journal entry.
Keeping advances as their own payment record with `Allocations` permanently empty sidesteps that
trap entirely -- Cancel needed zero changes to keep working correctly.

- **Domain**: `CustomerPayment`/`SupplierPayment.Create` gained one new *optional* trailing
  parameter, `unappliedAmount = 0m` (defaulting to zero means every existing call site, all the
  Application-layer handlers and every test file, is unaffected). `Amount` still means "the total
  received", now equal to `Allocations.Sum() + UnappliedAmount`; `UnappliedAmount` is fixed at
  creation and never changes afterward -- there is no "apply this credit to a future invoice" action
  in this slice, consuming it later remains explicitly out of scope, same status as the Refund
  Engine.
- **`RecordCustomerAdvanceCommandHandler`/`RecordSupplierAdvanceCommandHandler`**: validates the
  customer/supplier, cash account, and a caller-chosen advance account (all must be active posting
  accounts, and the advance account must differ from the cash account -- otherwise the JE would be
  a meaningless self-referencing line), then posts a plain two-line Journal Entry and creates the
  payment with `unappliedAmount` equal to the full amount and no allocations. Debit/credit mirrors
  the existing AR/AP asymmetry: AR advances Cr a liability-flavored "Customer Advances" account (Dr
  Cash, Cr Advances -- the business now owes the customer goods/services or a refund); AP advances
  Dr an asset-flavored "Supplier Advances" account (Dr Advances, Cr Cash -- the business paid ahead
  of receiving anything). Reuses the same `billing:{customer,supplier}-payments:write` permission as
  recording a normal payment -- this is still "recording a payment", not a new privilege tier.
- **Persistence**: migration `AddPaymentAdvances` adds `UnappliedAmount` to both payment tables,
  `NOT NULL DEFAULT 0` -- correct for every existing row since none of them were ever unapplied.
- **API**: `POST /billing/{customer,supplier}-payments/advance`.
- **Frontend**: a new "Record an Advance (On Account)" card appears once a customer/supplier is
  selected in the existing payment screens, reusing that same customer/period/cash-account
  selection rather than duplicating pickers; its own Advance Account + Amount + Description fields.
  The payment history table's Amount column now shows "(X on account)" under the total whenever
  `unappliedAmount > 0`, and the Invoices column shows "On account" for a pure advance (no
  allocations to list).

**Verified for real**: `dotnet build`/`dotnet test` clean (Domain 555/555 -- 5 new; Application
469/469 -- 7 new). Migration applied against the live database; confirmed via `psql` that all 5
pre-existing payments backfilled to `UnappliedAmount = 0`. Full flow smoke-tested against the live
API on both AR and AP: created dedicated "Customer Advances" (Liability) and "Supplier Advances"
(Asset) posting accounts, recorded a $250 customer advance and confirmed via `psql` the resulting
Journal Entry is Dr Cash 250 / Cr Customer Advances 250 and the payment has `Amount = UnappliedAmount
= 250` with zero allocations; recorded a $180 supplier advance and confirmed Dr Supplier Advances
180 / Cr Cash 180; confirmed the same-account rejection (`CustomerAdvance.SameAccount`); confirmed
the list endpoint returns the new `unappliedAmount` field correctly. `nx run
his-billing:build:development` clean, both payment-list-page chunks grew as expected with the new
Record Advance card. Browser click-through was not attempted, for the same environment reason as
the last two slices (this session's Browser tool blocks the dynamic `import()` every lazy-loaded
route in this app depends on -- see the Payment Allocation slice's session log entry for the full
diagnosis).

**Not** part of this slice: consuming an advance against a future invoice (the advance sits
recorded correctly in the ledger and on the customer/supplier's payment history, but there is no
"apply this credit" action yet -- a natural, well-scoped follow-up once this exists), a dedicated
"available credit" summary/balance endpoint (spec §13), Overpaid/Refunded status, and the Refund
Engine.

## Vertical slice done end-to-end: Apply Credit (consuming a recorded advance)

The fourteenth slice: the natural completion of the previous one -- an advance now has somewhere
real to go. Draws down a `CustomerPayment`/`SupplierPayment`'s `RemainingCredit` against a real
invoice, posting its own independent Journal Entry rather than touching the advance's original one.

- **Domain**: new child-of-aggregate entities `CustomerPaymentCreditApplication`/
  `SupplierPaymentCreditApplication`, mirroring `CustomerPaymentAllocation`'s shape exactly --
  deliberately a *separate* collection from `Allocations` rather than reusing it, since an
  allocation always traces back to the payment's own original Journal Entry (exactly what `Cancel`
  reverses), while a credit application posts its own independent, later entry; conflating the two
  would make `Cancel` try to reverse ledger effects it never actually posted. `CustomerPayment`
  gained `AdvanceAccountId` (set once at `Create` time alongside `UnappliedAmount`, needed so a
  later credit application knows which account to debit) and `RemainingCredit` (a computed
  property: `UnappliedAmount` minus the sum of `CreditApplications`). New `ApplyCredit(invoiceId,
  amount)` method, guarded against exceeding `RemainingCredit`. `Cancel()` now also rejects once any
  credit has been applied -- reversing the original advance's cash receipt would otherwise leave the
  ledger inconsistent with money that's already been spent reducing a specific invoice via a
  separate entry.
- **`ApplyCustomerCreditCommandHandler`/`ApplySupplierCreditCommandHandler`**: validates the source
  payment is `Posted` with an `AdvanceAccountId` and enough `RemainingCredit`, the target invoice
  belongs to the same customer/supplier and is Posted/PartiallyPaid with enough balance, then posts
  a two-line entry (Dr the advance's account / Cr the invoice's receivable account for AR; swapped
  for AP) and calls `payment.ApplyCredit(...)` + `invoice.ApplyPayment(...)` together.
- **Persistence**: migration `AddPaymentCreditApplications` adds a nullable `AdvanceAccountId` FK to
  both payment tables (correctly `NULL` for every pre-existing row -- none of them had an advance
  account before this) and the two new child tables.
- **API**: `POST /billing/{customer,supplier}-payments/{id}/apply-credit`.
- **Frontend**: a new "Apply Existing Credit" card appears once the selected customer/supplier has
  at least one `Posted` payment with `remainingCredit > 0`, listing those as a picker (labeled with
  remaining credit) alongside an invoice picker and amount.

**A real EF Core lesson hit and fixed this slice**, worth recording since nothing earlier in this
project needed it: adding a new child entity to an aggregate that was *already persisted* (as
opposed to brand new, the only case `AddAllocation` had ever been exercised against before) makes
EF Core's change tracker infer the new child as `Modified` rather than `Added` -- it already has a
non-default, client-generated key (`Guid.CreateVersion7()`), so EF assumes it must already exist in
the database. `SaveChanges` then issues an `UPDATE` for a row that was never `INSERT`ed, hits 0
affected rows, and throws a `DbUpdateConcurrencyException` that (misleadingly) looks like a
RowVersion clash rather than a missing-insert. Fixed by explicitly adding the newly-created
`CustomerPaymentCreditApplication`/`SupplierPaymentCreditApplication` to its own `DbSet` right after
`payment.ApplyCredit(...)`, forcing its tracked state to `Added`. Found via
`DbUpdateConcurrencyException.Entries` naming the exact entity type -- worth remembering as the
fastest way to diagnose this class of error if it resurfaces (e.g. once a Refund Engine or similar
adds another child to an existing aggregate).

**Verified for real**: `dotnet build`/`dotnet test` clean (Domain 565/565 -- 10 new; Application
480/480 -- 24 new, including the EF state bug fix above and a dedicated Cancel-blocked-by-
credit-application test on both AR and AP). Migration applied; confirmed via `psql` all pre-existing
rows backfilled `AdvanceAccountId = NULL` correctly. Full flow smoke-tested against the live API on
both AR and AP: created a fresh invoice and a fresh $150/$100 advance, applied part of the credit,
confirmed via `psql` the invoice went `PartiallyPaid`, the new Journal Entry is correctly balanced
and in the right debit/credit direction for each side, and the advance's own `Amount`/
`UnappliedAmount` stayed untouched while `RemainingCredit` dropped by the applied amount; confirmed
over-drawing the remaining credit is rejected (`CustomerCredit.ExceedsRemainingCredit`); confirmed
attempting to cancel the advance after credit was drawn against it is rejected
(`CustomerPayment.HasCreditApplications`). `nx run his-billing:build:development` clean, both
payment-list-page chunks grew as expected with the new Apply Credit card. Browser click-through not
attempted, same environment reason as the last three slices.

**Not** part of this slice: Overpaid/Refunded status and the Refund Engine remain out of scope.
Both halves of spec §80's "payment on account" concept (recording an advance, and now applying it)
are complete.

## Vertical slice done end-to-end: Trial Balance (first Financial Statement)

The fifteenth slice, and the first thing built under Step 17 Reporting / spec §6 Financial
Statements -- previously 0% started. Deliberately the simplest statement to build first: every
other one in §6 (Balance Sheet, Income Statement, Cash Flow, Statement of Changes in Equity) is
really just a filtered/reshaped view of the same underlying account balances a Trial Balance
already has to compute correctly.

- **Query, not a command**: `GetTrialBalanceQuery(FiscalPeriodId)`, read-only, reuses the existing
  `billing:journal-entries:read` permission rather than minting a new one -- this is fundamentally
  a GL report, not a new capability.
- **Cumulative within the fiscal year, not just the one period's isolated movement**: given a
  period, the handler pulls every *other* period in the same fiscal year with an end date on or
  before the given period's, and sums `JournalEntryLine`s across all of them. A real trial balance
  is always cumulative from year-start -- an isolated single-period activity report would make a
  balance-sheet account's figure reset to zero every period, which isn't what "balance" means.
- **`Posted` and `Reversed` entries both count, `Cancelled` doesn't**: a non-obvious correctness
  point worth spelling out. `JournalEntry.MarkReversed` moves the *original* entry's own status to
  `Reversed`, not back to some non-posted state -- its lines are still real historical postings;
  only a *later*, separate reversing entry offsets them. Excluding a Reversed entry's lines while
  including its reversal's would double-count the correction instead of netting it to zero. A
  `Cancelled` entry, by contrast, never reached `Posted` in the first place (`Cancel()` only works
  from Draft/PendingApproval) and correctly contributes nothing.
- **Materializes then aggregates in memory**, the same reasoning `ListCustomerPaymentsQueryHandler`
  already documented: the natural query shape here is a `GroupBy` across `JournalEntryLine`s
  filtered by a join back to `JournalEntry` for the period/status filter -- exactly the kind of
  shape this project has already been burned by EF mistranslating once. Three simple, separately
  materialized queries (period ids in range -> qualifying entry ids -> their lines) sidestep that
  risk entirely; a `Dictionary` group-by happens in plain C# afterward.
- **Frontend**: a new "Trial Balance" screen (fiscal year + period pickers, no separate submit --
  loads as soon as a period is picked), a table with Code/Account/Type/Debit/Credit/Balance columns
  and each account's `NormalBalance` shown next to its balance, and a totals footer row with a
  Balanced/Out of balance tag driven by comparing the two grand totals client-side.

**Verified for real**: `dotnet build`/`dotnet test` clean (Domain 565/565 unchanged -- this slice is
pure read/reporting, no domain changes; Application 486/486 -- 6 new, including dedicated tests for
the cumulative-across-periods behavior, the Reversed-entry netting-to-zero behavior, and the
Cancelled-entry-excluded behavior). No migration -- reads existing tables only. Called against the
live API and real accumulated data from every slice built this session: **the totals balance
exactly** (10,420 total debit = 10,420 total credit across 8 accounts with real activity), which is
a meaningful end-to-end sanity check that every journal entry posted across this entire multi-session
project remained correctly double-entry balanced the whole way through. `nx run
his-billing:build:development` clean, new `trial-balance-page` lazy chunk present. Browser
click-through not attempted, same environment reason as the last four slices.

**Not** part of this slice: Balance Sheet, Income Statement/P&L, Cash Flow Statement, Statement of
Changes in Equity, Retained Earnings, comparative/period-over-period/year-over-year reports (all
still spec §6, all still Not Started), General Ledger/Account Ledger/Account Statement drill-down
views, and any of Step 17's broader Reporting Engine (§68-77) beyond this one statement.

## Vertical slice done end-to-end: Balance Sheet + Income Statement

The sixteenth slice: the next two Financial Statements (spec §6), landed together since both are
literally the same underlying per-account activity Trial Balance already computes -- just filtered
to a subset of account types and each balance re-signed onto its own natural (positive-when-healthy)
side instead of a raw debit-minus-credit figure.

- **Extracted `PeriodToDateActivity`**, an internal shared calculator, out of what was previously
  `GetTrialBalanceQueryHandler`'s own logic -- with a *third* consumer now needing the identical
  "cumulative Posted+Reversed activity per account since fiscal-year start" computation, repeating
  it a third time would have violated this project's own no-duplication convention. All three
  handlers (Trial Balance, refactored to use it too, plus the two new ones) now just call
  `PeriodToDateActivity.ComputeAsync` and shape their own DTO from the same per-account totals.
- **`GetBalanceSheetQueryHandler`**: splits into Assets / Liabilities / Equity sections. Each
  account's `Balance` is shown on its own natural side (Assets: debit-minus-credit; Liabilities/
  Equity: credit-minus-debit) so a healthy account of that type reads as a positive number, matching
  how a real Balance Sheet presents figures rather than a raw signed total.
- **`GetIncomeStatementQueryHandler`**: splits into Revenue / Expenses, `NetIncome = TotalRevenue -
  TotalExpenses`. Unlike the Balance Sheet, "cumulative since fiscal-year start" is exactly correct
  here, not a gap -- Revenue/Expense are temporary/nominal accounts that reset every fiscal year in
  real accounting (via period-end closing, spec §116-119, which this system doesn't build yet).
- **A known, explicitly-documented limitation carried over from Trial Balance**: without a
  period-end closing/rollforward process, a Balance Sheet's `Assets` won't equal `Liabilities +
  Equity` until Net Income for the year is manually closed into Equity -- correct today (this
  system only has one fiscal year of demo data), but would need Opening Balances (spec §5) for a
  real multi-year deployment. The frontend Balance Sheet page shows this gap directly, labeled as
  "Unclosed Net Income" rather than presenting it as an error.
- **Frontend**: two new screens (Balance Sheet, Income Statement) mirroring the Trial Balance
  screen's fiscal year/period picker shell -- section tables with a totals row each, and (Balance
  Sheet only) a footer comparing Assets against Liabilities+Equity with a Balanced/Unclosed-Net-
  Income tag.

**A genuinely satisfying real-data cross-check, not just a unit test**: called live against the
same accumulated demo data Trial Balance was verified against. Balance Sheet showed `Assets =
2510`, `Liabilities = 510`, `Equity = 0` -- an apparent gap of exactly `2000`. Income Statement,
called separately, showed `Net Income = 2000` (`Revenue 2670 - Expenses 670`) -- an exact match,
confirming the "unclosed Net Income" limitation is real and correctly explains the gap rather than
masking an actual bug, and that both new reports and the underlying `PeriodToDateActivity`
extraction are internally consistent with each other and with Trial Balance.

**Verified for real**: `dotnet build`/`dotnet test` clean (Domain 565/565 unchanged; Application
490/490 -- 4 new, plus the existing 6 Trial Balance tests re-verified unchanged after the
`PeriodToDateActivity` refactor). No migration -- reads existing tables only. `nx run
his-billing:build:development` clean, new `balance-sheet-page` and `income-statement-page` lazy
chunks present. Browser click-through not attempted, same environment reason as the last five
slices.

**Not** part of this slice: Cash Flow Statement, Statement of Changes in Equity, Retained Earnings,
comparative/period-over-period/year-over-year reports, General Ledger/Account Ledger/Account
Statement drill-down views, and Opening Balances (spec §5) / Period-End Closing (§116-119) -- the
actual fix for the Balance Sheet's documented limitation, still a separate, larger undertaking.

## Vertical slice done end-to-end: Customer/Supplier Advance Refunds (Refund Engine, scoped)

The seventeenth slice: spec §81's Refund Engine, scoped down to the one piece that's reachable
without new domain modeling -- paying a previously-recorded advance's remaining credit back out as
cash instead of ever applying it to an invoice. `CustomerPayment.Cancel`'s own doc comment has said
"Not a refund (spec §81 Refund Engine)" since the Payment Cancellation slice, so this was a planned
gap, not a new idea. Full-blown Sales Return / Purchase Return (also listed in §81) are out of scope
-- they need an actual returns workflow against posted invoices, a materially bigger feature.

- **`CustomerPaymentRefund`/`SupplierPaymentRefund`** (new child entities, mirroring
  `CustomerPaymentCreditApplication`'s shape): record which cash account the money went out through
  and how much. Deliberately a THIRD sibling collection alongside `Allocations` and
  `CreditApplications`, not a variant of either -- an application draws credit down into a
  receivable/payable, a refund draws it down out of the business as cash, and (like the
  Allocations/CreditApplications split before it) each posts its own independent Journal Entry that
  `Cancel` doesn't know how to unwind, so `Cancel` now also rejects once any `Refunds` exist.
- **`RemainingCredit`** extended to `UnappliedAmount - CreditApplications.Sum - Refunds.Sum`, so a
  payment's available credit correctly reflects both ways it can be drawn down.
- **`RefundCustomerCreditCommand`/`RefundSupplierCreditCommand`**: mirror `ApplyCustomerCredit`/
  `ApplySupplierCredit` exactly, swapping "settle an invoice" for "pay cash out." AR posts Dr the
  advance account, Cr the caller-chosen cash account (reversing the advance's own Dr Cash/Cr Advance
  entry); AP posts the opposite (Dr Cash, Cr the advance account) -- same debit/credit mirroring
  convention as every AR/AP pair before it. Reused the existing `billing:customer-payments:write` /
  `billing:supplier-payments:write` permissions, no new permission needed. Hit the same EF Core
  Added-vs-Modified gotcha the Apply Credit slice hit and documented (adding a child to an
  already-persisted aggregate needs an explicit `dbContext.CustomerPaymentRefunds.Add(...)` /
  `SupplierPaymentRefunds.Add(...)` call to avoid a spurious concurrency exception) -- this time
  recognized immediately from memory rather than re-diagnosed from scratch.
- **A real bug caught by live curl verification, not by the test suite**: after building the domain
  and command-handler side correctly (confirmed working via a fresh advance/refund/over-refund/
  cancel-rejected round trip against the live API), the *list* endpoint's `remainingCredit` field
  still showed the pre-refund amount. Root cause: `ListCustomerPaymentsQueryHandler`/
  `ListSupplierPaymentsQueryHandler` `.Include()` the `Allocations` and `CreditApplications`
  navigations for the exact same reason -- `RemainingCredit` is computed by reading the entity's own
  private backing fields, and an EF query that doesn't `Include` a collection silently loads it as
  empty rather than erroring, so the computed property quietly returns a wrong, too-high number
  instead of failing loudly. Neither list handler's test suite had *any* `RemainingCredit` assertion
  before this slice, meaning the identical gap already existed for `CreditApplications` and had
  never been caught. Fixed by adding `.Include(p => p.Refunds)` to both list handlers, and added a
  regression test to each list handler's test file (an advance with a refund issued, asserting the
  DTO's `RemainingCredit` nets it out) precisely so this class of "list handler doesn't Include a
  collection a computed property depends on" bug gets caught by `dotnet test` next time, not by a
  live curl call.
- **Verified for real**: `dotnet build`/`dotnet test` clean (Domain 572/572 -- 7 new; Application
  501/501 -- 11 new: 4 AR refund-handler tests, 3 AP refund-handler tests, 2 cancel-blocked-by-
  refund tests, 2 list-handler regression tests for the bug above). Migration `AddPaymentRefunds`
  applied against the live Postgres database (`CustomerPaymentRefunds`/`SupplierPaymentRefunds`
  tables confirmed present via `psql`). Full live round trip against the running API on both AR and
  AP: recorded a real advance, refunded part of its credit, confirmed the posted Journal Entry's
  debit/credit lines matched the expected direction exactly, confirmed the list endpoint's
  `remainingCredit` reflected the refund (300 = 500 - 200 on AR; 150 = 300 - 150 on AP) after the fix
  above, confirmed over-refunding the remainder is rejected, and confirmed cancelling an advance
  after a refund was issued against it is now rejected (`CustomerPayment.HasRefunds` /
  `SupplierPayment.HasRefunds`). `nx run his-billing:build:development` clean, both payment screens
  gained a "Refund Credit" card alongside "Apply Existing Credit," and the advance card's stale "not
  supported yet" copy (predating the Apply Credit slice) was corrected while in the area.
- Browser click-through not attempted, same environment reason as the last six slices. Test data
  from the live verification (one AR advance/refund pair, one AP advance/refund pair) was left in
  place rather than deleted -- consistent with every prior slice's live-verification data this
  session, these are real, correctly-posted ledger entries with no delete path (only `Cancel`, which
  is now correctly rejected for these specific records), not disposable scratch rows.

**Not** part of this slice: Sales Return, Purchase Return, Overpaid/Refunded/Partially Refunded
payment *statuses* (spec §79 lists these; this system still only has Posted/Cancelled), refunding a
normal allocated payment (as opposed to unapplied advance credit) back to a customer/supplier, and
any Recurring Transactions (§82) or further Refund Engine automation.

## Vertical slice done end-to-end: Cash Flow Statement

The eighteenth slice: the fourth and last of spec §6's simplest Financial Statements, and the one
flagged as "notably harder" in the previous session's own notes -- it needs a way to classify
activity by Operating/Investing/Financing that the existing five-value `AccountType` (Asset/
Liability/Equity/Revenue/Expense) is too coarse to express on its own, unlike Trial Balance/Balance
Sheet/Income Statement which all read straight off it.

- **New Account metadata**: `Account.IsCashAccount` (marks a cash/bank account) and
  `Account.CashFlowCategory` (nullable `Operating`/`Investing`/`Financing`, for a *non-cash*
  account's activity) -- mutually exclusive by construction (`Account.Create`/`Reclassify` both
  throw if both are set). Added as optional trailing parameters on `Account.Create` (so new accounts
  can be tagged at creation, same precedent as `CustomerPayment.Create`'s `unappliedAmount`), plus a
  new `ReclassifyAccountCashFlowCommand` (mirroring `SetAccountActiveCommand`'s shape) so accounts
  created in every *prior* session -- including the "Cash" account this whole project's demo data
  has been posting through since session one -- can be retroactively tagged without recreating them.
- **Direct-method classification, not indirect**: rather than reconciling Net Income to cash via
  working-capital adjustments (the indirect method most real-world statements use, which needs
  Accounts Receivable/Payable *changes* and non-cash add-backs like depreciation this system doesn't
  model yet), this classifies actual cash-touching Journal Entry lines directly. For any entry that
  has at least one line on an `IsCashAccount` account, every *other* line's `(Credit - Debit)`
  contributes exactly the cash-equivalent amount to its own `CashFlowCategory` section --
  double-entry guarantees this reproduces the true cash movement without needing to pair specific
  debit/credit lines up, even when an entry has several lines on either side. An entry with no cash
  line at all (a pure accrual) contributes nothing, and an inter-cash-account transfer (e.g. Cash to
  Bank) correctly nets to zero and appears in no category, since both its lines are cash accounts.
  An account nobody has tagged with a category yet still shows up, in an Uncategorized section,
  rather than being silently dropped and quietly breaking the reconciliation below.
- **Refactored `PeriodToDateActivity`** into a shared `ResolvePeriodAsync` (fiscal year + period +
  the cumulative-since-fiscal-year-start posted/reversed entry ids) that `ComputeAsync` now calls
  internally, plus a new direct consumer in `GetCashFlowStatementQueryHandler` that needs raw
  per-entry line detail instead of `ComputeAsync`'s per-account totals -- the same "extract once a
  differently-shaped consumer appears" precedent as last time, not a rewrite of the existing three
  statements' behavior.
- **`BeginningCash` is always zero**, the same documented gap as the Balance Sheet's unclosed Net
  Income: no Opening Balances (spec §5) or period-end closing (§116-119) exist yet, so there's
  nothing to carry forward from a prior period. Correct for this system's single fiscal year of
  data; wrong the moment a second one needs a real beginning balance.
- **Frontend**: a new Cash Flow Statement screen (Operating/Investing/Financing/Uncategorized
  sections, each with a subtotal, plus a Net Change in Cash / Beginning Cash / Ending Cash
  reconciliation footer), and the Chart of Accounts screen gained cash-flow classification controls
  -- an "Is cash account" checkbox and category picker on the New Account form, plus an inline
  checkbox + picker per row in the accounts table so every account created in a *previous* session
  can be retagged without a dedicated dialog.

**A genuinely convincing live cross-check, the same pattern as the Balance Sheet/Income Statement
slice**: tagged the real "Cash" account this whole project's demo data has been posting through
since session one, tagged a couple of existing accounts (Accounts Payable, Sales Revenue) as
Operating, created two new accounts (Equipment tagged Investing, Bank Loan tagged Financing) and
posted one real transaction through each. Called live against the full accumulated multi-session
dataset: the Cash Flow Statement's `EndingCash` came back as **2320.00**, matching the Balance
Sheet's own Cash line balance **exactly** -- and the four section subtotals (-350 Operating, -400
Investing, +800 Financing, +2270 Uncategorized) summed to exactly **2320.00** too, proving the
classification lost or double-counted nothing across every journal entry ever posted this session,
not just a hand-built test fixture.

**Verified for real**: `dotnet build`/`dotnet test` clean (Domain 576/576 -- 4 new; Application
503/503 -- 2 new, including a reconciliation assertion mirroring the live cross-check above).
Migration `AddAccountCashFlowClassification` applied to the live Postgres database. Confirmed via
live curl: creating an account as both a cash account and categorized is rejected (`Account.Invalid`);
requesting a non-existent fiscal period is rejected (`CashFlowStatement.PeriodNotFound`). `nx run
his-billing:build:development` clean, new `cash-flow-statement-page` lazy chunk present, existing
`account-list-page` chunk grew with the new classification controls.

**Not** part of this slice: the indirect method (Net Income reconciliation via working-capital
changes and non-cash add-backs like depreciation -- this system has neither yet), Statement of
Changes in Equity, Retained Earnings, comparative/period-over-period/year-over-year reports, and
Opening Balances (spec §5) / Period-End Closing (§116-119) -- the actual fix for `BeginningCash`
always being zero, still a separate, larger undertaking shared with the Balance Sheet's own gap.

## Vertical slice done end-to-end: AR/AP Aging Reports + Customer Credit Limit Enforcement

The nineteenth slice: two long-flagged, small gaps closed together rather than one at a time, both
named explicitly in this file's own roadmap notes for Step 9 (AR/AP) -- "no aging/credit-limit
enforcement" -- and one of them (`Customer.CreditLimit`) had its own doc comment saying "is captured
as master data only for now" since the very first AR session.

- **AR/AP Aging**: every Posted/PartiallyPaid Sales/Purchase Invoice's remaining balance, bucketed
  by days past its due date (`InvoiceDate + PaymentTermsDays`, using the customer's or supplier's
  own terms) as of a given date -- Current, 1-30, 31-60, 61-90, 90+. Deliberately a *point-in-time
  snapshot* keyed by a plain date, not a fiscal period, unlike every other report this session --
  aging is inherently "as of today" (or any chosen date), not "cumulative since fiscal-year start,"
  so reusing `PeriodToDateActivity` would have been the wrong shape entirely. No new domain
  modeling needed: `PaymentTermsDays` already existed on both `Customer` and `Supplier` from the
  first AR/AP sessions, just never used for anything until now.
- **Customer Credit Limit Enforcement**: `PostSalesInvoiceCommandHandler` now sums a customer's
  other outstanding (Posted/PartiallyPaid) invoice balances plus the invoice being posted, and
  rejects if that total would exceed `Customer.CreditLimit` -- checked at Post time, not Create
  time, since a Draft invoice doesn't extend real credit yet (mirroring how this system already
  treats Draft as "not yet committed" everywhere else). AP has no equivalent: spec §13 Credit
  Management is specifically about *extending* credit to customers, and `Supplier` has no
  `CreditLimit` field to enforce in the first place. Chose zero-means-unlimited as the convention
  (documented on `Customer.CreditLimit` itself) rather than zero-means-no-credit-at-all, since every
  customer created before this slice defaults to zero and a stricter reading would have silently
  frozen every existing customer's invoicing the moment this shipped.
- **Verified for real**: `dotnet build`/`dotnet test` clean (Domain 576/576 unchanged -- no domain
  changes; Application 511/511 -- 8 new: 3 credit-limit enforcement tests including a "combined with
  an already-outstanding invoice" case, 3 AR aging bucket tests, 2 AP aging bucket tests). Hit and
  fixed a real, unrelated test-fixture bug along the way: an existing invoice-number factory pattern
  (`id => $"INV-{id:N}"[..8]`) collided across multiple invoices in one test run -- `Guid.CreateVersion7()`'s
  time-ordering means the first few hex characters are identical for any two GUIDs created within
  the same multi-week window, so truncating that early was never actually safe once a test created
  more than one invoice; switched to the untruncated factory already used safely elsewhere. No
  migration needed for this slice -- both features only read/aggregate data that already existed.
  Live verification against the real accumulated dataset: AR Aging's total (530) matched the exact
  sum of Acme Corp's two outstanding invoice balances pulled independently from the Sales Invoices
  list; created a new low-limit customer, posted one invoice within their limit successfully, then
  confirmed a second invoice that would combine to exceed it was rejected with the exact expected
  message. `nx run his-billing:build:development` clean, two new `ar-aging-page`/`ap-aging-page`
  lazy chunks present.
- Browser click-through not attempted, same environment reason as the last eight slices.

**Not** part of this slice: AP has no credit-limit concept (by spec design, not an oversight -- see
above), Overpaid/Refunded aging buckets (this system still only tracks Posted/PartiallyPaid/Paid,
not a partial-overpayment state), a configurable bucket scheme (the four 30-day buckets are
hardcoded), and any UI warning shown *before* posting (the rejection only surfaces once Post is
actually attempted).

## Vertical slice done end-to-end: Customer Credit Notes / Supplier Debit Notes

The twentieth slice: spec §10/§14's Customer Credit Notes and Supplier Debit Notes -- a non-cash
reduction of an invoice's balance for a goodwill adjustment, pricing correction, or similar reason
no money changes hands for. Picked as the next small, already-named gap in the same spirit as the
last two slices, once the Cash Flow/indirect-method and Step 10/11 candidates were confirmed too
large for one slice again.

- **`SalesInvoice.AmountCredited`/`PurchaseInvoice.AmountCredited`** (new fields): `Balance` is now
  `Amount - AmountPaid - AmountCredited` -- a *second*, independent way to reduce what's owed,
  tracked separately from `AmountPaid` because only one of them represents real cash entering the
  business. `ApplyCreditNote`/`ApplyDebitNote` mirror `ApplyPayment`'s validation and status
  transitions exactly (Posted/PartiallyPaid only, overpay-style rejection, Paid once the balance
  reaches zero) -- deliberately reusing the existing Paid/PartiallyPaid statuses rather than adding
  a "Written Off" one, since this system has no such status anywhere yet.
- **`CustomerCreditNote`/`SupplierDebitNote`** (new top-level entities, mirroring `CustomerPayment`'s
  shape): each posts its own two-line Journal Entry -- AR: Dr the invoice's own revenue account, Cr
  its receivable account; AP: Dr the invoice's payable account, Cr its expense account (the mirror
  image, same convention every AR/AP pair this session has followed). No cancellation in this first
  slice, the same scoping precedent `RecordCustomerPaymentCommand` set before `CancelCustomerPaymentCommand`
  existed.
- **`SalesInvoiceDto`/`PurchaseInvoiceDto`** gained `AmountCredited` and a directly-exposed `Balance`
  field (computed in the EF projection itself, `Amount - AmountPaid - AmountCredited`) so the
  frontend's Balance column and the AR/AP Aging reports -- which already just read `invoice.Balance`
  -- picked up credit/debit notes automatically, with no changes needed to the Aging handlers at all.
- **Frontend**: both invoice list pages gained an "Issue Customer Credit Note" / "Issue Supplier
  Debit Note" card (shown only when at least one Posted/PartiallyPaid invoice exists), mirroring the
  Apply Credit/Refund Credit cards' shape on the payment pages -- select invoice, amount, optional
  description.
- **Verified for real**: `dotnet build`/`dotnet test` clean (Domain 585/585 -- 9 new; Application
  518/518 -- 7 new). Migration `AddCreditDebitNotes` applied to the live Postgres database. Full live
  round trip on both AR and AP against the running API: issued a real credit note against an
  outstanding invoice, confirmed the posted Journal Entry's debit/credit lines matched the expected
  accounts and direction exactly (Dr Sales Revenue / Cr Accounts Receivable), confirmed the AR Aging
  report's total for that customer dropped by exactly the credit note amount (530 → 490) with zero
  other changes -- proof `Balance`'s three-way split is internally consistent everywhere it's read,
  not just where it was written. Repeated for AP (debit note reduced a payable balance from 50 to 30,
  AP Aging total dropped from 200 to 180 exactly) and confirmed over-crediting past the remaining
  balance is rejected. `nx run his-billing:build:development` clean, both invoice screens gained
  their new card.
- Browser click-through not attempted, same environment reason as the last nine slices.

**Not** part of this slice: cancelling/reversing a credit or debit note once issued, Sales Return /
Purchase Return (the actual physical-goods-returned workflow spec §81 also lists, needing inventory
integration), and a dedicated list/ledger view of credit and debit notes on their own (they're
visible today only through their effect on the invoice's `AmountCredited`/`Balance` and through the
Journal Entries list).

## Vertical slice done end-to-end: Credit/Debit Note Cancellation

The twenty-first slice: closes the one gap the previous slice explicitly deferred -- cancelling a
mistakenly-issued Customer Credit Note or Supplier Debit Note, mirroring `CancelCustomerPaymentCommand`'s
shape exactly, plus the small list endpoints needed to make Cancel actually reachable from the UI.

- **`CustomerCreditNoteStatus`/`SupplierDebitNoteStatus`** (new enums, Posted/Cancelled, mirroring
  `CustomerPaymentStatus`) and a `Cancel()` domain method on each note entity.
- **`SalesInvoice.UndoCreditNote`/`PurchaseInvoice.UndoDebitNote`** (new domain methods, mirroring
  `UndoPayment`): reverse the note's Journal Entry and roll `AmountCredited` back down.
- **A real bug caught and fixed while writing `UndoCreditNote`**: `UndoPayment`'s existing status
  logic (`Status = AmountPaid == 0 ? Posted : PartiallyPaid`) silently assumed `AmountPaid` was the
  *only* thing that could make Balance less than Amount -- true when it was written, but wrong now
  that `AmountCredited` also reduces Balance independently. A payment cancelled while a credit note
  is still outstanding on the same invoice would have wrongly reported `Posted` (nothing owed at
  all) instead of `PartiallyPaid`. Fixed both `UndoPayment` methods to check `Balance == Amount`
  instead, and added a regression test for exactly this combined scenario on both AR and AP.
  `ApplyPayment`/`ApplyCreditNote` were already correct (they already compared against `Balance`,
  not a single field), so only the two `Undo*` methods needed the fix.
- **`ListCustomerCreditNotesQuery`/`ListSupplierDebitNotesQuery`** (new, per-invoice): the smallest
  possible read surface needed to make Cancel usable at all without building the full ledger view
  the previous slice deliberately deferred -- a flat list of one invoice's notes, not a standalone
  screen.
- **A subtle migration-safety catch**: the new `Status` column's naive default (`""`) would have
  been unparseable back into the enum for the two real Customer Credit Note / Supplier Debit Note
  rows this session's own live verification had already created in the database -- caught before
  applying, fixed the migration to default existing rows to `"Posted"` (the only status that could
  have existed before Cancelled was invented), confirmed via `psql` after applying that both
  pre-existing rows read back correctly.
- **Verified for real**: `dotnet build`/`dotnet test` clean (Domain 593/593 -- 8 new, including the
  `UndoPayment` regression tests; Application 527/527 -- 9 new). Migration
  `AddCreditDebitNoteCancellation` applied to the live Postgres database. Full live round trip on
  both AR and AP: cancelled the exact same credit note and debit note this session had issued in the
  previous slice, confirmed the reversal Journal Entry's lines were the exact debit/credit swap of
  the original, confirmed the invoice's `Balance` returned to its pre-note value, confirmed AR/AP
  Aging's totals for those accounts returned to *exactly* their pre-note values (530 and 200,
  matching the numbers from before the previous slice's live verification ever ran), and confirmed a
  second cancel attempt on the same note is rejected. `nx run his-billing:build:development` clean,
  both invoice screens' credit/debit-note cards now show the invoice's existing notes with a Cancel
  button per Posted one.
- Browser click-through not attempted, same environment reason as the last ten slices.

**Not** part of this slice: a dedicated credit/debit note ledger screen independent of an invoice
(still reachable only from the invoice that has the ones in question), and Sales Return / Purchase
Return (still needs inventory integration, unchanged from the previous slice's note).

## Vertical slice done end-to-end: AR/AP Reconciliation (Subledger to GL)

The twenty-second slice: spec §88 Subledger to GL Reconciliation, the one AR/AP gap the previous
session's own notes said didn't need new architecture -- an internal-control report, not a new
domain feature, so it only reads data every prior slice this session already produces correctly.

- **Deliberately unbounded by fiscal period**, unlike every other report this session (Trial
  Balance/Balance Sheet/Income Statement/Cash Flow all take a period, AR/AP Aging take an "as of"
  date): both sides of a reconciliation need the *same* cutoff to mean anything, and a Sales
  Invoice's running `AmountPaid`/`AmountCredited` totals have no per-transaction date trail that
  would let a *past* cutoff be reconstructed correctly. "Right now" is the only cutoff where the
  subledger side is actually meaningful without a bigger redesign, so that's what this compares --
  documented explicitly as the deliberate scope, not silently assumed.
- **`GetArReconciliationQueryHandler`/`GetApReconciliationQueryHandler`**: for each Accounts
  Receivable/Payable account actually used on an invoice, sums the AR/AP subledger (every Posted/
  PartiallyPaid invoice's current `Balance`, grouped by account) and separately sums that same
  account's own cumulative GL balance (every Posted/Reversed Journal Entry line ever posted to it) --
  the two numbers should always match if every payment, credit note, and debit note posted through
  the commands this session already built, rather than a manual/out-of-band Journal Entry.
  Materializes-then-aggregates-in-memory rather than a SQL-translated `GroupBy`, the same defensive
  pattern every other reporting handler this session uses. AP's GL side uses Credit-minus-Debit
  (matching a liability's natural side) where AR's uses Debit-minus-Credit, mirroring the identical
  asset/liability sign-convention split from the Balance Sheet slice.
- **Tests deliberately prove the report catches a real break, not just a trivial always-zero
  result**: each side has one test with a normal invoice+payment (reconciles to exactly zero) and a
  second test with a manual Journal Entry that touches the receivable/payable account directly
  without going through `ApplyPayment` -- exactly the kind of drift this report exists to catch --
  asserting the exact non-zero `Difference` that produces.
- **Frontend**: two new screens (AR/AP Reconciliation), each a single always-current table (no
  period picker, just a Refresh button) with a green/red tag per account and on the grand total.
- **Verified for real**: `dotnet build`/`dotnet test` clean (Domain 593/593 unchanged -- no domain
  changes, this is a pure read; Application 531/531 -- 4 new). No migration needed. Live verification
  against the full multi-session accumulated dataset was the most convincing capstone check this
  session has produced: **both AR (680.00 = 680.00) and AP (200.00 = 200.00) reconciled to exactly
  zero difference**, proving every invoice, payment, refund, credit note, and debit note posted
  across this entire session -- roughly twenty vertical slices' worth of activity -- kept the
  subledger and GL in perfect sync the whole way through. Then posted a manual Journal Entry
  directly against the AR control account (bypassing every proper command) and confirmed the report
  immediately surfaced the exact 15.00 discrepancy; reversed that entry afterward and confirmed the
  reconciliation returned to zero, leaving no artificial break behind. `nx run
  his-billing:build:development` clean, two new lazy chunks present.
- Browser click-through not attempted, same environment reason as the last eleven slices.

**Not** part of this slice: reconciling *as of* a specific past date (only "right now" is
supported, documented as a deliberate scope decision above), Inventory/Fixed Asset/Bank/Tax
reconciliation (the other four differences spec §115's Reconciliation Center dashboard lists,
none of those subledgers exist yet), and a combined dashboard view (AR and AP are two separate
screens, not one Reconciliation Center).

## Vertical slice done end-to-end: Statement of Changes in Equity

The twenty-third slice: with AR/AP's own gap list essentially exhausted, picked up spec §6's
Statement of Changes in Equity -- reachable the same way Cash Flow Statement was, by extending the
existing `PeriodToDateActivity`-based reporting family rather than needing FX or inventory work.

- **Deliberately separates `EquityAccounts` (each Equity account's own cumulative GL activity,
  cumulative-since-fiscal-year-start like Balance Sheet/Income Statement) from `NetIncomeForPeriod`**,
  rather than folding Net Income into an Equity account the way a real close would: this system has
  no period-end closing process yet (spec §116-119) to actually perform that transfer, the exact
  same documented gap the Balance Sheet's own "Unclosed Net Income" tag already carries. Rather than
  silently ignoring the gap, this statement makes it explicit with two totals side by side --
  `TotalEndingEquity` (what the raw Equity accounts show today, identical to the Balance Sheet's own
  Equity section) and `ImpliedEndingEquityIfClosed` (what it would become if Net Income were
  actually closed into Equity, i.e. `TotalEndingEquity + NetIncomeForPeriod`).
  `BeginningBalance` is always zero per account, the same Opening-Balances gap (spec §5) as every
  other statement.
- Deliberately did **not** try to generalize the `BuildSection`-shaped helper duplicated across
  `GetBalanceSheetQueryHandler`/`GetIncomeStatementQueryHandler` into a shared abstraction for this
  third, differently-shaped consumer -- the actual computation is a five-line LINQ `Where`/`Select`/
  `Sum`, and forcing a shared generic method across three different DTO shapes would be more
  machinery than the problem needs.
- **Verified for real**: `dotnet build`/`dotnet test` clean (Domain 593/593 unchanged -- pure read;
  Application 533/533 -- 2 new). No migration needed. Live verification tied together three
  Financial Statements and the fundamental accounting equation in one pass: created a real Equity
  account (this system had none anywhere in its multi-session demo data until now) and posted an
  owner-contribution entry, then confirmed `TotalEndingEquity` (800.00) matched the Balance Sheet's
  own `TotalEquity` exactly, and that `Assets (4560.00) = Liabilities (1610.00) + Equity (800.00) +
  Unclosed Net Income (2150.00)` held exactly -- proof this new statement, the Balance Sheet, and
  the Income Statement all agree with each other and with double-entry itself. `nx run
  his-billing:build:development` clean, new `statement-of-changes-in-equity-page` lazy chunk
  present.
- Browser click-through not attempted, same environment reason as the last twelve slices.

**Not** part of this slice: Retained Earnings as its own tracked account/statement (spec §6 lists it
separately; without period-end closing there's nothing to retain yet), and any actual closing
entries -- this statement explains the unclosed-Net-Income gap, it doesn't fix it.

## Vertical slice done end-to-end: Bank Accounts (Deposits / Withdrawals / Transfers)

The twenty-fourth slice, and the first to leave AR/AP's own family of reports: with the roadmap's
Phase 2 Inventory accounting-integration step (§22-27) needing invasive changes to a different,
actively-developed module's core ledger entity (`InventoryTransaction`, owned by a separate branch's
recent correctness/security pass per `docs/backend/2026-08-25-refactor-and-branch-merges.md`) rather
than a Billing-only change, picked up Cash/Bank (spec §28-35) instead -- squarely inside Billing's
own domain, next in the Phase 2 sequence, and with zero prior Cash/Bank code to conflict with.
Scoped to a first, well-bounded piece: Bank Accounts and the three transaction types that touch the
GL directly (Deposit/Withdrawal/Transfer), not the full §28-35 surface.

- **`BankAccount` is a subledger master entity linked to a GL `Account`**, the same shape Customer/
  Supplier already use above AR/AP -- the application layer enforces the linked account is an
  active, posting, `IsCashAccount`-flagged account (and not already claimed by another bank account)
  at creation time, the same division of responsibility `Account`'s own posting-account check
  follows.
- **`BankTransaction` is an immutable per-account ledger row, not a mutable balance** -- a bank
  account's running balance is whatever its linked GL `Account` shows in the Trial Balance,
  consistent with this session's "derive, don't store" precedent (`StockBalance`'s own doc comment
  in Inventory). `BankTransaction` exists purely as an audit/display trail (number, type, amount,
  counterparty account, the Journal Entry it belongs to), the same role `CustomerPayment` plays
  alongside its own auto-posted Journal Entry.
- **A Transfer posts one Journal Entry but two `BankTransaction` rows** (`TransferOut` on the source,
  `TransferIn` on the destination), both pointing at the same `JournalEntryId` -- so each bank
  account's own transaction history reads correctly in isolation without needing to know it was part
  of a transfer. Deposit/Withdrawal's other side is an arbitrary caller-chosen GL account (offset
  account); Transfer's other side is always another bank account's own GL account -- enforced by
  looking up both `BankAccount`s rather than accepting a raw account id for the destination.
  Deliberately re-added a same-account guard directly in the handler (not just the FluentValidation
  rule) after realizing the handler-level test would otherwise pass without one -- the same
  belt-and-suspenders shape `RecordCustomerAdvanceCommandHandler`'s own `SameAccount` check already
  follows.
- **No cancellation yet** for any of the three transaction types (unlike Customer/Supplier Payments'
  `Cancel`) -- recording one is itself the source financial event the same way a payment is, and
  Cancel is a natural, cheap follow-up once a real need for it shows up here; noted directly in
  `BankTransaction`'s own doc comment rather than silently omitted.
- **Verified for real**: `dotnet build` clean (6 pre-existing warnings, 0 new). `dotnet test` clean
  -- Domain 605/605 (12 new), Application 548/548 (15 new), covering the domain invariants plus each
  handler's success path (balanced JE, correct DTOs) and failure paths (inactive/missing accounts,
  non-cash GL account, GL account already claimed, closed fiscal period, same-account transfer).
  Migration `AddBankAccounts` applied to the live database (two brand-new tables, no existing-row
  default-value concern); `dotnet ef migrations has-pending-model-changes` confirms the model and
  database agree. `nx run his-billing:build:development` clean, new `bank-account-list-page` lazy
  chunk present. Live end-to-end against the running API: created a second cash-flagged GL account
  (`1020` Bank -- Payroll) and two `BankAccount`s over it and the existing `1010` Cash account,
  posted a $5,000 deposit (offset Sales Revenue), a $200 withdrawal (offset Office Supplies
  Expense), and a $1,000 transfer between the two bank accounts, then confirmed each side's
  transaction history shows the correct type/counterparty/shared journal entry id and that the
  Trial Balance still balances (20,070.00 = 20,070.00) with `1010`/`1020` reflecting exactly the
  expected net movement.
- Browser click-through not attempted, same environment reason as the last thirteen slices; left the
  demo bank accounts/transactions in place as real, working example data (consistent with every
  prior slice's live-verification postings still visible in this session's Trial Balance today),
  rather than an unreachable rollback.

**Not** part of this slice: Petty Cash (§29), Cash Boxes/Cashier Sessions/Cash Reconciliation (§30),
IBAN/SWIFT validation beyond free-text fields, Treasury/Cash Position/Forecasting (§32), Cheques
(§33), and Bank Reconciliation / Bank Statement Import (§34-35) -- each is its own follow-up slice on
top of the `BankAccount` foundation this one lays down.

## Vertical slice done end-to-end: Bank Reconciliation (matching + adjusted-balance)

The twenty-fifth slice, and the first of Bank Accounts' own documented follow-ups: matching a bank
account's own `BankTransaction` history against a real bank statement (spec §34), the highest-value
gap now that the ledger itself exists (an unreconciled bank account is close to useless in practice).

- **`BankReconciliation` is a session aggregate, `BankStatementLine` its child** -- the exact
  Allocations-on-a-parent shape `CustomerPayment` already established, right down to needing the
  same `dbContext.<ChildSet>.Add(...)` workaround for EF inferring a newly-added child of an
  already-persisted parent as `Modified` rather than `Added` when a line is added to an
  already-saved reconciliation.
- **Matching is one-to-one only** (spec §34 lists one-to-many/many-to-one too, e.g. several
  transactions clearing as a single bank line) -- deliberately deferred; a unique filtered index on
  `BankStatementLine.MatchedBankTransactionId` (`WHERE NOT NULL`) enforces at the database level that
  a transaction can never be matched twice, with the application layer checking the same thing
  first for a clean 409 instead of a raw constraint violation.
- **`AdjustedBankBalance` uses the standard formula**: the statement's own ending balance, plus
  deposits/transfers-in the books already show but the bank hasn't cleared yet (outstanding,
  unmatched as of the statement date), minus withdrawals/transfers-out in the same boat. It's
  compared against `BookBalance` -- the linked GL account's own running balance, summed straight
  from `JournalEntryLine`s up to the statement date rather than trusted from anywhere else, the same
  "derive, don't store" precedent `GetStockBalanceQueryHandler` and this session's other
  reconciliation-shaped reports already follow (see `GetArReconciliationQueryHandler`'s identical
  materialize-then-aggregate comment, reused verbatim here). `Difference` is the two, compared.
- **`Complete` doesn't block on unmatched lines** -- an incomplete match is exactly what Difference
  Detection/Bank Fees Detection/Missing Transaction Detection (§34) are *for*, not something worth
  blocking a session over; the frontend surfaces it instead (a red-bordered Difference card, and a
  confirm-to-proceed dialog if the user tries to complete with a nonzero difference anyway).
- **Verified for real**: `dotnet build` clean (6 pre-existing warnings, 0 new). `dotnet test` clean
  -- Domain 619/619 (14 new), Application 565/565 (17 new) including two tests that build a full
  GL history via real posted `JournalEntry`s and assert the exact computed `BookBalance`/
  `AdjustedBankBalance`/`Difference`, one proving zero when everything reconciles and one proving a
  deliberately-wrong statement balance surfaces as a nonzero difference (the same "prove it catches
  a real discrepancy" bar the AR/AP Reconciliation slice set). Migration `AddBankReconciliations`
  applied to the live database (two brand-new tables). `nx run his-billing:build:development` clean,
  new `bank-reconciliation-page` lazy chunk. Live end-to-end against the running API: a fresh GL
  cash account and bank account (avoiding entanglement with this session's accumulated demo
  history), three transactions (a $1,000 deposit, a $50 withdrawal, and a second $100 deposit
  deliberately left off the statement), a reconciliation session with a $950 statement ending
  balance and two matched lines, confirming `BookBalance` (1,050.00) = `AdjustedBankBalance`
  (950.00 statement + 100.00 outstanding deposit) with `Difference` = 0.00 and the $100 transaction
  correctly surfaced as the sole outstanding item; also confirmed live that re-matching an
  already-matched transaction 409s, that `Complete` succeeds and is reflected in the session list,
  and that adding a line to a Completed session correctly 400s.
- Browser click-through not attempted, same environment reason as the last fourteen slices.

**Not** part of this slice: one-to-many/many-to-one matching, automatic/suggested matching (spec
§34 lists both -- this is manual-only), Bank Fees/Missing Transaction Detection as a distinct
guided workflow (the unmatched-transactions list and nonzero Difference already surface the same
information, just not with a dedicated "add the missing fee" shortcut), and Bank Statement Import
(§35, CSV/OFX/bank API -- lines are entered one at a time by hand in this slice).

## Vertical slice done end-to-end: Petty Cash (Fund / Expense / Replenish / Settle)

The twenty-sixth slice, and Cash/Bank's own next self-contained follow-up (spec §29) -- a simpler
piece than Bank Reconciliation in one respect (no matching workflow needed) but the first slice
this session where the *timing* of GL posting is the interesting design decision, not the posting
itself.

- **An imprest fund, modeled the way one actually works**: `Fund`/`Replenishment`/`Settlement` post
  a Journal Entry immediately (same shape as `BankAccount`'s Deposit/Withdrawal); `Expense`
  deliberately posts nothing -- it's a voucher against the float that only reaches the GL once a
  `Replenishment` reimburses it, `ExpenseAccountId` recording which GL expense account it'll be
  charged to at that point. `PettyCashFund`/`PettyCashTransaction` otherwise mirror
  `BankAccount`/`BankTransaction`'s subledger-over-a-GL-account shape exactly, right down to the
  balance being derived (never stored) by summing the ledger.
- **Replenish groups outstanding vouchers by expense account** -- one Journal Entry line per
  distinct account (summed across however many vouchers used it), Cr the source account for the
  total, then marks every reimbursed voucher with the resulting transaction's id
  (`ReplenishmentTransactionId`, the same link-field shape `BankStatementLine.MatchedBankTransactionId`
  already established). Replenishing with nothing outstanding is rejected rather than silently
  posting a zero-amount entry.
- **Settle requires every voucher already reimbursed** -- closing a fund with vouchers still
  outstanding would leave them permanently unrecorded in the GL, so it's rejected with a count of
  what's still owed rather than silently writing them off. Returns whatever cash remains to a
  caller-chosen account and deactivates the fund; a fund settled at exactly zero balance (nothing
  to return) skips posting an entry entirely rather than trying to post a zero-amount one.
- **Verified for real**: `dotnet build` clean (6 pre-existing warnings, 0 new). `dotnet test` clean
  -- Domain 635/635 (16 new), Application 576/576 (11 new) including a full-cycle integration test
  that walks Fund -> two Expenses -> Replenish -> a third Expense -> a blocked Settle -> a second
  Replenish -> a final Settle through the real handlers, asserting the derived balance and the exact
  Journal Entry lines at each step (not just the end state). Migration `AddPettyCash` applied to the
  live database (two brand-new tables). `nx run his-billing:build:development` clean, new
  `petty-cash-page` lazy chunk. Live end-to-end against the running API: a fresh fund funded with
  $500, two vouchers ($30 Office Supplies, $45 Travel) left unposted, replenished (confirmed the
  Journal Entry carries exactly two expense-account debit lines totaling 75 and one bank credit
  line), a third $20 voucher confirmed to block Settlement until reimbursed, then a final Replenish
  and Settle bringing the fund's own balance to exactly $0.00 and the fund to `Inactive` --
  cross-checked against the Trial Balance, which still balanced exactly (22,315.00 = 22,315.00)
  with the Petty Cash account itself netting to $0.00 and the brand-new Travel Expense account
  showing exactly $45.00.
- Browser click-through not attempted, same environment reason as the last fifteen slices.

**Not** part of this slice: Cash Boxes/Cashier Sessions (§30, a separate concept from an imprest
fund), Custodian as a real Employee/AppUser link (`CustodianName` is free text, matching
`BankAccount.BankName`'s own precedent), and enforcing `ImprestAmount` at Fund/Replenish time
(informational only -- the caller decides how much to actually fund or replenish, the same
"simplest correct" choice this session made for `Customer.CreditLimit`).

## Vertical slice done end-to-end: Cheques (Incoming / Outgoing, full lifecycle)

The twenty-seventh slice, and Cash/Bank's own next self-contained follow-up (spec §33) -- its own
lifecycle (Recorded/Deposited/Cleared/Bounced/Cancelled) rather than a workflow layered on Bank
Reconciliation or Petty Cash, but the third slice in a row where *when* something posts to the GL
is the real design decision, not the posting mechanics themselves.

- **One `Cheque` entity, one shared `ChequeStatus` enum, two different meanings for the same first
  state** -- `Recorded` means "already posted" for an Outgoing cheque (writing and handing one over
  is itself the payment event, mirroring `BankTransaction`'s Withdrawal) but "not yet posted" for an
  Incoming one (mirroring `PettyCashTransaction`'s Expense) until it's explicitly `Deposit`ed. Rather
  than two parallel entities or two parallel status enums for what's otherwise the same lifecycle
  shape, `JournalEntryId`'s presence (or absence) is the single source of truth for whether a given
  cheque has reached the GL yet -- `Clear`/`Bounce` both check it directly rather than branching on
  `Direction`.
- **`Bounce` reverses whatever the original Journal Entry posted** (debit/credit swapped), the same
  `JournalEntry.CreateReversal` + `MarkReversed` pair `CancelCustomerPaymentCommandHandler` already
  established -- reused directly rather than re-derived. `Cancel` is the one method that has to
  branch: if `JournalEntryId` is set
  (an Outgoing cheque, always) a reversal is required; if it's null (an Incoming cheque cancelled
  before ever being deposited) one must *not* be supplied, since there's nothing to reverse. One
  method, one runtime check, rather than two separate `CancelPosted`/`CancelUnposted` methods.
- **`JournalEntryId`/`ReversalJournalEntryId` are plain columns, not FK relationships** -- two
  separate soft references to the same target type with no navigation property, the same choice
  `JournalEntry`'s own `ReversedByJournalEntryId`/`ReversalOfJournalEntryId` already made; declaring
  both as `HasOne<JournalEntry>()` risked an unnecessary EF Core ambiguity for zero real benefit over
  the existing precedent.
- **Verified for real**: `dotnet build` clean (6 pre-existing warnings, 0 new). `dotnet test` clean
  -- Domain 655/655 (20 new), Application 586/586 (10 new) covering both directions' full lifecycle
  through the real handlers (Issue/Clear, Issue/Bounce, Issue/Cancel, Record/Deposit/Clear,
  Record/Cancel-before-deposit, Record/Deposit/Bounce) plus the cross-direction guard failures
  (depositing an Outgoing cheque, bouncing a never-posted Incoming one, cancelling a posted cheque
  without reversal details, duplicate cheque numbers on one bank account). Hit and fixed a
  test-only EF identity-map conflict along the way: reusing one `DbContext` across several
  sequential handler calls in the same test (no HTTP-request boundary to give each a fresh context,
  unlike production) left an entity tracked from an earlier `Add`/verification read, which a later
  handler's `AsNoTracking` reload-then-`Update` then collided with -- fixed by clearing the change
  tracker between steps, a test-fixture-only concern with no production implication. Migration
  `AddCheques` applied to the live database (one brand-new table). `nx run
  his-billing:build:development` clean, new `cheque-page` lazy chunk. Live end-to-end against the
  running API: issued a $350 outgoing cheque (confirmed it posted immediately, Dr Accounts Payable /
  Cr Bank) and recorded a $600 incoming cheque (confirmed zero Journal Entries existed for it yet),
  then deposited the incoming one (Dr Bank / Cr Sales Revenue) and bounced the outgoing one
  (confirmed the reversal entry and that the original was marked Reversed) -- the Trial Balance
  still balanced exactly (23,615.00 = 23,615.00) afterward.
- Browser click-through not attempted, same environment reason as the last sixteen slices.

**Not** part of this slice: one-to-many/many-to-one Bank Reconciliation matching against cheques
specifically (a cheque's own `BankTransaction` counterpart doesn't exist yet -- Cheques and Bank
Transactions are still two separate ledgers), Cheque Books/numbering ranges, and post-dated cheque
reminders/scheduling (`DueDate` is captured and stored but nothing acts on it yet).

## Vertical slice done end-to-end: Price Lists (Sales Pricing tier resolution)

The twenty-eighth slice, and Step 11 Sales's first piece -- picked over continuing further into
Cash/Bank's own smaller remaining candidates (Treasury/Forecasting, one-to-many bank matching, Bank
Statement Import) since Cash/Bank's core surface was already reasonably complete after four slices
(Bank Accounts, Bank Reconciliation, Petty Cash, Cheques), and because Price Lists (§17-18) is
reachable without the Inventory *write*-path concern that blocks the rest of Sales/Purchasing
(Quotation → Sales Order → Reservation → Delivery Note all need to reserve/move real stock).

- **The first Billing entity to reference Inventory's own `Item`** -- read-only, via a plain FK
  (`PriceListLine.ItemId` → `inventory.Items`), with zero changes to any Inventory file. This is a
  fundamentally different risk profile from the Inventory-integration work this session already
  deferred (see the Bank Accounts slice's own note): reading a stable, already-existing entity by id
  from a brand-new Billing-owned table cannot collide with another team's in-flight work the way
  modifying `InventoryTransaction`'s own signature would have. `IApplicationDbContext` already
  exposes `DbSet<Item>` (every module's entities live in one shared context), so this required no
  cross-project wiring -- just a normal EF relationship, confirmed by the generated migration
  emitting a clean cross-schema FK (`billing.PriceListLines` → `inventory.Items`) with no changes to
  Inventory's own migration history at all.
- **One list, one currency** (spec §17's "Currency Pricing") rather than a currency per line --
  a distinct list per currency (e.g. "Wholesale -- USD" vs "Wholesale -- EUR") is simpler to reason
  about and matches how the spec's own example list names are already organized by audience, not
  currency.
- **Deterministic tier resolution, not first-match**: among however many `PriceListLine`s qualify
  for a given item/quantity/date, `GetItemPriceQueryHandler` picks the one with the highest
  qualifying `MinimumQuantity` (the deepest discount the order size earns), and among ties for that,
  the most recently effective one (so a newer promotional line intentionally supersedes an older
  base line covering the same quantity tier). Deliberately no overlap validation at write time --
  the resolution order is what makes overlapping lines resolve correctly, the same way a real price
  list built by hand over time would need to.
- **Verified for real**: `dotnet build` clean (6 pre-existing warnings, 0 new). `dotnet test` clean
  -- Domain 672/672 (17 new), Application 601/601 (15 new) including eight resolution-specific
  tests that build a realistic four-tier price list (a base tier, two bulk-discount tiers, and a
  date-bounded summer promotion) and assert the exact winning tier for eight different quantity/date
  combinations, including the tie-break between a min-qty-0 promotion and a min-qty-0 base tier, and
  proving a large order during the promotion window still resolves to the deeper bulk discount
  rather than the promotion (`MinimumQuantity` always outranks recency). Migration `AddPriceLists`
  applied to the live database (two brand-new tables). `nx run his-billing:build:development` clean,
  new `price-list-page` lazy chunk -- including a small local `ItemLookupService` calling
  Inventory's own unmodified `/inventory/items` endpoint for the item picker, the same
  read-only-cross-module-consumption pattern the backend change follows. Live end-to-end against
  the running API: created a real Item (category, unit of measure, item -- Inventory's first ever,
  via its existing unmodified API) and a two-tier price list (10.00 base, 8.50 at 10+ units),
  confirmed quantity 1 resolves to 10.00 and quantity 15 resolves to 8.50, and confirmed a
  before-any-line date correctly 404s.
- Browser click-through not attempted, same environment reason as the last seventeen slices.

**Not** part of this slice: the Quotation → Sales Order → Reservation → Delivery Note → Sales
Invoice pipeline (§16, needs Inventory stock reservation/movement -- the write-path concern this
slice specifically avoided), Sales Representatives/Commission/Targets (§19, its own, unrelated
follow-up), Customer-specific/Customer-Group pricing (§17 lists both; only list-level pricing
exists so far, no per-customer override), and removing/updating an existing line (lines are
append-only in this slice, matching how a real price list accumulates tiers over time rather than
editing history).

## Vertical slice done end-to-end: Sales Representatives (Revenue / Commission by Salesperson)

The twenty-ninth slice, and Sales's second piece -- Price Lists' own "Not part of this slice" note
flagged §19 as its immediate, unrelated follow-up, and like Price Lists, it needs no Inventory
write integration (attribution is a pure Billing-side tag on a `SalesInvoice`).

- **A salesperson is assigned after the fact, not baked into invoice creation** -- a new
  `AssignSalespersonToSalesInvoiceCommand` sets (or clears, with a null id) `SalesInvoice.SalespersonId`,
  the same after-the-fact-dimension pattern `Account.Reclassify` already established for Cash Flow
  classification. This kept the blast radius on `SalesInvoice.Create` and its 14 existing call sites
  at exactly zero -- the alternative (adding a `SalespersonId` parameter to `Create` itself) would
  have touched every one of them for a dimension that, like cash-flow classification, usually gets
  decided independently of when the invoice itself is drafted.
- **Revenue by Salesperson only counts invoices that actually posted** (Posted/PartiallyPaid/Paid)
  within one fiscal period -- a Draft isn't revenue yet, a Voided/Cancelled one never was. Commission
  is a flat `CommissionPercentage` of that sum; Gross Profit by Salesperson (spec §19's other named
  metric) is deliberately not built, since it needs a cost basis per invoice this system doesn't
  have yet (Inventory Valuation, spec §235.Q's own Final Deliverable, itself blocked on the same
  Inventory-write concern this whole Sales phase has been navigating around).
- **Verified for real**: `dotnet build` clean (6 pre-existing warnings, 0 new). `dotnet test` clean
  -- Domain 684/684 (12 new), Application 611/611 (10 new) including a revenue-arithmetic test that
  builds a realistic eight-invoice mix (Draft, Posted, PartiallyPaid, Paid, Voided, Cancelled,
  unattributed, and a different-fiscal-period invoice) and asserts the exact resulting sum (1,000
  from three real invoices) and commission (100 at a 10% rate), proving every excluded case is
  excluded for the right reason, not just that a number came back. Hit and fixed the same
  invoice-number-truncation collision this session already root-caused once before (creating eight
  `SalesInvoice`s in one test needs the untruncated number factory, not `[..8]`). Migration
  `AddSalespeople` applied to the live database (a nullable `SalespersonId` column added to the
  existing `SalesInvoices` table -- safe for existing rows, since null already means exactly
  "unattributed"). `nx run his-billing:build:development` clean, new `salesperson-list-page` lazy
  chunk, plus an inline salesperson picker added to the existing Sales Invoices list page. Live
  end-to-end against the running API: created a salesperson at a 10% rate, assigned them to a real
  $1,000 invoice, posted it, and confirmed performance showed exactly 1,000 revenue / 100 commission
  -- then cleared the assignment and confirmed performance dropped back to exactly zero.
- Browser click-through not attempted, same environment reason as the last eighteen slices.

**Not** part of this slice: Sales Team/Territory rollups, tiered/rule-based Commission Rules (§19
lists both; this slice is one flat rate per salesperson), Sales Targets/Target Achievement, and
Gross Profit by Salesperson (needs Inventory Valuation, noted above).

## Vertical slice done end-to-end: Fixed Assets (Depreciation)

The thirtieth slice, and a fresh module pivot rather than a Sales/Cash-Bank follow-up -- chosen
specifically because it has zero dependency on Inventory or on invoice line items (unlike the rest
of Sales/Purchasing), continuing this session's running strategy of avoiding any change that would
touch Inventory's own write path while it's owned by another actively-developed branch.

- **Registering an asset posts no Journal Entry** -- the Fixed Asset Register only tracks an asset
  for depreciation purposes; its acquisition is assumed already recorded elsewhere (a Purchase
  Invoice or manual entry), the same reasoning an incoming `Cheque` stays unposted until actually
  deposited. The first real GL event is a depreciation run.
- **`MonthlyDepreciationAmount`, `AccumulatedDepreciation`, and `NetBookValue` are all derived, never
  stored** -- `MonthlyDepreciationAmount` is a computed property on `FixedAsset`
  (`(AcquisitionCost - ResidualValue) / UsefulLifeMonths`, rounded to 4 decimals);
  `AccumulatedDepreciation`/`NetBookValue` are derived by summing the asset's own immutable
  `DepreciationEntry` ledger, the same "derive, don't store" rule this session's other
  subledger balances already follow.
- **Straight-line only, deliberately** -- `DepreciationMethod` contains only `StraightLine`; spec
  §38 also lists Declining Balance, Double Declining Balance, and Units of Production, left out
  rather than added as enum values with no working calculation behind them.
- **Depreciation amount is clamped to the residual value** -- `RunDepreciationCommandHandler` posts
  `Math.Min(asset.MonthlyDepreciationAmount, remainingDepreciable)`, so the final run of an asset's
  useful life never depreciates past its residual value even when `UsefulLifeMonths` doesn't divide
  the depreciable base evenly. A DB-level unique index on `(FixedAssetId, PeriodEndDate)` backstops
  the same-period-twice case at the database level, mirroring `BankStatementLine`'s unique filtered
  index from the Bank Reconciliation slice.
- **Dispose is a Write-Off only** (spec §37's simplest disposal) -- posts Dr Accumulated
  Depreciation (if any), Dr a caller-chosen Loss on Disposal account for the remaining net book
  value (if any), Cr the asset's own cost account for the full original cost; either debit line is
  omitted if it would be zero. Sale/Revaluation/Impairment/Transfer/Split/Merge (the rest of §37)
  are not built.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  703/703 (19 new: `FixedAssetTests` covering every `Create` validation path, the
  `MonthlyDepreciationAmount` calculation with and without a residual value, and the
  Active→Disposed transition plus re-dispose-throws; `DepreciationEntryTests` covering its own
  `Create` validation), Application 614/614 (3 new: a full lifecycle test walking Create → nine
  monthly depreciation runs on an 11000/2000-residual/9-month asset (proving the exact 1000/month
  arithmetic, the same-period-twice rejection, the final run's clamp down to the 2000 residual
  instead of overshooting, and the post-fully-depreciated rejection) → Dispose (asserting the exact
  9000/2000/11000 JE amounts) → blocked re-dispose and blocked post-dispose depreciation; plus
  duplicate-code-conflict and inactive-account-rejection tests). Hit the same EF Core
  already-tracked-entity conflict this session hadn't hit before in quite this shape -- reusing one
  `SqliteInMemoryFixture`'s `DbContext` across a whole lifecycle test left the `FixedAsset` instance
  from `Create` tracked, so `DisposeFixedAssetCommandHandler`'s later `AsNoTracking` re-fetch-then-
  `Update` collided with it; fixed the same way `ChequeLifecycleTests` already does, with a
  `ChangeTracker.Clear()` right after the creating call. Migration `AddFixedAssets` (two brand-new
  tables, `FixedAssets` and `DepreciationEntries`) applied to the live database;
  `has-pending-model-changes` confirmed clean afterward. `nx run his-billing:build:production`
  clean, new `fixed-asset-list-page` lazy chunk. Live end-to-end against the running API: created
  three new GL accounts (Accumulated Depreciation - Equipment, Depreciation Expense, Loss on
  Disposal of Assets) alongside the existing `1500 Equipment` account, registered a real asset
  (5000 cost, 500 residual, 3-month life -- 1500/month), ran depreciation for two real fiscal
  periods (confirmed `accumulatedDepreciation: 3000` / `netBookValue: 2000` via the list endpoint),
  disposed it (confirmed the Disposed status, a blocked re-dispose, and a blocked post-dispose
  depreciation run), and cross-checked the Trial Balance before and after disposal -- balanced at
  27615/27615 mid-cycle and 32615/32615 after disposal, with Accumulated Depreciation net to exactly
  zero and Loss on Disposal showing exactly the 2000 net book value written off. Confirmed the same
  data rendering correctly in the actual browser at `localhost:8090/billing/fixed-assets` after
  logging in as `admin` -- the disposed `FA-LIVE-1` row showing the identical 5,000/1,500/3,000/2,000
  figures the API returned.
- While investigating a real user-reported bug this same session ("white screen" on
  `localhost:8090/billing`), found port 4202 was serving a stale static build via `http-server`
  with no `/billing/` base-path awareness (every asset 404'd internally and silently fell back to
  serving `index.html`, which the browser then rejected as an invalid JS module). Fixed by stopping
  that process and starting the real `nx run his-billing:serve` Angular dev server instead --
  confirmed fixed both via `curl` (correct `text/javascript` content type) and, this slice, by
  loading the new Fixed Assets page in a real browser session without incident.

**Not** part of this slice: Declining/Double-Declining Balance and Units of Production depreciation
methods, Asset Sale/Revaluation/Impairment/Transfer/Split/Merge disposal types (only Write-Off),
and Asset Categories/Depreciation Schedules as their own entities (spec §36 mentions both; this
slice tracks everything directly on `FixedAsset` since nothing yet needs the extra indirection).

## Vertical slice done end-to-end: Fixed Assets (Sale)

Picked up the very first item that Fixed Assets' own "Not part of this slice" note above still had
open: Sale, the second of §37's six disposal types (Write-Off already built; Revaluation/Impairment/
Transfer/Split/Merge remain documented follow-ups). A brand-new `SellFixedAssetCommand` alongside
the existing `DisposeFixedAssetCommand` -- no new domain entity, no new domain method (reuses
`FixedAsset.MarkDisposed()`, since a sale ends in the same terminal Disposed status a write-off
does), no migration.

- **Real proceeds plus a gain-or-loss plug, not just a write-off** -- Dispose only ever debits a
  loss (the whole remaining net book value, since nothing was received for it); Sell can go either
  way. `gainOrLoss = SaleProceeds - NetBookValue`: positive credits the caller-chosen
  `GainOrLossAccountId` (a gain), negative debits the same account (a loss), and exactly zero omits
  the line entirely -- one account serves both directions rather than requiring two separate Gain/
  Loss accounts, the simplest version that's still real double-entry. Proven algebraically and by
  test that every branch still balances Dr = Cr: `SaleProceeds + AccumulatedDepreciation` always
  nets to `AcquisitionCost` plus whichever side the gain/loss plug lands on.
- **Extends, doesn't touch, Dispose** -- `DisposeFixedAssetCommand`/`Handler` are completely
  untouched; Sell is a sibling command in its own `SellFixedAsset/` folder, reusing the exact same
  guard-clause shape (active-asset check, active-posting-account checks, open-fiscal-period check,
  `accumulatedDepreciation` summed from `DepreciationEntries`) with its own `FixedAssetSale` journal
  entry `sourceType` to keep the two disposal paths distinguishable in the ledger.
- **Verified for real**: `dotnet build` clean (0 new warnings, 0 new errors). `dotnet test` clean --
  Domain unchanged at 1023/1023 (no new domain code), Application 1073/1073 (5 new
  `FixedAssetSaleLifecycleTests`: proceeds-above-NBV posts a credit gain, proceeds-below-NBV posts a
  debit loss, proceeds-exactly-at-NBV omits the gain/loss line and drops to exactly 3 JE lines,
  re-selling an already-disposed asset is blocked, an inactive proceeds account is rejected) --
  every test also asserts the JE's own debit/credit sums match exactly. No migration needed;
  `has-pending-model-changes` confirmed clean. `nx run his-billing:build:production` clean --
  extends the existing `fixed-assets` route (no restart needed, only the backend was restarted for
  the new endpoint), adding Proceeds/Gain-or-Loss account selectors to the existing toolbar and a
  new "Sell Asset" form card mirroring the existing "Add Commission Rule"-style scoped-to-selection
  card pattern. Live end-to-end against the running API: created a real `6910 Gain/Loss on Disposal
  of Assets` account, registered a real asset (12000 cost, 12-month life), ran one depreciation
  period (NBV down to 11000), sold it for 13000 -- confirmed the exact JE (Dr Cash 13000, Dr
  Accumulated Depreciation 1000, Cr Equipment 12000, Cr Gain/Loss 2000, balanced 14000/14000) and the
  asset flipping to Disposed -- then reversed the JE via the existing `JournalEntriesController`
  reverse endpoint as cleanup, confirming the 6910 account net back to zero on the Trial Balance
  afterward. Confirmed the new Proceeds Account / Gain-or-Loss Account toolbar selectors and updated
  page copy rendering correctly in a real browser session at `localhost:8090/billing/fixed-assets`.

**Not** part of this slice: Declining/Double-Declining Balance and Units of Production depreciation
methods, Revaluation/Impairment/Transfer/Split/Merge (the four remaining §37 disposal/adjustment
types), and Asset Categories/Depreciation Schedules as their own entities -- unchanged from the
original slice's own note.

## Vertical slice done end-to-end: Fixed Assets (Impairment)

Took the next of Fixed Assets' own remaining §37 items after Sale: Impairment, a one-off write-down
recognizing the asset's recoverable value has fallen below its net book value -- distinct from the
systematic per-period depreciation charge, and distinct from a disposal (the asset stays Active).
A new `AssetImpairment` entity (mirroring `DepreciationEntry`'s own immutable-ledger shape exactly),
its own command/query pair, and updates to three existing handlers so impairment is honored
everywhere net book value is computed.

- **Shares the asset's own Accumulated Depreciation account rather than adding a second contra-asset
  account** -- both depreciation and impairment represent the same thing on the balance sheet (value
  written off the asset's original cost), so `RecordAssetImpairmentCommandHandler` posts Dr the
  caller-chosen Impairment Loss account, Cr the asset's existing `AccumulatedDepreciationAccountId`.
  This keeps `FixedAsset` itself unchanged (no new FK) and means `DisposeFixedAssetCommandHandler`
  and `SellFixedAssetCommandHandler` both needed a small update: the amount they clear from that
  account, and the residual net book value they write off, must now be
  `accumulatedDepreciation + accumulatedImpairment` combined, not depreciation alone.
- **Feeds back into `RunDepreciation`'s own clamp** -- an impairment already wrote part of the book
  value off outside the systematic schedule, so its own remaining-depreciable ceiling
  (`AcquisitionCost - ResidualValue - accumulatedDepreciation`) now also subtracts accumulated
  impairment, otherwise depreciation could keep charging past the asset's real net book value toward
  (or past) its residual value. Proven by test: an asset impaired down to 500 of remaining book value
  clamps its next depreciation run to exactly 500, not the usual 1000/month, and is correctly
  reported `Depreciation.FullyDepreciated` after that.
- **Cannot impair below zero book value** -- `ImpairmentAmount` is rejected if it exceeds the asset's
  current net book value (`AssetImpairment.ExceedsNetBookValue`).
- **A unique index on `(FixedAssetId, ImpairmentDate)`** backstops one-impairment-per-asset-per-date,
  the same "don't let the same thing get recorded twice" guard `DepreciationEntry` already uses.
- **Found and fixed a real pre-existing bug while building this**: `RecordAssetImpairmentCommandHandler`
  was first written mirroring `RunDepreciationCommandHandler`'s own return statement --
  `Result.Success(entry.Id)`, where `entry` is the ledger row (`AssetImpairment`/`DepreciationEntry`),
  not the `JournalEntry` actually posted -- but the controller action maps that value to a response
  field literally named `journalEntryId`. Caught this live: `GET /journal-entries/{id}` 404'd using
  the id the impairment endpoint had just returned. Fixed here (now returns `journalEntry.Id`,
  locked in by a test asserting the returned id resolves to the actual posted entry) and flagged the
  identical pre-existing bug in `RunDepreciationCommandHandler` itself as a separate follow-up task
  rather than fixing it inside this slice (confirmed live too: reversing a depreciation run's
  "journal entry id" from its own API response 404'd the same way; had to look the real id up via
  the depreciation-entries ledger endpoint instead).
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1028/1028 (5 new `AssetImpairmentTests`), Application 1079/1079 (6 new
  `AssetImpairmentLifecycleTests`: a basic impairment reducing net book value and posting the correct
  JE with the id bug's fix asserted directly, an amount-exceeds-NBV rejection, the depreciation-clamp
  interaction, Dispose after impairment clearing the combined contra balance, Sell after impairment
  computing gain/loss against the reduced NBV, and an inactive-asset rejection) -- plus the
  pre-existing Dispose/Sale lifecycle tests re-ran unmodified to confirm zero regressions with
  impairment defaulting to zero. Migration `AddAssetImpairments` (one new table, no changes to any
  existing table) applied to the live database; `has-pending-model-changes` confirmed clean
  afterward. `nx run his-billing:build:production` clean -- extends the existing `fixed-assets`
  route (only the backend was restarted), adding an Impairment Loss account selector, an Impairment
  Ledger card, and a Record Impairment form to the existing Fixed Assets page. Live end-to-end
  against the running API: registered a real asset, depreciated it once (NBV 11000), recorded two
  real impairments (4000 then 500, confirmed NBV stepping down to 7000 then 6500 exactly), confirmed
  the second impairment's own POST response `journalEntryId` now correctly resolves via
  `GET /journal-entries/{id}` (the fixed bug), disposed the asset and confirmed the combined
  write-off (Dr Accumulated Depreciation 5500 = 1000 depreciation + 4500 impairment, Dr Loss on
  Disposal 6500 for the remaining NBV, Cr Equipment 12000, balanced 12000/12000) -- then reversed
  all four journal entries (two impairments, the depreciation run, and the disposal) as cleanup,
  confirming the impairment loss account net back to zero on the Trial Balance. Confirmed the
  Impairment Ledger card rendering the asset's real impairment history correctly in a real browser
  session.

**Not** part of this slice: Declining/Double-Declining Balance and Units of Production depreciation
methods, Revaluation/Transfer/Split/Merge (the four remaining §37 items), and Asset
Categories/Depreciation Schedules as their own entities -- unchanged from the original slice's own
note.

## Vertical slice done end-to-end: Budget (Planning + Budget vs Actual)

The thirty-first slice -- another fresh, Inventory-write-independent module pivot, chosen for the
same reason Fixed Assets was: Budgeting has no dependency on Inventory or invoice line items, so it
sidesteps the ongoing risk-avoidance strategy around that module's write path entirely.

- **Monthly grain, quarterly/annual derived, never stored** -- a `BudgetLine` is always scoped to
  exactly one `FiscalPeriod` (spec §51's finest-grained "Monthly Budget"); Quarterly and Annual
  figures are produced by summing the relevant periods' lines at query time in
  `GetBudgetVsActualQueryHandler`, the same "derive, don't store" rule this session's other
  roll-up figures (`FixedAsset.AccumulatedDepreciation`, `PettyCashFund`'s balance, etc.) already
  follow, rather than modeling Monthly/Quarterly/Annual as three different stored shapes.
- **Only the `Account` + optional `CostCenter` scopes are modeled** -- spec §51 also lists
  Department, Branch, and Project Budget, but none of those dimensions exist anywhere in this
  codebase yet (`JournalEntryLine` itself only carries `CostCenterId`/`ProfitCenterId` so far, per
  its own remarks); adding budget scopes for dimensions that don't exist yet would have nothing
  real to compare against.
- **Only the `Original` budget version is modeled** -- spec §52 also lists Revised Budget,
  Forecast, Latest Estimate, Scenario A, and Scenario B, deliberately left out rather than added as
  enum values with no working "which version wins" or side-by-side comparison logic behind them,
  the same reasoning `DepreciationMethod` applied to the three unimplemented depreciation methods.
- **Budgeted and Actual are both cumulative from the fiscal year's start through the selected
  period** -- matching the exact convention every other Financial Statement in this system already
  uses (Trial Balance, Balance Sheet, Income Statement, ...), and matching spec §53's own example
  figure ("IT Budget $100,000") reading as a to-date total rather than a single month's number.
  "Period Comparison" (§53) is satisfied by calling the same query again with a different period,
  not a dedicated side-by-side response shape; "Drill Down" (§53) is satisfied by the query already
  returning one row per account/cost-center rather than one aggregate total -- no deeper
  transaction-level drill-down was built.
- **Budget Control (§54) is explicitly not part of this slice** -- warning/blocking/requiring
  approval/allowing an authorized override when a transaction would exceed budget would need
  hooking into every posting-capable command handler across AR, AP, Cash/Bank, and Fixed Assets (or
  at minimum the generic manual Journal Entry handler), a blast-radius-heavy change touching many
  already-tested files for a feature this session's own risk-avoidance strategy would rather keep
  as a separate, deliberately scoped follow-up. This slice is planning and reporting only.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  835/835 (11 new: `BudgetTests` covering `Create` validation and `AddLine` including the
  cost-center-optional and multiple-lines cases, `BudgetLineTests` covering `AddLine`'s own
  validation paths), Application 870/870 (6 new: a full lifecycle test creating a budget, adding
  cumulative January+February lines, posting real Journal Entries for actual spend, and asserting
  the exact budgeted-to-date/actual-to-date/variance-$/variance-% arithmetic for both a
  single-period and a cumulative-two-period view; a same-account-different-cost-centers test
  proving the two lines report independently; duplicate-line, inactive-account, and
  cross-fiscal-year rejection tests). Migration `AddBudgets` (two new tables, `Budgets` and
  `BudgetLines`, the latter using two filtered unique indexes -- one for `CostCenterId IS NULL`,
  one for `IS NOT NULL` -- since Postgres treats NULLs as distinct in a plain unique index, the same
  reasoning `BankStatementLine.MatchedBankTransactionId` already established) applied to the live
  database; `has-pending-model-changes` confirmed clean afterward. `nx run his-billing:build:production`
  clean, new `budget-list-page` lazy chunk. Live end-to-end against the running API: created a real
  budget, added three lines (two on the same account across January/February, one on a different
  account tagged to a real Cost Center), posted two real Journal Entries for actual spend (one
  untagged, one tagged to that same Cost Center), and confirmed Budget vs Actual returned the exact
  expected budgeted/actual/variance/variance-% figures for both a single period and the cumulative
  two-period view, with the Cost Center-tagged line reporting completely separately from the
  untagged one on the same account. Cross-checked the Trial Balance stayed balanced afterward.
  Confirmed the same figures rendering correctly in the real browser at
  `localhost:8090/billing/budgets` after logging in as `admin`.
- **Found and fixed a second real dev-server bug this session** (distinct from the earlier
  stale-static-build white screen): after adding the new `/budgets` route to `app.routes.ts`, the
  already-running `nx run his-billing:serve` process threw `NG04002: Cannot match any routes` for
  it in the browser -- the dev server's file watcher hadn't picked up the new lazy route into its
  compiled router config, unlike ordinary component-file edits which hot-reload fine. Restarting
  the dev server process (not just editing files) resolved it immediately. Worth remembering for
  future slices: a *new* top-level route specifically, not just new component code, may need an
  explicit dev-server restart even though the process is still "running" and other changes
  hot-reload normally.

**Not** part of this slice: Department/Branch/Project Budget scopes, non-Original budget versions
(Revised/Forecast/Latest Estimate/Scenario A/B) and any "which version wins" comparison logic,
Budget Control (warnings, blocking, required approval, authorized override at posting time), and a
dedicated side-by-side multi-period comparison view (achievable today by calling Budget vs Actual
twice, just not as one response shape).

## Vertical slice done end-to-end: Tax (Tax Codes + Tax Transactions + Tax Summary)

The thirty-second slice, and Phase 3's third module (after Fixed Assets and Budget) -- another
fresh, self-contained pivot chosen for the same reason those two were: no dependency on Inventory,
and this time deliberately no dependency on Sales/Purchase Invoices either (see below).

- **Tax transactions are deliberately standalone, not wired into Sales/Purchase Invoices** --
  neither invoice has line items or a tax field yet (a scope boundary this session has held since
  the very first AR/AP slice), and bolting tax onto them now would mean touching several already-
  tested command handlers across two modules purely to attach an optional field, a blast-radius-
  heavy change for a first Tax slice. Instead, `RecordTaxTransactionCommand` records just the tax
  portion of a transaction whose taxable base is assumed already posted elsewhere (through a normal
  invoice or manual entry), the same "record just the delta, not the whole document" reasoning
  `CustomerCreditNote`/`SupplierDebitNote` already established for non-cash balance adjustments.
- **Output vs Input, not a rate-level property** -- a `TaxCode` is just a named rate over a date
  range; `TaxDirection` (Output = collected on a sale, a liability; Input = paid on a purchase, an
  asset) is chosen per-transaction, matching how the same real-world tax code applies to both a
  sale and a purchase, and letting one `TaxCode` feed both sides of the Tax Summary.
- **The applied rate is snapshotted onto the transaction, not read live off the tax code** --
  `TaxTransaction.RateApplied` is a historical copy of `TaxCode.Rate` at record time, the same
  reasoning `JournalEntryLine.ExchangeRate` captures the rate used at posting time rather than
  always deferring to whatever the source record currently says (a tax code's rate can change over
  time via a new code with a new effective range; old transactions must keep reporting the rate
  that was actually charged).
- **Zero-rated and tax-exempt transactions are deliberately not recordable here** -- a `TaxCode`
  can have a `0` rate (Zero Rated, spec §39), but `TaxTransaction.Create` rejects a computed tax
  amount of zero, since there is no real tax GL event to post; Tax Exempt is modeled by simply not
  recording a tax transaction at all. Tracking zero-rated/exempt sales for reporting purposes would
  need line-item-level invoice tax fields, already out of scope above.
- **Only Tax Date configurability is modeled from spec §40's list** -- Country/Company/Branch/
  Customer/Supplier/Item/Item Category/Transaction Type-scoped tax rules are not built; most of
  those dimensions/entities don't exist anywhere in this codebase yet, and Customer/Supplier/Item
  all belong to modules this session has been keeping change out of.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  853/853 (18 new: `TaxCodeTests` covering `Create` validation, zero-rate allowance, and
  `IsEffectiveOn`'s open-ended/bounded date-range logic; `TaxTransactionTests` covering `Create`
  validation including the zero-computed-tax rejection), Application 875/875 (5 new: a full
  lifecycle test creating a tax code, recording a real Output tax transaction (1000 taxable @ 15% =
  150) and a real Input tax transaction (400 taxable @ 15% = 60), asserting the exact JE debit/
  credit amounts for both directions and the resulting Tax Summary (150 output / 60 input / 90 net
  payable) for a single period and a cumulative two-period view after a second Output transaction;
  plus inactive-tax-code, not-yet-effective-tax-code, and zero-rated-tax-code rejection tests, and
  a duplicate-code-conflict test). Migration `AddTax` (two new tables, `TaxCodes` and
  `TaxTransactions`) applied to the live database; `has-pending-model-changes` confirmed clean
  afterward. `nx run his-billing:build:production` clean, new `tax-list-page` lazy chunk. Live
  end-to-end against the running API: created two real GL accounts (VAT Payable, VAT Receivable)
  alongside the existing Cash account, created a real tax code at 15%, recorded a real Output tax
  transaction (1000 @ 15% = 150) and a real Input tax transaction (400 @ 15% = 60) in January, a
  second Output transaction (300 @ 15% = 45) in February, and confirmed the Tax Summary returned
  exactly 150/60/90 for January alone and 195/60/135 cumulative through February -- then confirmed
  deactivating the tax code correctly blocked a further transaction, reactivating it un-blocked it
  again, and the Trial Balance stayed balanced throughout (34970/34970). Confirmed the identical
  transactions and tax code rendering correctly in a real browser session at
  `localhost:8090/billing/tax` after logging in as `admin`.
- Remembered this session's own lesson from the Budget slice: restarted **both** the backend and
  the `his-billing:serve` dev server proactively before live-verifying this slice (rather than
  waiting to hit the `NG04002` new-route error again), since a brand-new top-level route needs the
  dev server process restarted, not just a file edit, to be picked up.

**Not** part of this slice: tax on Sales/Purchase Invoice line items (neither invoice has line
items yet), Multiple/Compound Taxes, Withholding Tax, Reverse Charge, Tax Groups, Tax Rules, and
Country/Company/Branch/Customer/Supplier/Item/Item Category/Transaction Type tax configurability
(Tax Reconciliation followed immediately after -- see the next section).

## Vertical slice done end-to-end: Tax Reconciliation

A same-day, small follow-up slice closing the one gap the Tax slice above flagged: spec §41's Tax
Reconciliation, the same "does the subledger match the ledger" internal control AR/AP
Reconciliation already provides for Customer/Supplier balances.

- **The tax account isn't stored on `TaxTransaction` -- it's derived from its own Journal Entry**
  each time, the same "derive, don't store" precedent this session's other roll-up figures already
  follow. Every tax transaction's Journal Entry always has exactly two lines (Dr Offset/Cr
  TaxAccount for Output, the reverse for Input, per `RecordTaxTransactionCommandHandler`'s own
  posting logic), so the handler picks the correct line by matching that same Direction convention
  rather than needing a new column or a migration.
- **Reuses `AccountReconciliationLineDto`/the exact materialize-then-aggregate handler shape**
  `GetArReconciliationQueryHandler`/`GetApReconciliationQueryHandler` already established, and the
  same `billing:journal-entries:read` permission those two use rather than a new Tax-specific one,
  for consistency -- reconciliation reports are gated by GL read access in this codebase, not by
  the subledger module's own permission.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Application
  1037/1037 (2 new: an Output+Input transaction test proving subledger and GL match exactly with
  zero difference across two different accounts, and a manual-Journal-Entry-bypassing-the-Tax-
  module test proving a real drift is correctly exposed). No new migration needed (a pure query
  over existing tables). `nx run his-billing:build:production` clean, new
  `tax-reconciliation-page` lazy chunk. Live end-to-end against the running API: confirmed the
  existing live tax transactions (from this session's earlier Tax-slice verification) reconciled
  with exactly zero difference on both VAT Payable and VAT Receivable, then posted a real manual
  Journal Entry directly against VAT Payable (bypassing Record Tax Transaction entirely) and
  confirmed the reconciliation immediately exposed the exact 10.00 discrepancy it caused --
  reversed that manual entry afterward and confirmed the reconciliation returned to a clean zero
  difference, rather than leaving a misleading permanent discrepancy in the live demo data.
  Confirmed the identical figures rendering correctly in a real browser session at
  `localhost:8090/billing/tax-reconciliation` after logging in as `admin`.

**Not** part of this slice: nothing further flagged -- this closes out every gap the Tax vertical
slice's own "Not part of this slice" note left open except the tax-configurability and multi-tax
items already explicitly out of scope there.

## Vertical slice done end-to-end: Tax Groups (spec §39)

Closes the "Multiple Taxes/Compound Taxes/Tax Groups" gap the Tax slice above deliberately left
open: a named, reusable bundle of tax codes (e.g. a federal tax plus a local tax on the same sale)
applied together as one unit, with compounding support (a later member's tax computed on the base
*plus* every earlier compound member's tax, not just the raw base).

- **`TaxGroup` is an aggregate owning an ordered `Members` collection** (`TaxGroupMember`: TaxCode,
  SortOrder, IsCompound), the same owned-collection EF pattern `Budget`/`BudgetLine` already use.
  `AddMember` is append-only (a member's position is fixed once added, matching how a real
  federal/local/state tax stack is defined once and never reordered) and rejects a tax code already
  in the group.
- **One Journal Entry per group member, not one combined JE for the whole group** -- the load-
  bearing design decision of this slice. `GetTaxReconciliationQueryHandler` (from the Tax
  Reconciliation slice above) finds "the" tax account on a `TaxTransaction` by assuming its Journal
  Entry has *exactly two lines*; a single JE covering a federal line, a local line, and one combined
  offset would silently corrupt that lookup for every member but the first. Recording a group
  transaction therefore posts one `TaxTransaction`/`JournalEntry` pair per member (reusing the exact
  same two-line posting logic a lone tax code already used), and only commits after every member's
  entry has been built successfully -- an all-or-nothing group posting, not a partial one.
- **Extracted `TaxLegRecorder.BuildAsync`** out of `RecordTaxTransactionCommandHandler` so both the
  single-tax-code and the group path share one real implementation instead of two copies drifting
  apart -- validates the tax code and its account, builds the JE, and hands back an
  unsaved `(JournalEntry, TaxTransaction)` pair for the caller to persist, rather than saving itself,
  so a multi-member group can add all its legs to one transaction and call `SaveChangesAsync` once.
- **Compounding**: `taxableBase = member.IsCompound ? (TaxableAmount + runningTax) : TaxableAmount`,
  accumulated member-by-member in `SortOrder`. A federal tax at 10% on a 1000 base plus a compound
  local tax at 5% therefore posts 100 (1000 x 10%) and 55 (1100 x 5%), not 50 (1000 x 5%).
- **A group needs one account per member, not one shared account** -- `RecordTaxGroupTransaction`
  takes a `MemberAccounts` list (`TaxCodeId -> TaxAccountId`) rather than a single tax account,
  since a federal and a local tax post to two different liability accounts in real chart-of-accounts
  setups; a member with no matching entry is rejected before anything is built.
- **Not** part of this slice (same boundary the Tax slice above already drew, still not modeled by
  Tax Groups): Withholding Tax, Reverse Charge, Tax Rules, and spec §40's Country/Company/Branch/
  Customer/Supplier/Item/Item Category/Transaction Type tax configurability.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- 15 Tax-
  related Application tests passing (5 new `TaxGroupLifecycleTests`: create group, append members in
  order, reject a duplicate member, record a two-member compound group transaction and assert the
  exact compounded amounts on both resulting transactions, and -- the critical regression check --
  confirm Tax Reconciliation reports each member's own account correctly in isolation rather than
  mixing the two members' amounts together). Migration `AddTaxGroups` (two new tables, `TaxGroups`
  and `TaxGroupMembers`) applied to the live database. `nx run his-billing:build:production` clean,
  Tax Groups UI folded into the existing `tax-list-page` lazy chunk. Live end-to-end against the
  running API: created two real tax codes (10% federal, 5% local), created a tax group, added both
  as members (local marked compound), confirmed adding the federal code again was rejected as a
  duplicate (409), recorded a real group transaction on a 1000 taxable base against two different GL
  accounts and confirmed the federal leg posted exactly 100 and the compound local leg posted
  exactly 55 (1100 x 5%), confirmed Tax Summary picked up both legs (155 total output tax), and
  confirmed Tax Reconciliation reported each member's account with its own correct balance (-100 and
  -55) rather than a corrupted combined figure -- then deactivated the tax group and both tax codes
  afterward (the transactions and Journal Entries themselves are immutable ledger records, left in
  place by design, the same as every other posted transaction in this codebase). Confirmed the
  identical group, members, and Tax Groups table rendering correctly in a real browser session at
  `localhost:8090/billing/tax` after logging in as `admin`.

## Vertical slice done end-to-end: Bank Statement Import

A same-day pivot back to Cash/Bank -- rather than another fresh Phase 3 module, this closes one of
the three gaps Bank Reconciliation's own roadmap note has carried since that slice shipped:
one-to-many bank matching, Treasury/Forecasting, and Bank Statement Import. Import was picked as
the best-scoped of the three -- a self-contained addition that reuses the existing
`BankReconciliation.AddStatementLine` domain method and its validation exactly, rather than
needing new matching or forecasting logic.

- **An extensible parser interface, one real implementation** -- spec §35 explicitly asks for "a
  parser designed to be extensible" across CSV/Excel/OFX/QIF/live Bank API; `IBankStatementParser`
  is that seam (`Parse(string content) -> IReadOnlyList<ParsedBankStatementLine>`), with
  `CsvBankStatementParser` the only implementation this slice. Adding Excel/OFX/QIF later is a new
  class implementing the same interface -- `ImportBankStatementLinesCommandHandler` never changes.
- **The same "the manual-entry path IS the validation" reuse this session keeps returning to** --
  the import handler doesn't duplicate any of `BankReconciliation.AddStatementLine`'s rules (open
  session required, etc.); it calls that exact same domain method once per parsed row, the same
  way `RecordTaxTransactionCommandHandler` reuses `JournalEntry`'s own lifecycle methods rather
  than re-implementing posting rules.
- **All-or-nothing import** -- if any row fails to parse or fails domain validation, nothing is
  added to the reconciliation at all (the failure happens before `SaveChangesAsync`, so nothing
  persists). A partial import would leave an ambiguous, hard-to-audit halfway state; failing the
  whole batch and pointing at the exact offending row number is simpler to reason about and to fix.
- **Deliberately no RFC 4180 CSV quoting/escaping** -- the parser expects a simple
  `Date,Description,Amount,ReferenceNumber` shape with an optional header row, split on commas with
  no quoted-field handling. A real bank's export format demanding embedded commas or quoted fields
  is a reasonable follow-up once one actually shows up, not needed to prove the import pipeline
  end-to-end.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Application
  1049/1049 (12 new: `CsvBankStatementParserTests` covering header/no-header parsing, optional
  ReferenceNumber, blank-description-becomes-null, and every malformed-input rejection path;
  `ImportBankStatementLinesCommandHandlerTests` covering a real multi-row import, the
  invalid-row-partway-through-imports-nothing case, and a not-found reconciliation). No migration
  needed (a pure command over the existing `BankStatementLine` table). `nx run
  his-billing:build:production` clean -- extends the existing `bank-reconciliation-page` chunk
  rather than adding a new route, so no dev-server-restart lesson applied this time. Live
  end-to-end against the running API: started a real reconciliation session, imported a real
  3-row CSV (a deposit, a withdrawal, and an interest credit) and confirmed all three landed with
  the exact right signed amounts and reference numbers, then attempted a second import with one
  malformed row and confirmed it was rejected with a precise "Row 3: ... is not a valid amount"
  error and left the reconciliation's line count completely unchanged (proving the all-or-nothing
  behavior for real, not just in a unit test). Browser click-through attempted but blocked by an
  unrelated Browser-pane compositing failure in the tool itself this session (screenshots timed
  out consistently across a fresh tab too); the page's real content was still confirmed reachable
  and error-free via direct DOM text extraction.

**Not** part of this slice: Excel/OFX/QIF/live Bank API import (each a new `IBankStatementParser`
implementation once needed), RFC 4180 CSV quoting/escaping, one-to-many bank matching, and
Treasury/Cash Forecasting (spec §32) -- Cash/Bank's other two still-open roadmap gaps.

## Vertical slice done end-to-end: Excel Bank Statement Import (spec §35)

The Bank Statement Import slice's own doc comment predicted this exact next step: "Adding Excel/OFX/QIF
later is a new class implementing the same interface -- `ImportBankStatementLinesCommandHandler` never
changes." That held almost entirely -- the handler's own row-by-row logic is untouched; it now just picks
which registered parser to hand the file to.

- **`ExcelBankStatementParser`** reads the same `Date,Description,Amount,ReferenceNumber` shape as the CSV
  parser out of the first worksheet of a real `.xlsx` workbook (via ClosedXML, MIT-licensed, no account or
  service needed), typed cells or plain text either way (a real Excel date cell and a numeric cell both
  work, and so does someone having pasted the statement in as text) -- same optional-header, same
  optional-ReferenceNumber, same all-or-nothing rules as CSV.
- **One seam, two shapes.** `IBankStatementParser.Parse(string content)` did not change: for CSV it is the
  file's own text; for Excel (binary) it is the file's bytes Base64-encoded, decoded inside the parser.
  Multiple parsers are now registered against the same interface and `ImportBankStatementLinesCommandHandler`
  takes `IEnumerable<IBankStatementParser>`, resolving the one whose `Format` matches the request --
  the one actual change to the handler, and it is a lookup, not new business logic. An unrecognised
  `Format` is refused before anything is parsed (`BankStatementImport.UnknownFormat`).
  `ImportBankStatementLinesCommand`'s `CsvContent` was renamed to `Content` with a new `Format` field
  defaulting to `"CSV"`, so the existing CSV path needed no caller changes beyond the rename.
- **UI.** The bank reconciliation page's file picker now accepts `.csv` or `.xlsx`; picking an `.xlsx` reads
  it as bytes (`file.arrayBuffer()`) and Base64-encodes them client-side before sending, picking a `.csv`
  reads it as text exactly as before -- one "Import" button either way, format decided by the file's own
  extension rather than asking the person.
- **Verified for real.** 12 new `ExcelBankStatementParserTests` mirroring the CSV parser's own suite
  row-for-row (typed cells, text-as-cells, no header, optional reference, blank description, empty/
  not-really-Base64/not-really-a-workbook/header-only/bad-date/bad-amount rejections) plus 2 new handler
  tests (Excel routed to the Excel parser, not the CSV one; an unknown format refused before parsing).
  The existing 3 `ImportBankStatementLinesCommandHandlerTests` pass unchanged (Format defaults to CSV).
  Full Application suite still green (2617/2618 -- the one failure is a pre-existing, unrelated EMR seed-data
  gap flagged separately, not touched by this slice). No migration (no schema change; confirmed with
  `dotnet ef migrations has-pending-model-changes`). `nx run his-billing:build:production` clean.
  **Live end-to-end** against the running API and a real Postgres database: generated a genuine `.xlsx`
  workbook (via a throwaway ClosedXML console app, not a hand-crafted fixture), Base64-encoded it exactly
  the way the browser now does, and POSTed it with `Format: "Excel"` -- both rows landed with the exact
  right dates, signed amounts and reference numbers; a plain CSV import with `Format` omitted still worked
  (proving the default); an unknown format (`"OFX"`) was refused with a clean 400 naming the format, not a
  500. **In the browser:** logged in, opened Bank Reconciliation, selected the account, opened the session
  those live-imported lines belonged to, and confirmed the page rendered all three lines (one CSV, two
  Excel) with the updated "Import Statement Lines" copy and single Import button. The client-side file-read
  branch itself (`arrayBuffer` → Base64 for `.xlsx`) could not be driven through the tool's own file-picker
  dialog (no file-upload capability in this session's browser tool), so that exact path was proved instead
  at the API layer with the identical encoding the browser code performs. The test reconciliation and its
  three statement lines were removed afterward (this feature never posts to the GL, so nothing else
  referenced them).

**Not** part of this slice: OFX/QIF/live Bank API import (each a further `IBankStatementParser`
implementation, the same way); RFC 4180 CSV quoting/escaping; one-to-many bank matching and
Treasury/Cash Forecasting (spec §32, Cash/Bank's other two still-open roadmap gaps, unrelated to import).

## Vertical slice done end-to-end: Sales Targets (Target Achievement)

A pivot back to Sales -- closing one of spec §19's own remaining follow-ups the Sales
Representatives slice flagged (Sales Team/Territory, Commission Rules, Sales Targets). Picked over
the other two because it reuses `GetSalespersonPerformanceQueryHandler`'s exact revenue-exclusion
rules almost verbatim, needing no new dimension modeling the way Team/Territory would.

- **Same single-period grain as its sibling Performance query, deliberately** -- `SalesTarget` is
  scoped to one salesperson and one fiscal period, matching `GetSalespersonPerformanceQueryHandler`'s
  own non-cumulative convention exactly (unlike Budget vs Actual/every Financial Statement's
  cumulative-from-fiscal-year-start convention), so Target Achievement compares like-for-like
  against that exact same Revenue by Salesperson figure rather than introducing a different
  convention just for this one metric.
- **Revenue exclusion rules are duplicated, not shared, on purpose** -- `GetTargetAchievementQueryHandler`
  re-declares the same `RevenueStatuses` filter (Posted/PartiallyPaid/Paid) `GetSalespersonPerformanceQueryHandler`
  already has rather than extracting a shared helper for two call sites; a third caller needing the
  exact same rule would be the right trigger to extract it, not two.
- **A unique index on `(SalespersonId, FiscalPeriodId)`** backstops one-target-per-salesperson-per-period
  at the database level, the same DB-level double-run guard `DepreciationEntry`'s own unique index
  on `(FixedAssetId, PeriodEndDate)` already established for exactly this "don't let the same thing
  get recorded twice for the same period" shape.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1001/1001 (5 new: `SalesTargetTests` covering `Create` validation), Application 1054/1054 (5 new:
  a full lifecycle test reusing `GetSalespersonPerformanceQueryHandlerTests`' own realistic invoice
  mix -- Draft/Posted/PartiallyPaid/Voided -- to prove Target Achievement's variance and percentage
  arithmetic excludes exactly the right invoices; a revenue-exceeds-target test proving achievement
  can go over 100%; a no-target-set rejection test; a duplicate-target-for-the-same-period
  conflict test). Migration `AddSalesTargets` (one new table) applied to the live database;
  `has-pending-model-changes` confirmed clean afterward. `nx run his-billing:build:production`
  clean -- extends the existing `salesperson-list-page` chunk rather than adding a new route.
  Live end-to-end against the running API: set a real 500 target for a real salesperson in
  February, confirmed 0% achievement against genuinely zero revenue that month, then posted a real
  650 Sales Invoice attributed to that salesperson and confirmed achievement recalculated to
  exactly 130% (150 positive variance) -- also confirmed a second target for the same salesperson/
  period was correctly rejected as a conflict, and the Trial Balance stayed balanced throughout.
  Confirmed the identical figures (Performance card and the new Target Achievement card together)
  rendering correctly in a real browser session at `localhost:8090/billing/salespeople` after
  logging in as `admin` -- the Browser-pane compositing issue noted in the previous slice had
  resolved itself by this session, so full interactive click-through (opening the period dropdown,
  selecting February) was possible again this time.

**Not** part of this slice: Sales Team/Territory rollups and tiered/rule-based Commission Rules
(spec §19's other two listed follow-ups; still a flat list of salespeople at one flat rate each),
Gross Profit by Salesperson (needs Inventory Valuation), and a dedicated multi-salesperson/
multi-period achievement dashboard (achievable today by calling the same endpoint repeatedly, not
as one response shape).

## Vertical slice done end-to-end: Commission Rules

Same-day continuation back into Sales -- the last of Sales Representatives' own three flagged
follow-ups (Team/Territory, Sales Targets already done above, Commission Rules).

- **Tiered, backward-compatible, additive** -- a salesperson with no `CommissionRule`s keeps using
  their own flat `CommissionPercentage` completely unchanged; the pre-existing
  `GetSalespersonPerformanceQueryHandlerTests` suite (untouched, not modified for this slice)
  proves that by still passing exactly as before. Only a salesperson who actually has rules gets
  the new tiered resolution.
- **"Highest qualifying tier wins," reused from Price Lists rather than reinvented** -- revenue
  qualifies for the rule with the largest `MinimumRevenue` at or below it, and that single rate
  applies to the *whole* revenue figure, not a marginal/graduated bracket calculation. This is the
  exact same resolution `GetItemPriceQueryHandler` already established for quantity-based price
  tiers (spec §17-18), reused here for revenue-based commission tiers instead of inventing a new
  rule.
- **Purely a reporting resolution rule -- no GL posting of any kind** -- adding, listing, or
  resolving a `CommissionRule` never touches the ledger; it only changes which rate
  `GetSalespersonPerformanceQueryHandler` reports for a given revenue figure. Nothing to verify
  against the Trial Balance for this one, unlike almost every other slice this session.
- **A unique index on `(SalespersonId, MinimumRevenue)`** backstops one-rule-per-threshold at the
  database level, the same "don't let the same thing get recorded twice" DB-level guard this
  session keeps reusing (`DepreciationEntry`, `SalesTarget`, `BudgetLine`'s own indexes).
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1007/1007 (6 new: `CommissionRuleTests` covering `Create` validation), Application 1058/1058 (4
  new: a full lifecycle test proving revenue above the higher of two tiers uses that tier's rate on
  the *whole* revenue figure rather than a marginal blend, a revenue-below-lowest-threshold test
  proving the flat-rate fallback still works, a duplicate-threshold conflict test, and an
  inactive-salesperson rejection test) -- plus re-ran the pre-existing, unmodified
  `GetSalespersonPerformanceQueryHandlerTests` suite to confirm zero regressions in the no-rules
  case. Migration `AddCommissionRules` (one new table) applied to the live database;
  `has-pending-model-changes` confirmed clean afterward. `nx run his-billing:build:production`
  clean -- extends the existing `salesperson-list-page` chunk, no new route. Live end-to-end
  against the running API: confirmed a real salesperson's Feb revenue (650, flat 10% -> 65 flat
  commission), added two real tiers (8% from 0, 15% from 500), and confirmed Performance
  immediately recalculated to the 15% tier on the *whole* 650 (97.50, not a blended 8%/15% split)
  -- also confirmed a duplicate-threshold rule was correctly rejected. Confirmed the identical
  Commission Rules table and the updated Performance card rendering correctly together in a real
  browser session at `localhost:8090/billing/salespeople`.

**Not** part of this slice: Sales Team/Territory rollups (spec §19's one remaining item) and
Gross Profit by Salesperson (needs Inventory Valuation) -- this closes out every other gap Sales
Representatives' own roadmap note had open.

## Vertical slice done end-to-end: Sales Territory

Closes out Sales Representatives' last remaining flagged follow-up (Team/Territory), leaving only
Gross Profit by Salesperson (blocked on Inventory Valuation) open in that area. Sales Team (§19's
other listed dimension, distinct from Territory) is a deliberate, documented follow-up -- not built
this slice, to keep it well-scoped.

- **A reporting dimension, assigned after the fact -- the same pattern as `SalesTerritoryId`'s own
  sibling fields** -- `SalesTerritory` is a standalone entity (code/name/active flag, never hard-
  deleted); `Salesperson.SalesTerritoryId` is a nullable FK set via its own
  `AssignSalespersonToTerritoryCommand` (nullable to clear), the exact same after-the-fact-
  assignment shape `AssignSalespersonToSalesInvoiceCommand` already established for attributing an
  invoice to a salesperson.
- **Rollup, not a new revenue rule** -- `GetTerritoryPerformanceQueryHandler` sums the exact same
  Posted/PartiallyPaid/Paid-only revenue `GetSalespersonPerformanceQueryHandler` already uses, just
  across every salesperson currently assigned to the territory instead of one; `SalespersonCount`
  counts everyone assigned to the territory (whether or not they invoiced that period), while
  `InvoiceCount`/`Revenue` only count what actually posted.
- **A unique index on `SalesTerritories.Code`** backstops one-territory-per-code, the same "don't
  let the same code get used twice" DB-level guard this session keeps reusing.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1015/1015 (6 new `SalesTerritoryTests` + 3 new `SalespersonTests` for `AssignTerritory`),
  Application 1063/1063 (5 new `SalesTerritoryLifecycleTests`: two salespeople in a territory with a
  third salesperson deliberately left outside it, proving the rollup sums only the two in-territory
  invoices and excludes the outsider's; a clear-assignment test; an inactive-territory rejection
  test; a duplicate-code conflict test; a not-found test). Migration `AddSalesTerritories` (one new
  table, one new nullable FK column on `Salespeople`) applied to the live database;
  `has-pending-model-changes` confirmed clean afterward. `nx run his-billing:build:production`
  clean -- new `sales-territories` route, restarted the `his-billing:serve` dev server per the
  established new-route lesson. Live end-to-end against the running API: created a real territory,
  created two real salespeople and assigned both to it, posted two real invoices (600 + 400) against
  them, confirmed the performance rollup returned exactly `salespersonCount: 2, invoiceCount: 2,
  revenue: 1000`; voided both invoices and confirmed the rollup recalculated to `invoiceCount: 0,
  revenue: 0` (salesperson count stays 2 -- deactivating/voiding doesn't retroactively unassign);
  then cleaned up by deactivating both test salespeople and the test territory. Confirmed the same
  territory (now Inactive, with "Activate" available) and the Territory column/assignment dropdown
  on the Salespeople page rendering correctly in a real browser session via the shell's `/billing`
  proxy at `localhost:8090`.

**Not** part of this slice: Sales Team (§19's other listed dimension -- a documented follow-up) and
Gross Profit by Salesperson (needs Inventory Valuation, unchanged from every prior Sales slice's own
note).

## Vertical slice done end-to-end: Sales Team

Closes the very last item Sales Representatives' own roadmap note had open (besides Gross Profit by
Salesperson, blocked on Inventory Valuation). Confirmed against the spec text directly first: §19 is
a flat bullet list ("Salesperson. Sales Team. Sales Territory. Commission. ...") with zero
elaboration distinguishing Team from Territory -- no sub-numbering, no hierarchy language anywhere
in either copy of the architecture doc. So this slice is deliberately a structural clone of Sales
Territory: same flat (non-hierarchical) shape, same after-the-fact assignment, same rollup query --
a second, independent grouping dimension a salesperson can belong to at the same time as a
territory, not a replacement for it.

- **Independent of Territory, not nested under it** -- `Salesperson` carries both `SalesTerritoryId`
  and `SalesTeamId` as two separate nullable FKs; a salesperson can have a territory, a team, both,
  or neither, and assigning/clearing one never touches the other (proven live: ATEST1/ATEST2 got a
  team with no territory, NTEST1/NTEST2 -- from the Territory slice -- kept their territory with no
  team). `AssignSalespersonToTeamCommand` is a separate command from creation, the same after-the-
  fact-dimension pattern this session's own Sales Representatives follow-ups keep reusing.
- **Same rollup shape as Territory, reused verbatim** -- `GetTeamPerformanceQueryHandler` is
  `GetTerritoryPerformanceQueryHandler` with the FK swapped: sum the same Posted/PartiallyPaid/Paid-
  only revenue across every salesperson currently in the team.
- **A unique index on `SalesTeams.Code`**, the same DB-level guard every other named-dimension
  entity this session has used.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1023/1023 (5 new `SalesTeamTests` + 3 new `SalespersonTests` for `AssignTeam`), Application
  1068/1068 (5 new `SalesTeamLifecycleTests`, same shape as the Territory lifecycle tests: two
  salespeople in the team plus a third deliberately left outside it, proving the rollup excludes the
  outsider; a clear-assignment test; an inactive-team rejection test; a duplicate-code conflict test;
  a not-found test). Migration `AddSalesTeams` (one new table, one new nullable FK column on
  `Salespeople`) applied to the live database; `has-pending-model-changes` confirmed clean
  afterward. `nx run his-billing:build:production` clean -- new `sales-teams` route, restarted both
  the backend and the `his-billing:serve` dev server per the established new-route lesson. Live
  end-to-end against the running API: created a real team, created two real salespeople and assigned
  both to it (confirmed via the salespeople list that their territory fields stayed null while the
  team fields populated), posted two real invoices (700 + 300), confirmed the rollup returned exactly
  `salespersonCount: 2, invoiceCount: 2, revenue: 1000`; voided both invoices and confirmed the
  rollup recalculated to `invoiceCount: 0, revenue: 0`; then cleaned up by deactivating both test
  salespeople and the test team. Confirmed the same team (now Inactive, with "Activate" available)
  and both the Territory and Team columns/assignment cards rendering correctly together on the
  Salespeople page, in a real browser session via the shell's `/billing` proxy at `localhost:8090`.

**Not** part of this slice: Gross Profit by Salesperson (needs Inventory Valuation) -- the one
remaining gap in Sales Representatives, unchanged from every prior Sales slice's own note. This
closes every other item spec §19 lists.

## Vertical slice done end-to-end: Cash Forecast (Treasury)

Pivoted back to Cash/Bank after a run of Fixed Assets slices, picking the better-scoped of its two
remaining gaps. Checked the spec directly first: §32 Treasury is nine bare bullets (Cash Position,
Bank Position, Liquidity, Incoming/Outgoing Cash, Future Obligations, Cash Forecasting, Scheduled
Payments, Scheduled Receipts) with zero data-model hints, while the *other* standing gap --
one-to-many bank matching -- would mean replacing `BankStatementLine.MatchedBankTransactionId`'s
single-FK model with a join entity, touching the already-tested Match/Unmatch handlers and the
adjusted-balance formula's outstanding-item detection. Treasury/Cash Forecasting is purely additive
(new read-only queries over data already modeled) with zero regression risk to shipped code, so it
went first; one-to-many matching stays the standing deferred item.

- **One report, all nine bullets** -- `GetCashForecastQueryHandler` computes current cash position
  (every active `BankAccount`'s own book balance, derived from its linked GL account's Journal Entry
  lines exactly the way `GetBankReconciliationQueryHandler` already does -- summed, that's Cash
  Position/Bank Position/Liquidity), then buckets every open Sales Invoice balance (Scheduled
  Receipts/Incoming Cash) and open Purchase Invoice balance (Scheduled Payments/Outgoing Cash) by
  days until each invoice's own due date (`InvoiceDate + PaymentTermsDays`) -- Future Obligations --
  and finally a 30/60/90-day running Projected position (current cash plus every net scheduled flow
  due within that horizon) for Cash Forecasting itself.
- **The exact mirror of AR/AP Aging, just facing forward** -- `CashForecastBucketDto` is the same
  five-bucket shape `AgingBucketsDto` already uses, relabeled from "days past due" to "days until
  due" (`Overdue`/`Due0To30`/`Due31To60`/`Due61To90`/`DueOver90`), and the bucketing loop is a
  structural copy of `GetArAgingReportQueryHandler`'s own -- same "materialize then aggregate in
  memory" pattern, same due-date formula, same `AsOfDate` point-in-time-snapshot shape (not tied to
  a fiscal period) every other Aging/Reconciliation report in this session already follows.
- **No new entities, no migration** -- purely additive queries over `BankAccount`, `JournalEntryLine`,
  `SalesInvoice`, `PurchaseInvoice`, `Customer`, and (Billing's own) `Supplier`, all already modeled.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  unchanged at 1028/1028 (no domain code touched), Application 1081/1081 (2 new
  `GetCashForecastQueryHandlerTests`: a full scenario with real bank-balance postings and open
  invoices on both sides of the ledger proving every bucket, the net-cash-flow subtraction, and the
  30/60/90-day projection's exact running-total arithmetic, plus a paid-invoice-exclusion test).
  `has-pending-model-changes` confirmed clean (no schema change). `nx run his-billing:build:production`
  clean -- new `cash-forecast` route, restarted both the backend and the `his-billing:serve` dev
  server per the established new-route lesson. Live end-to-end against the running API: the real dev
  database's current cash position (7510 = 5460 + 1000 + 1050 across three real bank accounts) cross-
  checked exactly against those same three accounts' own Trial Balance figures; scheduled
  receipts/payments/net-cash-flow buckets and the 30/60/90-day projection (9640 across all three
  horizons, since every open item fell due within 30 days) all confirmed against the raw invoice data.
  A pure read-only report, so no test data needed creating or cleaning up. Confirmed the same figures
  rendering correctly in a real browser session at `localhost:8090/billing/cash-forecast`.

**Not** part of this slice: one-to-many/many-to-one bank matching (the other standing Cash/Bank gap,
deliberately left for a dedicated slice given its regression risk to already-shipped matching logic);
Excel/OFX/QIF/live Bank API statement import (still CSV-only, unchanged from the Bank Statement
Import slice's own note).

## Vertical slice done end-to-end: Fixed Assets (Transfer)

Picked up the next of Fixed Assets' own remaining §37 items after Sale and Impairment: Transfer.
Deliberately kept to the simplest version that's still real -- just the asset's *current* cost
center, assigned after the fact, no separate transfer-history ledger -- rather than mirroring
`DepreciationEntry`/`AssetImpairment`'s immutable-ledger shape, since unlike depreciation and
impairment, a location change is not itself a GL event and has no arithmetic that needs proving; it
is, structurally, exactly the "after-the-fact dimension" pattern `Salesperson.SalesTerritoryId`/
`SalesTeamId` already established, just applied to `FixedAsset` and `CostCenter` instead.

- **Nothing posts to the GL** -- `TransferFixedAssetCommandHandler` is the only Fixed Assets command
  this session that never touches `JournalEntry` at all; it validates the asset is Active and (if
  non-null) that the target cost center exists and is active, then calls
  `FixedAsset.TransferToCostCenter`, the same one-line mutator shape `AssignTerritory`/`AssignTeam`
  already use on `Salesperson`.
- **New FK, not a new entity** -- added `FixedAsset.CostCenterId` (nullable) directly rather than a
  join/ledger table, since only the current location needs tracking, not a full move-by-move history
  -- the same "nothing yet needs the extra indirection" reasoning `FixedAsset`'s own doc comment
  already gives for not splitting Asset Categories/Depreciation Schedules into their own entities.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1031/1031 (3 new `FixedAssetTests`: assign/reassign/clear), Application 1084/1084 (3 new
  `TransferFixedAssetLifecycleTests`: a full assign -> reassign -> clear cycle asserted against the
  list query's own `CostCenterId`/`CostCenterCode` fields each time, an inactive-cost-center
  rejection, and a disposed-asset rejection). Migration `AddFixedAssetCostCenter` (one new nullable
  FK column, no changes to any existing column) applied to the live database; `has-pending-model-
  changes` confirmed clean afterward. `nx run his-billing:build:production` clean -- extends the
  existing `fixed-assets` route (only the backend was restarted), adding a Cost Center column to the
  table and a Transfer card with a searchable cost-center dropdown to the existing selected-asset
  detail area. Live end-to-end against the running API: registered a real asset, assigned it to a
  real cost center (confirmed `costCenterCode` in the list response), reassigned it to a different
  one, cleared it back to unassigned, and confirmed a nonexistent cost center id was correctly
  rejected with `FixedAsset.InvalidCostCenter` -- since Transfer posts nothing to the GL, there was
  no journal entry to reverse as cleanup, so the test asset was simply left in its final (cleared)
  state, the same way other harmless test master data has been left in prior slices. Confirmed the
  Cost Center column, the Transfer card, and its dropdown (populated with the same two real cost
  centers the API returned) rendering correctly in a real browser session.

**Not** part of this slice: Revaluation and Split/Merge (the two remaining §37 items), Declining/
Double-Declining Balance and Units of Production depreciation methods, and Asset Categories/
Depreciation Schedules as their own entities -- all unchanged from the original slice's own note.

## Bug fix: RunDepreciation's own mislabeled journalEntryId response

Found live while building the Impairment slice (which mirrored the same mistake and got fixed
there first): `RunDepreciationCommandHandler` returned `entry.Id` -- the newly-created
`DepreciationEntry` ledger row's own id -- but the controller mapped that value to a response field
literally named `journalEntryId`. Any caller looking up the posted entry via
`GET /journal-entries/{id}` using that value got a 404. Flagged as a separate follow-up task at the
time rather than fixed inline, to avoid scope-creeping the Impairment slice; picked up here as its
own small, self-contained fix once nothing else claimed it.

Fixed by returning `journalEntry.Id` instead, matching the already-correct pattern
`DisposeFixedAssetCommandHandler`/`SellFixedAssetCommandHandler`/`RecordAssetImpairmentCommandHandler`
all use. Locked in with a new assertion in the existing `FixedAssetLifecycleTests`
(`FullLifecycle_CreateDepreciateDispose_TracksBalancesAndPostsCorrectly`) asserting the returned id
equals the actual posted journal entry's own id. `dotnet build`/`dotnet test` clean (Domain
unchanged 1031/1031; Application 1084/1084, no new tests, one strengthened). No migration (return-
value fix only). Verified live: registered a real asset, ran depreciation, confirmed the POST
response's own `journalEntryId` now resolves via `GET /journal-entries/{id}` (previously a 404) --
then reversed the test entry as cleanup.

## Vertical slice done end-to-end: Fixed Assets (Revaluation)

Picked up the last of Fixed Assets' own remaining §37 items short of Split/Merge: Revaluation --
adjusting an asset's carrying value up or down to reflect a fair-value reassessment, without
disposing it. Kept to the simplest version that's still real: no separate equity-vs-P&L accounts,
just one caller-chosen "Revaluation Adjustment" account for both directions (Dr the asset's own
cost account / Cr that account for an increase, the reverse for a decrease) -- the same
one-shared-account shape Sale's own Gain/Loss account already established, rather than modeling
IFRS's full revaluation-surplus-in-equity treatment.

- **Zero coordination needed, proven not just asserted**: `Revalue(adjustmentAmount)` is a one-line
  mutator on `FixedAsset` that adds the adjustment directly onto `AcquisitionCost`. Because
  `MonthlyDepreciationAmount`, `NetBookValue`, and `RunDepreciation`'s own remaining-depreciable
  clamp all already read `AcquisitionCost` live off the entity rather than a cached/stored value,
  none of those three needed a single line changed to pick up a revaluation automatically. This
  was proven with two dedicated integration tests rather than left as a doc-comment claim: one
  asserts `MonthlyDepreciationAmount` changes correctly the instant `Revalue` returns (before any
  other command runs), the other asserts a subsequent `RunDepreciation` posts the new
  (post-revaluation) monthly amount with no changes needed on that handler.
- **New immutable ledger entity** -- `RevaluationEntry` mirrors `DepreciationEntry`/
  `AssetImpairment`'s exact shape (FixedAssetId, RevaluationDate, Amount, JournalEntryId, a unique
  index on FixedAssetId+RevaluationDate), same as those two. `Amount` is signed (positive for an
  increase, negative for a decrease) rather than split into two separate ledger types, since the
  sign alone is enough to reconstruct the JE's Dr/Cr direction.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1042/1042 (11 new: 6 `FixedAsset.Revalue_*` tests, 5 `RevaluationEntryTests`), full Application
  suite 1091/1091 (7 new `RevalueFixedAssetLifecycleTests`, including the two zero-coordination
  proofs above). Migration `AddRevaluationEntries` (one new table only) applied to the live
  database; `has-pending-model-changes` confirmed clean afterward. `nx run his-billing:build:
  production` clean -- extends the existing `fixed-assets` route (only the backend was restarted),
  adding a Revaluation Account toolbar selector, a Revalue row action, a Revaluation Ledger card,
  and a Revalue Asset form to the existing page.
  Live end-to-end against the running API: created a real "Revaluation Adjustment" GL account
  (none existed yet), posted a real upward revaluation (+1000: cost 6000 -> 7000, confirmed
  `MonthlyDepreciationAmount` 500 -> 583.33 and `NetBookValue` recalculated with no other command
  touched) and a real downward one (-300: cost 7000 -> 6700), confirmed both JEs' Dr/Cr lines
  against the asset's own cost account and the Revaluation Adjustment account, cross-checked the
  Trial Balance for the period against both entries, then reversed both test JEs as cleanup (the
  reversal corrects the GL only -- it does not undo the `AcquisitionCost` mutation or remove the
  `RevaluationEntry` rows, the same "reversal is a GL correction, not a domain undo" behavior every
  other posting slice this session already has). Also drove the new Revalue Asset form through a
  real browser session end-to-end -- selected the Revaluation Account from the toolbar dropdown,
  entered an adjustment amount, submitted, and confirmed the table's Cost/Monthly Dep./Net Book
  Value columns updated live from the real API response -- then reversed that JE too.

**Not** part of this slice: Split/Merge (the last remaining §37 item), Declining/Double-Declining
Balance and Units of Production depreciation methods, and Asset Categories/Depreciation Schedules
as their own entities -- all unchanged from the original slice's own note.

## Vertical slice done end-to-end: Fixed Assets (Split)

Picked up the last of Fixed Assets' own §37 items short of Merge (which the spec itself marks
optional -- "إذا لزم", "if needed"): Asset Split, dividing one asset into two or more
independently-tracked assets. Twice deferred earlier this session as "meaningfully more complex,"
re-examined properly this time rather than deferred a third time, and found a genuinely simple,
correct version once one precondition is accepted: **a split is only allowed while the original
asset has no depreciation, impairment, or revaluation history yet posted.** Without that
precondition, a split would need a principled way to reattribute existing `DepreciationEntry`/
`AssetImpairment`/`RevaluationEntry` rows (all FK'd to one `FixedAssetId`) across the new children,
or a new stored "opening accumulated depreciation" field breaking the "derive, don't store"
precedent every other ledger-backed balance in this module follows -- neither has a clean precedent
in this codebase. With the precondition, a split needs no new arithmetic at all: it is exactly
`FixedAsset.Create` called once per part plus `MarkDisposed()` on the original, both already
existing, already-tested operations.

- **Zero new Domain methods** -- unlike every other Fixed Assets operation this session, Split adds
  no new mutator to `FixedAsset`. Each child is created via the exact same `FixedAsset.Create`
  static factory `CreateFixedAssetCommandHandler` already calls (now with an added optional
  `splitFromFixedAssetId` parameter, defaulting to `null` so the existing call site is untouched),
  and the original is retired via the exact same `MarkDisposed()` `DisposeFixedAssetCommandHandler`/
  `SellFixedAssetCommandHandler` already call. `SplitFixedAssetCommandHandler` is pure
  orchestration: validate, then reuse.
- **Nothing posts to the GL** -- the same "location change only" reasoning `TransferFixedAsset`
  already established, generalized: since every child inherits the original's own GL accounts, the
  total balance in those accounts is unaffected by a split, only how it is subdivided across asset
  records in the subledger. The parts' costs are validated to sum exactly to the original's current
  `AcquisitionCost` specifically so this holds.
- **One-way lineage FK, not a two-way relationship** -- added `FixedAsset.SplitFromFixedAssetId`
  (nullable, self-referencing), mirroring `JournalEntry.ReversalOfJournalEntryId`'s own one-way
  audit-trail pattern. The reverse direction (which children came from a given original) is left
  derivable via a query rather than also stored, avoiding a redundant list-valued column.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1044/1044 (2 new: split-origin set/unset), full Application suite 1100/1100 (9 new
  `SplitFixedAssetLifecycleTests`, covering the happy path, GL-account/cost-center inheritance, zero
  Journal Entry posted, cost-mismatch rejection, and three separate history-precondition rejections
  -- one each for depreciation, impairment, and revaluation already posted -- plus a not-Active
  rejection and a code-collision rejection). Migration `AddFixedAssetSplitOrigin` (one nullable FK
  column, one index) applied to the live database; `has-pending-model-changes` confirmed clean
  afterward. `nx run his-billing:build:production` clean -- extends the existing `fixed-assets`
  route (only the backend was restarted), adding a Split row action and a two-part Split Asset form
  to the existing page (the backend command itself accepts any number of parts; the UI deliberately
  exposes exactly two, the overwhelmingly common real case, the same "simplest version that's still
  real" reasoning behind every other UI choice this slice made).
  Live end-to-end against the running API: registered a real asset (cost 12000), rejected a
  mismatched-parts split (11000 against a 12000 original) with `FixedAsset.SplitCostMismatch`,
  then split it for real into two parts (7000 + 5000) and confirmed both children Active with the
  correct inherited accounts and `SplitFromFixedAssetId`, and the original Disposed. Ran real
  depreciation on one child, confirmed a further split attempt on it was correctly rejected with
  `FixedAsset.HasHistory`, then reversed that one test journal entry as cleanup (Split itself posts
  no journal entry, so nothing else needed reversing). Also drove the Split Asset form through a
  real browser session end-to-end on a second real asset -- filled both parts, submitted, and
  confirmed the table showed the original Disposed and both new children Active with the correct
  costs.

**Not** part of this slice: Merge (spec §37's own "if needed" qualifier), Declining/Double-Declining
Balance and Units of Production depreciation methods, and Asset Categories/Depreciation Schedules as
their own entities -- all unchanged from the original slice's own note. Splitting an asset that
already has depreciation/impairment/revaluation history remains deliberately unsupported.

## Vertical slice done end-to-end: Fixed Assets (Merge)

Picked up spec §37's very last item, Asset Merge -- the mirror image of Split, and the one the spec
itself marks optional ("إذا لزم", "if needed"). With every other real, well-scoped Billing candidate
this session currently blocked on something genuine (one-to-many bank matching's regression risk to
already-tested handlers; Budget Control's blast radius across every posting handler, confirmed by
grepping for a shared posting abstraction to hook it into and finding none; Tax's remaining gaps
needing line-item tax on invoices first; Inventory needing team ownership resolved), Merge stood out
as the one candidate that was both real and cleanly scoped, precisely because Split had already
proven the design pattern that makes it safe.

Applied the exact same no-history precondition Split established, mirrored in the other direction:
a merge is only allowed when **none** of the source assets has any depreciation, impairment, or
revaluation history yet, sidestepping the same hard problem (no principled way to combine multiple
sources' own separate ledger rows into the merged asset's single ledger) rather than working around
it. Sources must also share all three GL accounts, since the merged asset can only point at one set
-- letting the caller pick different accounts per source with no principled way to reconcile them
was rejected as unnecessary complexity for a first version.

- **Zero new Domain mutators beyond one thin wrapper** -- the merged asset is created via the exact
  same `FixedAsset.Create` static factory every other slice already calls (merged cost = the
  sources' costs summed, computed in the handler, never caller-supplied, so it cannot drift from the
  sources' own totals); each source is retired via a new `MarkMergedInto(targetId)`, which is just
  `MarkDisposed()` plus recording where its value went -- no independent guard clause duplicated.
- **`MergedIntoFixedAssetId` is Split's lineage FK in reverse** -- same self-referencing,
  nullable-Guid, one-way pattern as `SplitFromFixedAssetId`/`JournalEntry.ReversalOfJournalEntryId`,
  just pointing forward (source -> merged target) instead of backward, since Merge is N sources -> 1
  target where Split is 1 original -> N children.
- **Nothing posts to the GL** -- the same reasoning Split and Transfer already established: every
  source and the merged asset all share the same three accounts, so the total balance in them is
  unaffected by a merge, only how it is consolidated across asset records in the subledger.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1046/1046 (2 new: `MarkMergedInto` sets status/target, rejects an already-disposed asset), full
  Application suite 1112/1112 (9 new `MergeFixedAssetsLifecycleTests` covering the happy path, GL
  no-op, a three-source sum, account-mismatch rejection, depreciation/impairment history rejections,
  an already-disposed-source rejection, a duplicate-source-id rejection, and a code-collision
  rejection, plus 3 new `MergeFixedAssetsCommandValidatorTests` for the list-shape rules a
  handler-level test can't reach). Migration `AddFixedAssetMergeTarget` (one nullable FK column, one
  index) applied to the live database; `has-pending-model-changes` confirmed clean afterward.
  `nx run his-billing:build:production` clean -- extends the existing `fixed-assets` route (only the
  backend was restarted), adding a standalone "Merge Assets" card (not tied to the row-selection
  detail area, since a merge spans two assets rather than acting on one already-selected one) with
  two source-asset dropdowns and the merged asset's own fields.
  Live end-to-end against the running API: rejected a single-source merge (validator), merged two
  real assets (7000 + 5000) for real and confirmed the merged asset's cost/accounts and both
  sources' Disposed status and `mergedIntoFixedAssetId`, confirmed the account-mismatch rejection
  with two sources on different asset accounts, confirmed the history-precondition rejection once a
  source had real depreciation posted, then reversed that one test journal entry as cleanup (Merge
  itself posts no journal entry). Also drove the Merge Assets form through a real browser session
  end-to-end -- selected two real Active assets from the dropdowns, filled the merged asset's
  fields, submitted, and confirmed the table showed both sources Disposed and the new merged asset
  Active with the summed cost.

This closes every item spec §37 lists. Fixed Assets has no further open disposal/adjustment
operation -- only the depreciation-method and category/class gaps noted in the roadmap table above
remain, both deliberate exclusions from the very first Fixed Assets slice.

## Vertical slice done end-to-end: Year-End Closing + Balance Sheet Current Year Earnings

With Fixed Assets' §37 backlog fully closed, the other standing candidates all still had a real
blocker (one-to-many bank matching's regression risk to already-tested Match/Unmatch handlers;
Budget Control's blast radius across every posting handler with no shared abstraction to hook it
into; Tax's remaining gaps needing line-item tax on invoices first; Inventory needing team ownership
resolved). Rather than force one of those, looked across the rest of the roadmap table for a real,
self-contained, non-team-blocked gap and found one already flagged in plain sight: the Reporting
row's own note that "Balance Sheet won't balance... until Period-End Closing/Opening Balances
exist" -- and `CloseFiscalYearCommandHandler` already existed as a bare `fiscalYear.Close()` status
flip, with no test file at all, never having posted spec §117's Revenue Closing/Expense
Closing/Retained Earnings Transfer.

- **One real Closing Journal Entry, not three named steps** -- `CloseFiscalYearCommand` now takes a
  caller-chosen `RetainedEarningsAccountId` and `ClosingEntryDate`. If the fiscal year has any
  Revenue or Expense activity (computed via the year's last fiscal period through the exact same
  `PeriodToDateActivity` calculator every other Financial Statement already shares), it posts one
  entry: Dr every Revenue account for its full-year balance (zeroing it), Cr every Expense account
  for its full-year balance (zeroing it), and a Dr/Cr plug against Retained Earnings for the
  difference -- Revenue Closing + Expense Closing + Retained Earnings Transfer folded into one
  entry, the same "simplest version that's still real" reasoning behind every other GL-simplified
  slice this session (Sale's disposal + gain/loss, Revaluation's own single account). If Revenue
  exactly offsets Expense, the plug line is skipped entirely (the zeroing lines already balance on
  their own). If there's no Revenue/Expense activity at all, no entry is posted -- the year simply
  closes. Only once the entry (if any) is posted does `fiscalYear.Close()` actually run, and
  everything shares one `SaveChangesAsync`, so a failed close leaves nothing behind.
- **Balance Sheet's own "won't balance" gap closed without any special-casing** -- added a computed
  (never stored) "Current Year Earnings" line to the Equity section: this year's Revenue minus
  Expense, the identical figure the Income Statement already reports for the same period. For a
  still-Open year this is exactly what makes Assets = Liabilities + Equity hold before any formal
  closing happens. For an already-Closed year it naturally reads zero -- the real Closing Journal
  Entry already zeroed Revenue/Expense and moved the amount into Retained Earnings itself -- so the
  same formula produces the right answer in both cases with zero branching on the fiscal year's own
  status. `GetStatementOfChangesInEquityQueryHandler` needed no changes at all: it already reported
  Net Income as its own field for the exact same reason.
- **`FiscalYear.Close()` itself needed zero changes** -- the whole slice is orchestration plus one
  new report line; the only Domain-layer touch anywhere is nonexistent, since Close() was already a
  correct, minimal state transition.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  unchanged at 1046/1046 (no Domain changes), full Application suite 1123/1123 (9 new
  `CloseFiscalYearCommandHandlerTests` covering profit/loss/exact-offset closing math, no-activity
  closing, double-close rejection, no-periods/last-period-closed/inactive-account rejections, and 2
  new `GetBalanceSheetQueryHandlerTests` proving both the Current Year Earnings line's presence when
  there is Revenue/Expense activity and its absence when there is none -- plus the existing Balance
  Sheet test's own fixture reworked to isolate a Payable-sign-convention check onto a new Inventory
  account so it no longer accidentally exercised Revenue). No migration needed -- no new stored
  fields anywhere. `nx run his-billing:build:production` clean -- extends the existing
  `fiscal-years` and `balance-sheet` routes (only the backend was restarted), adding a Retained
  Earnings Account selector and a confirmation dialog (since Close now has a real financial effect)
  to the Fiscal Years page, and an updated Balance Sheet subtitle explaining the new line.
  Live end-to-end against the running API and in a real browser session, using a dedicated,
  isolated test fiscal year (rather than touching the shared FY2026 every other slice's test data
  lives in): posted a real 5000 Revenue and 2000 Expense entry, confirmed the Balance Sheet balanced
  (Assets 3000 = Liabilities 0 + Equity 3000, all via the computed Current Year Earnings line) while
  the year was still Open, closed the year for real, confirmed the posted Closing Journal Entry's
  exact Dr/Cr lines and 3000 Retained Earnings transfer, confirmed a second close attempt was
  correctly rejected, and confirmed the Balance Sheet now balanced the same way but through the real
  Retained Earnings account instead of the computed line -- then confirmed the real FY2026 (with
  months of accumulated activity from every other slice this session) still rendered a correct,
  balanced Balance Sheet with zero errors. Also drove the Fiscal Years page's new confirmation
  dialog through a real browser session (selecting the Retained Earnings account, triggering the
  dialog, then explicitly Cancelling rather than confirming against the shared FY2026, to avoid
  posting a real closing entry against every other slice's live test data).

**Not** part of this slice: §116's Period-End Closing Checklist (the broader procedural workflow,
not GL mechanics), §118-119 Accruals/Prepayments, Cash Flow's own separate `BeginningCash` gap (no
clean computed-line fix found for it the way Balance Sheet had one), and §68-77's broader Reporting
Engine.

## Vertical slice done end-to-end: Cash Flow's real Beginning Cash

A same-session follow-up to the Balance Sheet fix: that slice's own "Not part of this slice" note
named Cash Flow's `BeginningCash` (hardcoded to `0m`) as a distinct gap with "no clean computed-line
fix found for it the way Balance Sheet had one." Looked again rather than leaving it deferred, and
found the fix was the same shape after all, just aimed at a different boundary.

- **The real bug wasn't really "Beginning Cash is zero"** -- it was that the handler's own
  `endingCash` local variable was actually computing *net change in cash for the current fiscal year
  to date*, not the true cumulative ending cash balance, because it reused
  `PeriodToDateActivity`'s deliberately within-one-fiscal-year scope. That's the correct scope for
  every other report sharing that calculator (Income Statement, Budget vs Actual, Tax Summary all
  *should* reset at the fiscal-year boundary, since Revenue/Expense are temporary accounts) but wrong
  for a real cash balance, which is a permanent-account concept that must carry forward regardless of
  the fiscal-year boundary.
- **One new live-computed number, no new stored field** -- added
  `ComputeCashBalanceBeforeFiscalYearAsync`: sums every cash-account line's net debit across every
  fiscal period (in any fiscal year) that ended before the current fiscal year's own start date.
  Renamed the old `endingCash` local to `netChangeInCash` (what it actually was) and now compute the
  real `EndingCash` as `BeginningCash + netChangeInCash` -- the standard cash-flow-statement identity,
  finally true rather than coincidentally true only because this session's live data has never had a
  second fiscal year to expose the gap.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  unchanged at 1046/1046, full Application suite 1124/1124 (1 new
  `GetCashFlowStatementQueryHandlerTests` case: a prior fiscal year with its own posted cash activity
  correctly carries forward as `BeginningCash`, while `NetChangeInCash` stays scoped to the current
  year alone). No migration needed. `nx run his-billing:build:production` clean -- only the page's
  own subtitle text needed updating (it previously stated Beginning Cash was "always zero -- correct
  for a single fiscal year of data"); the reconciliation section itself already rendered the three
  figures generically and needed no template change.
  Live end-to-end against the running API and in a real browser session, using two real fiscal years
  already present from this session's own accumulated work rather than fabricating new fixtures:
  fetched FY2026's own Cash Flow Statement for its latest period and confirmed its `EndingCash`
  (7510.00, real accumulated activity from dozens of prior slices) exactly matches the later
  "Closing Verification Year" fiscal year's own `BeginningCash` -- proof the carry-forward is
  mathematically exact against real data, not just a synthetic test case. Confirmed the same figures
  rendering correctly in a real browser session.

**Not** part of this slice: §68-77's broader Reporting Engine, and the same "cumulative since
inception vs. since this fiscal year's start" question this slice's own fix surfaces for Balance
Sheet's Asset/Liability/Equity lines themselves (currently still scoped to the same fiscal year as
the selected period, same as every other `PeriodToDateActivity` consumer) -- unlike Cash Flow, that
would mean widening the accumulation window for an already-shipped, just-modified report rather than
adding one new number to it, and is deliberately left as a separate, more invasive follow-up rather
than bundled in here.

## Vertical slice done end-to-end: Balance Sheet since-inception (Assets/Liabilities/Equity)

The Cash Flow slice's own "Not part of this slice" note named this exact gap and deliberately left
it deferred as "more invasive... touches an already-shipped report's existing lines rather than
adding one new figure." Looked again anyway rather than leaving it deferred a second time, since the
Cash Flow fix had just proven the underlying pattern works.

- **Added `PeriodToDateActivity.ComputeSinceInceptionAsync`** -- the permanent-account counterpart to
  the existing `ComputeAsync`: cumulative across every fiscal period in *any* fiscal year that ended
  on or before the selected period, not just periods within the selected period's own fiscal year.
  `ComputeAsync` itself is untouched, so every other consumer (Trial Balance, Income Statement,
  Budget vs Actual, Tax Summary, Statement of Changes in Equity) keeps its existing, correct
  fiscal-year-scoped behavior with zero risk of regression -- confirmed by the full Application suite
  staying green throughout.
- **Balance Sheet's Assets/Liabilities/Equity now use the since-inception figure**, so a second fiscal
  year's own Balance Sheet correctly carries forward everything real posted to a real GL account from
  every prior year, rather than silently resetting to zero at the fiscal-year boundary the way it did
  before (a strictly worse gap than the one this slice closes, just never exposed before now because
  this session's live data had only ever had one fiscal year).
- **A genuine discovery mid-build, not just an extension**: switching Assets/Liabilities/Equity to
  since-inception exposed that the existing "Current Year Earnings" line (Revenue minus Expense) was
  still fiscal-year-scoped, which meant an *earlier* fiscal year's own not-yet-closed income became
  invisible to a *later* year's Balance Sheet -- a real imbalance, caught live against this session's
  own accumulated test data before being shipped, not left in a synthetic test alone. Fixed by scoping
  "Current Year Earnings" to since-inception too: any fiscal year's unclosed income sits in its
  Revenue/Expense accounts exactly like any other unclosed balance until a real Closing Journal Entry
  zeroes it, so the same since-inception figure correctly captures every not-yet-closed year's own
  leftover income in one number, with no per-year iteration and no branching on any fiscal year's own
  status anywhere in the handler.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  unchanged at 1046/1046, full Application suite 1126/1126 (2 new `GetBalanceSheetQueryHandlerTests`
  cases: a prior fiscal year's own Asset/Liability/Equity activity carrying forward with no
  Revenue/Expense involved, and -- the case the live discovery above surfaced -- a prior fiscal year's
  own unclosed Revenue correctly surfacing on the Current Year Earnings line when viewed from a later
  fiscal year's own report). No migration needed. `nx run his-billing:build:production` clean -- only
  the page's own subtitle text needed updating.
  Live end-to-end against the running API: fetched the later "Closing Verification Year" fiscal
  year's own Balance Sheet and initially found it genuinely did *not* balance (Assets 7660 vs.
  Liabilities + Equity 5605) -- exactly the live discovery above, caught before being called done --
  then confirmed it balanced correctly (Assets 7660 = Liabilities 1805 + Equity 5855, Current Year
  Earnings correctly showing FY2026's own 2055 of unclosed income) once the fix above was applied,
  and confirmed FY2026's own standalone Balance Sheet was completely unaffected (still 4660 = 1805 +
  2855, same Current Year Earnings figure, self-consistent between both views).

**Not** part of this slice: §68-77's broader Reporting Engine, and the identical "since-inception vs.
fiscal-year-scoped" gap Trial Balance and Statement of Changes in Equity still have for their own
permanent-account lines -- each would need its own careful look at how it currently presents a
"beginning balance" before this same fix could be safely applied, so deliberately left as separate,
not-yet-scoped follow-ups rather than bundled in here.

## Vertical slice done end-to-end: Trial Balance + Statement of Changes in Equity since-inception

The last two "since-inception vs. fiscal-year-scoped" gaps flagged after the Balance Sheet fix,
closed together since both turned out to need the same `PeriodToDateActivity` building blocks
already built for Balance Sheet and Cash Flow -- no new architectural pattern needed this time,
just applying the two already-proven ones to the two remaining reports.

- **Trial Balance: switched to `ComputeSinceInceptionAsync` uniformly, no per-account-type
  branching** -- unlike Balance Sheet (which needs a genuine split between permanent and temporary
  accounts), a Trial Balance's entire purpose is proving total debits equal total credits, which
  requires every account to be summed over the exact same set of posted entries. A mixed scope (as
  Balance Sheet needs) would silently drop one side of an out-of-range entry's own lines and falsely
  appear unbalanced -- so the fix here is simpler than Balance Sheet's, not a variant of it.
- **Statement of Changes in Equity: real per-account `BeginningBalance`, `PeriodActivity` left
  alone** -- added `PeriodToDateActivity.ComputeTotalsBeforeDateAsync`, a new shared building block
  for "everything posted before a given date" (generalizing what Cash Flow Statement's own private
  `ComputeCashBalanceBeforeFiscalYearAsync` already did just for cash accounts). Cash Flow Statement
  itself was refactored to call the new shared method instead of its own now-redundant private one,
  removing duplicated period/entry-resolution logic with no behavior change (confirmed by its own
  existing tests staying green). `PeriodActivity` intentionally stays scoped to just the selected
  fiscal year -- that is the entire point of a "changes in equity during the year" statement, unlike
  Balance Sheet's own point-in-time snapshot -- so an Equity account with real prior-year history but
  no activity this year still gets a correct `BeginningBalance` and `EndingBalance` even though it
  contributes nothing to `PeriodActivity`.
- **Verified for real**: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  unchanged at 1046/1046, full Application suite 1128/1128 (1 new `GetTrialBalanceQueryHandlerTests`
  case proving cross-fiscal-year carry-forward while staying balanced, 1 new
  `GetStatementOfChangesInEquityQueryHandlerTests` case proving a real carried-forward
  `BeginningBalance`; Cash Flow Statement's own existing tests confirmed unaffected by its refactor).
  No migration needed. `nx run his-billing:build:production` clean -- only both pages' own outdated
  subtitle text needed updating (Trial Balance's and Statement of Changes in Equity's both still
  described the pre-fix, fiscal-year-only behavior, the latter still claiming "no period-end closing
  process yet" despite `CloseFiscalYearCommand` existing for several slices already).
  Live end-to-end against the running API using the same two real fiscal years as the Balance Sheet
  slice: Trial Balance's own report-level totals for the later year matched exactly
  (122706.6666 debit = 122706.6666 credit) across dozens of real accounts and this session's entire
  history of postings; Statement of Changes in Equity's own `TotalEndingEquity` for the same period
  (3800.00) matched Balance Sheet's own `TotalEquity` for that identical period exactly, cross-
  validating the fix across two independently-computed reports rather than checking either in
  isolation. **Live browser verification for this slice specifically was blocked by an unrelated
  local dev-tooling issue** discovered mid-verification: the frontend dev-server stack (his-shell,
  his-billing, and the dev-proxy unifying them on :8090) had gone down at some point earlier in this
  long session alongside Redis (both restarted successfully), but `tools/dev-proxy.mjs` itself turned
  out to have a pre-existing asset-routing bug unrelated to any change in this slice -- confirmed via
  curl that it forwards `/billing/*.js` requests to the billing dev server with the prefix still
  attached, which that server's flat-root static file serving can't resolve, silently falling back to
  serving `index.html` for every JS asset. Flagged as a separate follow-up task rather than fixed
  here (out of scope for a backend reporting slice); the frontend pages' own templates are unchanged
  except for plain subtitle text, and render generically over the same DTOs already proven working in
  a real browser session for the closely related Balance Sheet/Cash Flow pages earlier this session.

**Not** part of this slice: §68-77's broader Reporting Engine, and the dev-proxy asset-routing bug
found in passing (flagged as its own follow-up task, since it affects every module app's local dev
workflow, not just Billing).

## Vertical slice done end-to-end: One-to-Many Bank Matching

Bank Reconciliation's own last standing gap (flagged since that slice shipped), picked up after
every other remaining Billing candidate was reconfirmed genuinely blocked: reworking
`BankStatementLine`'s matching model from a single nullable FK to a real one-to-many join entity,
accepting the regression risk to the already-tested Match/Unmatch handlers and the adjusted-balance
formula this required.

- **`BankStatementLineMatch` replaces `MatchedBankTransactionId`** -- a new child entity under
  `BankStatementLine` (`_matches` collection, same backing-field navigation pattern every other
  child collection in this codebase already uses), letting one statement line hold several matched
  transactions at once (several transactions clearing together as a single bank line). `Match` now
  takes `IReadOnlyList<Guid>` instead of one `Guid` (guards: at least one id, line not already
  matched); `Unmatch` stays all-or-nothing per line -- there is no "unmatch just one transaction out
  of a multi-match group," fixing a mistake means unmatching the whole line and rematching correctly,
  the same minimalism this session applies everywhere a narrower-but-real option exists.
- **`Cascade`, not this codebase's otherwise-universal `Restrict`, for the new child relationship**
  -- deliberately, and safely: `AuditableEntitySaveChangesInterceptor` already converts *every*
  `EntityState.Deleted` entry into a soft delete at the SQL level regardless of EF's configured
  `DeleteBehavior`, so nothing is ever physically removed either way. What `Cascade` actually buys
  here is correctness: `Restrict` would stop EF's change tracker from marking an orphaned
  `BankStatementLineMatch` (removed from `_matches` by `Unmatch()`) for deletion at all, since EF
  refuses to auto-delete a required-relationship orphan under `Restrict`.
- **Filtered unique index scoped to `IsDeleted = false`, not `IS NOT NULL`** -- the old model's own
  index (`WHERE "MatchedBankTransactionId" IS NOT NULL`) doesn't translate directly: after
  `Unmatch()` soft-deletes a match row, the row still physically exists, so a naive unique index on
  `BankTransactionId` alone would permanently block that transaction from ever being matched again.
  Scoping to only active rows correctly frees a transaction back up after unmatching, verified live
  by matching, unmatching, and re-matching the same two transactions successfully.
- **Amount-sum validation generalizes the old exact-equality check**: the combined *signed* sum of
  every transaction in the request (Deposit/TransferIn positive, Withdrawal/TransferOut negative)
  must equal the statement line's own signed amount exactly, batch-validated in one query (load all
  N transactions, compare `Count` against the requested id count to catch missing/duplicate ids --
  the same batch-validation shape this session's Fixed Asset Split/Merge slices already established)
  rather than N individual round-trips.
- **A real, caught-before-shipping EF footgun**: adding the new child rows via
  `unitOfWork.Repository<BankReconciliation>().Update(reconciliation)` alone silently threw
  `DbUpdateConcurrencyException` under test -- `DbSet.Update()`'s graph-walk marks any reachable
  entity with a non-default key as `Modified` rather than `Added` when it isn't already tracked, and
  since every entity in this codebase generates its own `Guid` at construction time (not on save),
  a brand-new `BankStatementLineMatch` looks exactly like an existing, untouched row to that
  heuristic. Fixed with the same explicit `dbContext.BankStatementLineMatches.AddRange(line.Matches)`
  workaround `AddBankStatementLineCommandHandler` already documented for the identical parent/new-
  child shape -- now cross-referenced from both call sites instead of being a one-off comment.
- **A second real bug, this time in the frontend**: the initial multi-select UI bound
  `[ngModel]="selectedForLine(line.id)"` where the getter returned `... ?? []` -- a fresh array
  literal on every call. Under OnPush change detection with PrimeNG's multiselect, that unstable
  reference identity was enough to hang the page's own change-detection cycle for real (reproduced
  live in a real browser tab, not just a lint concern). Fixed with a single stable
  `EMPTY_SELECTION` constant returned instead of a new literal each time -- the general lesson
  (never return a fresh array/object from a template-bound getter) is now documented at the call
  site for the next multi-select this codebase adds.
- **Verified for real**: `dotnet build` clean. `dotnet test` clean -- Domain 1048/1048 (2 new:
  `MatchLine_MultipleTransactions_AddsOneMatchPerTransaction`, `MatchLine_NoTransactions_Throws`),
  Application 1129/1129 (1 new: `Handle_MultipleTransactionsSummingToLineAmount_Succeeds`, plus every
  existing Bank Reconciliation test updated to the new list-based API). Migration
  `AddBankStatementLineMatches` applied to the live database, including a data-migration step
  (`INSERT ... SELECT`) copying the two real `MatchedBankTransactionId` rows that already existed
  from this session's earlier Bank Reconciliation work into the new join table *before* the old
  column was dropped -- confirmed live afterward that both rows carried over with the correct
  `BankStatementLineId`/`BankTransactionId` pairs; `dotnet ef migrations has-pending-model-changes`
  clean. `nx run his-billing:build:production` clean. Live end-to-end against the running API:
  recorded a second real deposit ($50) alongside an existing outstanding one ($100), added a $150
  statement line, matched both transactions to it in one call, confirmed the reconciliation report
  correctly showed both as a single line's `Matches` and zero remaining outstanding transactions
  with `AdjustedBankBalance` recalculated accordingly; unmatched and confirmed both transactions
  returned to Outstanding; re-matched successfully, proving the soft-delete-scoped unique index
  frees a transaction back up correctly. **Also verified in a real browser session** (his-shell +
  his-billing + dev-proxy on :8090) -- discovered along the way that the dev-proxy's target API port
  (5185, matching the API project's own `launchSettings.json` "http" profile) didn't match where
  this session had been starting the backend (5080), which is what the last several slices' own
  "browser click-through not attempted" notes were actually running into; starting the API on the
  correct port resolved it. Logged in as `admin`, selected the reconciliation used for the curl
  verification above, used the multi-select picker to match both outstanding transactions to the
  $150 line in one action, confirmed both rendered as separate matched-transaction tags and the
  Outstanding table correctly emptied, then unmatched through the UI and watched both transactions
  reappear in Outstanding with `AdjustedBankBalance` updating live -- the full one-to-many workflow
  confirmed working through the actual UI, not just the API.

**Not** part of this slice: automatic/suggested matching (spec §34 lists it -- this stays
manual-only), and a dedicated "unmatch one transaction out of a group" action (deliberately not
modeled; see the all-or-nothing note above).

## Vertical slice done end-to-end: Budget Control (spec §54)

Budget's own last standing gap, re-examined fresh rather than deferred again on the strength of an
earlier session's stale note: that note assumed a new pipeline behavior would need its own
reflection-based mechanism to build a generically-typed `Result<T>` failure across ~30 posting-
capable handlers. Neither half of that was still true -- `ResultFactory.CreateFailure<TResponse>`
already exists and is already proven by `AuthorizationBehavior`/`ValidationBehavior`, and a real,
shippable version only needs one entry point, not thirty.

- **One new pipeline behavior, opt-in via one new marker interface** -- `IBudgetControlledCommand`
  (`Common/Messaging`) exposes just a `JournalEntryId`; `BudgetControlBehavior<TRequest,TResponse>`
  (`Common/Behaviors`, registered between `AuthorizationBehavior` and `TransactionBehavior` --
  reject before a transaction is even opened) is a no-op pass-through for every request that doesn't
  implement it. Currently only `PostJournalEntryCommand` opts in -- every other auto-posting command
  (Deposits, Payments, Cheques, ...) is deliberately not covered by this slice, the same narrow-
  entry-point scoping this session has applied to every other spec-optional feature.
- **Blocking only, summed across every named budget, tolerant of accounts with no budget at all** --
  the check loads the pending Journal Entry's own lines, groups them by (Account, Cost Center), and
  for each combination that has at least one real `BudgetLine` (from *any* `Budget` targeting that
  year -- `Budget.Code` is unique, not `FiscalYearId`, so more than one named budget can co-exist for
  the same year) computes fiscal-year-to-date actual (reusing `PeriodToDateActivity.ResolvePeriodAsync`,
  the same building block Financial Statements already share) plus this entry's own not-yet-posted
  effect, and blocks if that projected total would exceed the summed budgeted amount. A combination
  with zero budget lines is skipped entirely and cheaply, before either heavier query runs -- an
  unbudgeted account posts exactly as freely as it always has. Warning and requiring-approval (spec
  §54's other two listed modes) are not modeled -- blocking is the simplest real version, the same
  deliberate narrowing every other spec-optional mode in this codebase has already gotten (Budget
  itself only ever creates the `Original` version).
- **Verified for real**: `dotnet build` clean. `dotnet test` clean -- Application 1137/1137 (8 new,
  `BudgetControlBehaviorTests` exercising every branch: pass-through for a non-opted-in request, a
  not-found entry, an unbudgeted account, comfortably within budget, exactly at budget (not blocked --
  only *exceeding* blocks), over budget from this entry alone, and -- the case that actually proves
  the check is cumulative rather than a naive per-entry comparison -- over budget only when combined
  with *already-posted* fiscal-year-to-date activity that neither the prior posting nor this one would
  exceed on its own). No migration needed (a pure query-time gate, no new persisted state); confirmed
  via `dotnet ef migrations has-pending-model-changes`. Live end-to-end against the running API and
  this session's own real accumulated budget data: an already-over-budget account (Office Supplies,
  1,570 actual against a 1,000 budgeted line from earlier budget-slice testing) correctly blocked a
  new $50 posting to it with a message naming the exact projected total and budgeted figure; a
  Travel/CC-IT combination with real headroom (1,500 of 2,000) accepted a $300 posting, then correctly
  blocked a second $300 posting that would have pushed the *cumulative* total to 2,100 -- proving the
  check tracks real posted history, not just the single entry being posted; an unbudgeted account
  accepted a deliberately huge ($999,999) posting without issue. **Also verified in a real browser
  session**, which surfaced a second, unrelated, genuinely pre-existing bug along the way: the
  Journal Entries page's own `post`/`submit`/`reverse` error handlers read `err?.error?.detail`, the
  shape an `HttpErrorResponse` has *before* `error.interceptor.ts`'s global normalization -- but
  every HTTP error reaching a `.subscribe({ error })` callback in this app has already been through
  that interceptor for a long time now, flattened into an `AppError` with `detail` as a direct,
  always-populated property, so `err?.error?.detail` was always `undefined` and silently fell back to
  a generic message. Confirmed live: the toast read "Failed to post journal entry." instead of the
  real Budget Control message, until fixed. Fixed the three call sites in this one file (the same bug
  exists, unfixed, in 18 other files across three module apps -- flagged as its own follow-up task
  rather than swept here, since fixing every occurrence is a large, purely mechanical change entirely
  unrelated to Budget Control itself). After the fix, confirmed live in the browser that clicking
  Post on the already-blocked entry shows the real, specific message.

**Not** part of this slice: warning/requiring-approval modes (blocking only), Budget Control on any
command besides `PostJournalEntryCommand`, and the pre-existing `err?.error?.detail` bug in the other
18 affected files (flagged separately).

## Vertical slice done end-to-end: Accruals & Prepayments (spec §118-120)

Picked after "Gross Profit by Salesperson" (a repeatedly-flagged Sales follow-up) turned out to be a
false lead on fresh investigation -- it needs `SalesInvoice` line items *and* Inventory cost
valuation, neither of which exist anywhere in this codebase, making it more blocked than Tax's own
standing gap, not less. Accruals/Prepayments (§118-120), Fiscal Periods' own last standing gap, had
no such hidden prerequisite: the Fiscal Period lifecycle, the JE posting engine, and
`JournalEntry.CreateReversal` all already exist and are exercised elsewhere in this session.

- **Two distinct real shapes, not one generic "scheduling engine"** -- §118 Accruals (recognize an
  Expense/Revenue amount before the real invoice arrives) is a single immediate-post event, reversed
  later; §119 Prepayments (a lump sum distributed across future periods, §120's own "$12,000 / 12
  Months / $1,000/Month" example) is a parent schedule with N lines, each recognized independently.
  Built as two separate, small, real pieces rather than one shared abstraction spec §120 could
  otherwise be read to require -- the same deliberate narrowing this codebase applies whenever a spec
  section names an "Engine" without actually needing a generic, configurable one.
- **`Accrual` posts immediately, the same shape `RunDepreciation` already established** -- creating
  one *is* the posting event (Dr the caller-chosen Expense/Recognition account, Cr the caller-chosen
  Accrued Liability account for an Expense accrual; the reverse direction for a Revenue accrual), no
  separate Draft/Submit/Approve step needed since there's no new financial judgment involved beyond
  the amount itself. Reversing one (once the real invoice arrives) reuses
  `JournalEntry.CreateReversal` directly -- there is no separate "unwind" shape to invent, since a
  reversed accrual is just its own posted entry with debit/credit swapped, exactly what that method
  already builds.
- **`PrepaidSchedule`/`PrepaidScheduleLine` mirrors `FixedAsset`/`DepreciationEntry`'s own split** --
  the schedule itself posts nothing at creation (defining the plan isn't a financial event), while
  `RecognizePrepaidScheduleLineCommand` posts exactly one period's real Journal Entry per call, the
  same per-period ledger-entry shape `RunDepreciationCommand` already uses for a Fixed Asset.
  `TotalAmount` is derived by summing the lines rather than stored separately (the same "derive,
  don't store" precedent `Budget`'s own Quarterly/Annual figures already follow) -- there is no
  separate total that could ever drift out of sync with what the lines actually add up to.
- **A schedule is created whole, in one call** -- unlike `Budget`'s own lines (added incrementally,
  since different departments might contribute budget lines at different times), a prepaid/deferred
  schedule's entire point is knowing every period's planned amount up front, so
  `CreatePrepaidScheduleCommand` takes the full line list directly rather than requiring N separate
  `AddLine` calls.
- **A real, caught-before-shipping design correction**: initially wrote the exact same explicit
  `dbContext.<ChildSet>.AddRange(...)` workaround `AddBankStatementLineCommandHandler` and this
  session's own Budget Control slice both needed for adding a new child to an *already-tracked,
  pre-existing* parent -- but caught mid-write that it doesn't apply here, since
  `CreatePrepaidScheduleCommandHandler`'s parent is new too. `AddAsync()` on a brand-new aggregate
  root correctly cascades `Added` state to its whole graph, lines included, with no separate call
  needed; the explicit-add workaround is only for the narrower case of a *pre-existing* parent
  gaining new children after the fact.
- **Verified for real**: `dotnet build` clean. `dotnet test` clean -- Domain 1065/1065 (17 new:
  `AccrualTests`, `PrepaidScheduleTests`), Application 1150/1150 (13 new:
  `AccrualLifecycleTests`/`PrepaidScheduleLifecycleTests`, each walking the real Create -> Reverse /
  Create -> Recognize lifecycle through the actual handlers and asserting the exact posted debit/
  credit lines, not just success/failure). Migration `AddAccrualsAndPrepaidSchedules` applied to the
  live database (three new tables, a pure addition -- no data migration needed).
  `dotnet ef migrations has-pending-model-changes` clean. Two new permission pairs
  (`billing:accruals:*`, `billing:prepaid-schedules:*`) added to `IdentitySeeder`'s catalog, confirmed
  picked up automatically on the next API restart (the seeder is idempotent -- new codes get added
  and granted to Administrator without needing any manual database work). Live end-to-end against the
  running API and real accounts already in this session's own database: recorded a real Expense
  accrual (Dr Travel Expense/Cr Accounts Payable), confirmed the posted Journal Entry's exact lines,
  reversed it and confirmed both the accrual and its original entry flipped to Reversed with a real
  swapped-lines reversal entry; created a real two-line Prepaid Expense schedule ($1,000/month across
  January and February), recognized the January line and confirmed the exact Dr Expense/Cr Prepaid
  Asset lines, confirmed re-recognizing the same line correctly 409s. `nx run his-billing:build:production`
  clean, two new lazy chunks. **Verified in a real browser session end to end**: on the Accruals page,
  filled the real create form (type/amount/date/both account dropdowns/fiscal year -> period cascade)
  and recorded a real accrual, then reversed it through the UI's own confirm-and-post flow, watching
  its status flip from Posted to Reversed live; on the Prepaid Schedules page, selected the schedule
  created via the API, watched its lines render (January already Recognized, February still Pending),
  clicked Recognize on the February line, and watched it flip to Recognized with the summary table's
  own "2 / 2" count updating live -- the full workflow for both features confirmed working through the
  actual UI, not just the API.

**Not** part of this slice: automatic/suggested accrual reversal at period-open (spec doesn't call
for it, and no scheduled/background-job pattern exists anywhere in this codebase's Billing module to
build it on), unequal/rounding-aware auto-split of a lump sum across N periods (the command takes
explicit per-line amounts; the frontend could add an "auto-fill evenly" convenience later without any
backend change), and §116's broader Period-End Closing Checklist (the procedural workflow spanning
Bank Rec/AR/AP/Inventory/Tax review this section's own note already flagged as separate from the pure
GL mechanics built here).

## Vertical slice done end-to-end: GRNI Clearing on Purchase Invoice

Picked after discovering, while surveying what had landed on `main` during this branch's 205-commit
merge gap, that a concurrent Inventory-side effort had built the other half of a GL bridge Billing
never had: `InventoryPostingAccountMap` + `InventoryCostToJournalHandler` (a Billing-side
`INotificationHandler` reacting to Inventory's own `Inventory.Cost.Posted.v1` integration event,
posting Dr Inventory Asset/Cr Goods-Received-Not-Invoiced on every receipt). GRNI accrues on every
receipt this way, but nothing on the Billing side had ever been built to relieve it — `PurchaseInvoice`
posting always debited whatever `ExpenseAccountId` the caller chose with zero awareness of Inventory,
so the liability only ever grew.

- **Reused the existing `ExpenseAccountId` field rather than adding a new one** — `PostPurchaseInvoiceCommandHandler`
  already debits whatever that field holds and credits `PayableAccountId`; a new
  `PurchaseInvoice.LinkToGoodsReceipt(purchaseInvoiceReferenceId, goodsReceivedNotInvoicedAccountId)`
  domain method just repoints `ExpenseAccountId` to the resolved GRNI account before posting, so
  `PostPurchaseInvoiceCommandHandler` itself needed no changes at all. Only callable while the invoice
  is still Draft.
- **Reused Inventory's own `PurchaseInvoiceReference` (spec §6.10 three-way match) as the link target**
  rather than inventing a new entity — its own doc comment already states "Inventory does not own
  accounts payable... only the reference and quantities/amounts needed for the three-way match",
  making it a purpose-built extension point for exactly this. A new `PurchaseInvoiceReferenceId` FK on
  `PurchaseInvoice` points at it (cross-schema EF FK, the same pattern `PriceListLineConfiguration`
  already established for Billing → Inventory).
- **The GRNI account resolves automatically** from `InventoryPostingAccountMap`
  (`GoodsReceivedNotInvoiced` purpose, central/`FacilityId == null` fallback only — `PurchaseInvoice`
  has no facility concept of its own to look up a facility-specific override) rather than requiring the
  user to know or pick a GL account code by hand.
- **Double-link prevented two ways**: a proactive handler-level query (Conflict `PurchaseInvoice.ReferenceAlreadyLinked`
  if another invoice already references the same receipt) plus a DB-level filtered unique index
  (`WHERE "PurchaseInvoiceReferenceId" IS NOT NULL`) as a backstop, the same "clean error + constraint
  backstop" pattern used throughout this session.
- **New `GET /billing/purchase-invoices/unlinked-goods-receipts`** lists Inventory's own captured
  invoice references that no Billing invoice has claimed yet, so a user linking an invoice doesn't have
  to already know a reference's id — Inventory's own "Invoice Matching" screen already surfaces these
  same records for a user to find in the first place.
- **Two real, previously-latent bugs in the already-shipped GL bridge, found and fixed while verifying
  this slice live** — the bridge had never actually posted a single journal entry in this environment
  before now (no `InventoryPostingAccountMap` row had ever existed until this session created one), so
  neither defect had ever been exercised:
  1. **Nested-transaction crash.** `InventoryCostToJournalHandler` reacts synchronously, in-process, to
     the integration event `InProcessIntegrationEventPublisher` publishes from inside the *receipt's
     own* command transaction, and calls `sender.Send(new CreateJournalEntryCommand(...))`. Every
     command goes through `TransactionBehavior`, which unconditionally opened a *second*
     `BeginTransactionAsync` on the same connection — Npgsql doesn't support nested transactions, so
     this always threw `InvalidOperationException: The connection is already in a transaction`,
     which rolled back the *entire* outer command. In practice this meant every goods receipt would
     have been silently wiped out the moment finance configured a GRNI/Inventory-Asset account map.
     Fixed in [UnitOfWork.cs](../../../backend/src/Infrastructure/GreenLand.Infrastructure/Repositories/UnitOfWork.cs):
     `ExecuteInTransactionAsync` now checks `dbContext.Database.CurrentTransaction`; if one is already
     active it just runs the operation in place rather than starting a second one, since the outermost
     caller already owns commit/rollback.
  2. **Currency mismatch.** Several Inventory call sites (`CreateGoodsReceiptCommandHandler`,
     `StockTransferFeature`, `CreateWarehouseTransfer`/`VoidWarehouseTransfer`) hardcode `"JOD"` as the
     movement's currency whenever a purchase order has none of its own (routine — currency is optional
     deal terms, not required to receive against an order) — but Billing's seeded `Currencies` table
     only ever had USD/EUR/GBP, so every such movement's journal entry was rejected with
     `JournalEntry.InvalidCurrency`. Rather than hardcode a second, different fallback in
     `InventoryCostToJournalHandler` to paper over the mismatch, changed its own blank-currency
     fallback to query whichever currency Billing's own chart marks `IsBaseCurrency` (USD here) instead
     of a literal, and separately added JOD as a real, active (non-base) `Currency` plus a manual
     exchange rate — the actual missing configuration Inventory's own code has always assumed exists.
- **Verified for real**: `dotnet build` clean, 0 errors. `dotnet test` — Domain and Application suites
  both clean (a background full-suite run surfaced 8 `PostgresFixture.DisposeAsync()` teardown-timeout
  failures unrelated to any logic change here, confirmed by re-running solo/uncontended and inspecting
  each stack trace; this slice's own new tests use the SQLite in-memory fixture and are immune to that
  class of flake). Migration `AddPurchaseInvoiceGoodsReceiptLink` applied to the live database.
  `LinkPurchaseInvoiceToGoodsReceiptCommandHandlerTests` includes a dedicated
  `ReceiptThenLinkedInvoice_GrniAccountBalanceReturnsToZero` proof: posts a real receipt-accrual entry,
  links and posts a matching invoice, sums every line touching the GRNI account, and asserts the net
  balance is exactly zero.
- **Verified live against the real running API and a real Postgres database**, from a cold start with
  no GRNI infrastructure configured at all: created a real GRNI liability account and Inventory Asset
  account, an `InventoryPostingAccountMap` row for each purpose, a September 2026 fiscal period (none
  existed past February), a real Purchase Order → Goods Receipt → Quality Inspection (a second real
  user was created for this, since segregation-of-duties correctly rejects the same user both
  receiving and inspecting) for 500 units at $5.00, confirming the receipt posted a real Dr Inventory
  Asset $2,500 / Cr GRNI $2,500 journal entry — the GL bridge's first successful live posting ever, in
  this environment, after the two fixes above. Captured a real `PurchaseInvoiceReference` via
  Inventory's own three-way-match endpoint, confirmed it appeared on
  `GET /purchase-invoices/unlinked-goods-receipts`, created a Draft `PurchaseInvoice`, linked it
  (confirmed `expenseAccountId` repointed to the GRNI account), posted it, and confirmed the resulting
  journal entry's exact Dr GRNI $2,500 / Cr Payable $2,500 lines. Summed every line ever posted to the
  GRNI account across both entries: net balance exactly $0.00. Also confirmed live: linking a second
  invoice to the same already-linked reference correctly 409s (`PurchaseInvoice.ReferenceAlreadyLinked`),
  and the reference disappears from the unlinked-list endpoint once claimed.

**Not** part of this slice: price-variance splitting into a separate variance account (the full
invoiced amount clears GRNI directly; a real price variance is what `PurchaseInvoiceReference.MatchStatus`
already exists to flag for review, not something this slice enforces or blocks on), per-facility GRNI
account resolution (`PurchaseInvoice` has no facility concept of its own — central fallback only), and
any write-back to `PurchaseInvoiceReference` itself (read-only from Billing's side, consistent with its
own documented "Inventory doesn't own posting state" design).

## Vertical slice done end-to-end: Purchasing Controls (§21 / §122 / §123)

Step 12 was "Not Started from Billing's side" because Inventory already owns a real purchasing pipeline and
the earlier attempt to build a Billing one collided with it. On sign-off to proceed, the question that
mattered was what Billing genuinely owns: not the workflow (requisition -> quotation -> PO -> receipt, all
Inventory's) but the *controls on the money leaving*. Reading §20-21 and §122-123 against what exists showed
that three-way matching was computed by Inventory and then ignored -- `PurchaseInvoiceReference.MatchStatus`
and its tolerances existed, yet an invoice with a variance posted and paid like any other.

- **Three-way-match enforcement (§21).** `PurchaseMatchPolicy` turns a linked invoice plus its
  `PurchaseInvoiceReference` into Clean / Variance / Overridden (NotApplicable when there is no goods
  receipt: a service or expense purchase has nothing to match). Variance = the reference is Unmatched or
  flagged for quantity/price beyond *its own* tolerances (they are supplier/contract terms, so they live on the
  reference), **or** the invoice was keyed for a different sum than the captured supplier invoice beyond the
  reference's price tolerance -- nothing else stopped a Draft being keyed for a different amount than the invoice
  it claims to record. `PostPurchaseInvoiceCommandHandler` refuses a Variance invoice (409
  `PurchaseInvoice.MatchVariance`, detail says what differs). Because payment requires a Posted invoice, this
  also gates "prevent payment" without a second check. A missing reference counts as a variance, never a pass.
- **Override, with accountability.** `PUT /purchase-invoices/{id}/override-match` (own permission
  `billing:purchase-invoices:override-match`, separate from posting) records reason, who and when on the invoice.
  Segregation of duties (§103): the invoice's creator cannot override it (403). Only a linked Draft with an
  unresolved variance can be overridden; re-linking to a different receipt clears the override, since it accepted
  one specific match. An overridden invoice still shows "Overridden" with the reason, so the exception stays
  visible after it posts.
- **Supplier procurement controls (§122).** `Supplier.ProcurementStatus` {Approved, OnHold, Blacklisted} with a
  mandatory reason for the latter two, deliberately separate from `IsActive` (retire the record) -- a hold is a
  live relationship with a temporary stop. Everything defaults to Approved so nothing existing changes. Not
  Approved blocks creating an invoice, posting an already-keyed draft (a hold placed afterwards still bites),
  supplier payments and supplier advances. `PUT /suppliers/{id}/procurement-status`, own permission
  `billing:suppliers:set-status`.
- **Invoice accuracy (§123).** `GET /suppliers/invoice-accuracy`: per supplier, invoices considered, matched,
  clean / overridden / open variances, and accuracy % = clean over matched. A supplier with nothing to match gets
  `null`, not 0% (no data is not the same as always wrong). Cancelled invoices are excluded.
- **Frontend.** Purchase Invoices gains a Match column (Matched / Variance / Overridden, tooltip with the
  detail or the override reason and who), an Override match action with a reason dialog, and Post disabled while a
  variance is unresolved. Suppliers gains Procurement and Invoice accuracy columns, Hold / Blacklist (reason
  dialog) / Approve actions, and the reason as a tooltip.
- **Migration** `AddPurchasingControls` (six additive columns; existing suppliers default to Approved).
- **Verified for real.** Domain 1720/1720 (15 new); Application tests for the policy (pure), each gate through
  the real handlers, override rules incl. SoD/clean/unlinked/twice/posted/re-link, supplier holds across create /
  post / pay, the status command and its validator, and accuracy counting (30+ new); the existing GRNI tests now
  record a clean match, which is precisely the behaviour change. **Live against the running API:** Inventory
  computed `VarianceBoth` for a 10-unit receipt with 8 accepted invoiced at 200 vs 160; posting was refused
  (409), the creator's own override refused (403), a storekeeper without the permission refused (403), a second
  authorized user's override recorded and the invoice then posted Dr GRNI 200 / Cr Payable 200; a hold without a
  reason 400, with a reason it blocked a new invoice ("Supplier 'SUP-ACME' is OnHold: Under audit review"), and
  approving lifted it; accuracy read 66.7% (2 clean of 3). **In the browser** as a second authorized user:
  Match column and tags, the override dialog (Accept disabled until a reason is typed) turning a Variance row into
  Overridden with Post enabled, and Hold (reason required) / Approve on the Suppliers page.

**Not** part of this slice: approval limits and purchase limits (§122), budget validation when posting a
purchase invoice (Budget Control still only gates `PostJournalEntryCommand`; invoice posting builds its own entry
and bypasses it), automatic supplier debit notes from a supplier return (§185), duplicate supplier invoice
detection (§102, since built -- see "Duplicate Supplier Invoice" below), and any RFQ/quotation/PO screen on the Billing side (Inventory's).

## Vertical slice done end-to-end: Integrations -- Client Applications & API Keys (spec §99)

Step 19 covers §95-101 (API-first, webhooks, API keys, notifications). The key material and its lifecycle are
the part everything else depends on -- a webhook secret, an inbound key and an audit trail all share the same
"credential that lives in someone else's system" problem -- so it was built first, security-first.

- **Model.** `ClientApplication` (name, scopes, active flag) owns many `ApiKey`s; a key is `glk_<12 hex prefix>_<43
  chars base64url>`. Only `SHA-256(fullKey)` and the non-secret prefix are stored; the prefix finds the row, the hash
  is compared in constant time. The full key is returned exactly once, in the issue/rotate response, and appears in no
  log, no audit detail and no list. `IntegrationAuditEntry` is append-only. New `integration` schema; migration
  `AddIntegrationClientApplications`.
- **Scopes are permissions, filtered.** A scope is a permission code, and the key carries them as the same
  `permission` claims a person's token does, so every existing `IRequirePermission` check applies unchanged.
  `IntegrationScopes.IsGrantable` admits only `billing:*` and refuses anything ending `:approve :reverse :reopen
  :override-match :set-status :cancel`: an API key is a long-lived secret in third-party configuration and must not be
  able to approve its own journal entries, override a match variance, reverse a posting or reopen a period. The filter is
  applied when a scope is granted **and again when a key authenticates**, so a scope written straight into the
  database still cannot carry one.
- **Authentication.** A policy scheme picks `ApiKey` when an `X-Api-Key` header is present, JWT otherwise; a bad key
  never falls back to a valid token sent alongside it (401). The decision lives in `ApiKeyAuthenticator` (Application
  layer, so it is tested against a real database) and the ASP.NET handler only turns its result into claims. Failures
  answer one uniform 401 -- the reason (wrong secret, revoked, expired, application deactivated) goes to the audit
  trail, not to the caller. `LastUsedAt` is written at most once a minute per key so reads do not become writes.
- **Containment.** `ApiKeyContainmentMiddleware` returns 403 `Auth.ApiKeyOutOfScope` for a key-authenticated request
  to anything but `/api/v{n}/billing/...`, before any permission check, whatever scopes the key carries.
- **Rotation and revocation.** Rotate issues a replacement (fresh lifetime) and shortens the old key to the chosen
  grace window (0-168 h, default 24) via `ExpireNoLaterThan` -- which can only bring an expiry forward. Revoke needs a
  reason and records who/when; a second revoke is a 409. At most 5 live keys per application.
- **Admin UI.** Integrations page: create an application with a scope picker (only grantable scopes offered), issue /
  rotate / revoke keys, edit scopes, deactivate, and a recent-activity feed. A new key is shown once in a dialog that
  cannot be dismissed except by "I have copied it".
- **Verified for real.** Domain 19 new tests; Application 80 new tests (generator shape/round-trip over 2000 keys,
  scope rules, every command and validator, hash-only storage asserted against the audit text, the authenticator
  against a controllable clock: expiry exactly at the instant, grace window with both keys valid then one, revoked,
  deactivated, throttled failure audit, non-grantable scope dropped); API 17 containment cases. **Live against the
  running API** as admin: in-scope read 200; approve-journal-entry with a read-only key 403; integrations, inventory
  403; wrong secret / malformed / no key / bad key plus a valid JWT all 401; zero-grace rotation kills the old key at
  once; revoke without reason 400, with reason 204, again 409; the list contains neither `glk_` nor a hash;
  deactivating the application 401s its keys; failures appear in the audit. **In the browser** as `controller1`: created
  an application, issued a key (shown once, 90-day expiry), used it from the page -- the two granted scopes returned
  200, an ungranted Billing route and the integrations API 403 -- rotated it (both keys 200 during the grace window),
  revoked the old one (Revoke stays disabled until a reason is typed; the old key then 401, the new 200), edited scopes
  and saw each step in the activity feed, including the rejected revoked key with its source IP. Test applications were
  removed afterwards.

**Not** part of this slice: webhooks (§98) and the notification engine (§100-101) -- next; OAuth; per-key rate limits
and IP allow-lists; a hard delete of an application (deactivate + revoke is the supported path so the audit trail keeps
its subject).

## Vertical slice done end-to-end: Integrations -- Webhooks (spec §98)

With API keys settled, webhooks are the outbound half of §98: instead of an external system polling Billing, Billing tells it.

- **What is sent.** Five events, each named for the fact and versioned in the envelope (`schemaVersion` 1):
  `billing.sales-invoice.posted`, `billing.sales-invoice.paid`, `billing.customer-payment.received`,
  `billing.purchase-invoice.posted`, `billing.supplier-payment.made`. Billing entities had raised no domain events at all,
  so `SalesInvoice.MarkPosted`, the settling of an invoice's balance (by payment or credit note), `PurchaseInvoice.MarkPosted`
  and the two payments' `Create` now do, and `BillingDomainEventToOutboxHandlers` turns them into integration events the way
  Inventory's do. Payloads are identifiers, numbers and amounts only -- never a name or free text. The two payment events carry
  only the id and read the total after the save, because a payment's total is not final until its allocations are added
  (verified live: a $1.00 payment reported 1.0000, not the 0 it was created with).
- **Queued, not sent, in the transaction.** `WebhookFanOutHandler` writes one `WebhookDelivery` per interested subscription in
  the same transaction as the business change (unique on subscription + event id, so a re-published event cannot be sent twice).
  Posting an invoice never waits on a receiver. `WebhookDeliveryHostedService` polls every 10 s, so deliveries survive a restart.
- **Who may be told what.** A subscription belongs to a client application, and each event names the scope that guards its
  data (`billing:sales-invoices:read` and so on): a webhook is refused if the application could not have fetched the same data
  through the API, and at delivery time an application that is inactive or has lost the scope is skipped -- taking a scope
  away silences the matching webhooks at once.
- **Signing.** `X-Webhook-Signature: v1=HMAC-SHA256(secret, "{timestamp}.{body}")`, with `X-Webhook-Timestamp` (inside the
  signed text, so a receiver can refuse a replay) and `X-Webhook-Id` (the event id, stable across retries, for de-duplication).
  The secret is not stored: it is `HMAC(server key, subscription id, version)`, shown once at create/rotate, and rotating is
  incrementing the version. There is no grace window on rotation -- the receiver has to switch, which is the point when a secret
  is believed leaked. **Deployment note:** the server key is `Webhooks:SigningKey` (32+ characters). With none set the feature
  stays off -- creating a webhook says why, and the worker does nothing -- rather than signing with a default anyone could guess.
  It is set only in `appsettings.Development.json`; production must supply its own, and changing it invalidates every secret.
- **Retries.** Any 2xx is success. Anything else (a refusal, a timeout, an address that is not allowed) is recorded and retried
  after 1 min, 5 min, 30 min, 2 h, 6 h; after 6 attempts the delivery is parked as Failed and can be retried from the UI. A retry
  sends exactly the body the first attempt did. Delivery is at-least-once (a crash between the receiver answering and the result
  being saved resends), which is what `X-Webhook-Id` is for.
- **Server-side request forgery.** The server makes these calls from inside the network, so `WebhookUrlPolicy` refuses anything
  but an absolute `https://` URL to a public host (no credentials, no `localhost`, single-label or `.local/.internal` names,
  no loopback / private / link-local / cloud-metadata / carrier-NAT / documentation / multicast addresses, however written).
  That cannot be the only check -- a name that looks public can resolve to a private address -- so the sender validates the
  address it actually connects to, after resolution, and does not follow redirects. `Webhooks:AllowLocalTargets` (development
  only) lifts the URL and address rules so a receiver can run locally.
- **Admin UI.** A Webhooks page: pick an application, the events it may be told about (the rest are disabled with the missing
  scope named), add; send a test ping, see recent deliveries with status/tries/answer, retry a failed one, edit, rotate the secret
  (confirmation; shown once), switch off/on.
- **Migration** `AddIntegrationWebhooks` (two tables; nothing existing touched).
- **Verified for real.** Domain: 20 new tests (subscription rules, the exact backoff schedule and give-up point, requeue/abandon,
  the Billing events raised and -- as important -- not raised). Application: 118 new across the URL policy (boundaries of every
  blocked range, IPv6, mapped, decimal/hex forms), the signer, every command and query, fan-out (scope, inactive, duplicate) and
  the dispatcher (signature a receiver would recompute, retry with the same body and id, dead receiver parked at the sixth
  attempt, a throwing sender, switched-off webhook, no key). API: 9 tests of the real sender against a local server (private
  address refused before any connection, redirect not followed, timeout and refusal as failures, cancellation not swallowed).
  **Live:** against a local receiver, a real $1 sales invoice was created, posted and paid through the API and the receiver got
  `sales-invoice.posted`, `customer-payment.received` and `sales-invoice.paid`, each with a valid signature recomputed independently
  in Node; a receiver answering 500 was retried after ~70 s with the same event id and then delivered; after rotating the secret
  the next delivery verified with the new secret and not the old; creation was refused (400) for an event outside the
  application's scopes, an unknown event and a malformed URL; the list leaks no secret. **In the browser:** the scope-aware event
  picker, create (secret shown once -- and that exact secret verified a real delivery), send test, deliveries panel, edit,
  rotate with confirmation, switch off (Send test disabled). The test data (applications, deliveries, the invoice, payment and
  journal entries) was removed afterwards.
- **Fixed on the way.** The dispatcher first filtered due deliveries in SQL; the SQLite fixture cannot compare a
  `DateTimeOffset`, so it now decides which are due client-side, paged so a backlog waiting out a pause cannot hide due ones.

**Not** part of this slice: the notification engine (§100-101) -- next; events that need data Billing does not own (credit
exceeded, PO approved, stock low); per-subscription payload filtering; outbound rate limiting per receiver.
Delivery-history retention/cleanup was picked up later -- see "Webhook Delivery-History Cleanup" below.

## Vertical slice done end-to-end: Integrations -- Billing Alerts (spec §100, in-app channel)

The existing `INotificationService` is HR's: it addresses an *employee* and writes HR `Notification` rows, and a finance user is
not necessarily one. Rather than force Billing through it, the Billing side of the Notification Engine is a feed derived from
live data -- no new tables, nothing to acknowledge, nothing that can go stale.

- **What it reports** (`GET /billing/alerts`, `GetBillingAlertsQuery`): overdue sales invoices (past invoice date + the customer's
  terms, on what is still owed; High when the oldest is over 60 days), supplier payments due within 7 days or already overdue (High
  if any are late), cheques reaching their date within 7 days (Recorded/Deposited, so cleared ones drop out; High if past it),
  customers whose open receivable exceeds a non-zero credit limit (High, amount = the excess), journal entries waiting for approval,
  and inventory cost events that never reached the ledger (the Step 12 bridge's failures, High).
- **Access.** Each section is computed only if the caller holds the permission for the records behind it
  (`billing:sales-invoices:read`, `:purchase-invoices:read`, `:cheques:read`, `:journal-entries:approve`, `:inventory-posting:read`),
  so the feed cannot reveal what the screens behind it would refuse. Items list the eight most urgent; the count is complete.
- **UI.** An Alerts page (severity, count, money at stake, the most urgent items linked to their screen) and a badge on the new
  Alerts navigation item, refreshed at most once a minute.
- **Verified for real.** 12 new Application tests with the clock pinned (each rule and boundary, part-paid vs settled, no-limit
  customers, the 7-day window, undated and cleared cheques, ordering, the item cap against the full count, and the per-permission
  visibility). **Live:** as `admin` and `controller1` the feed reported 5 overdue invoices worth 2,330 -- which the existing AR aging
  report independently reports as its non-current total (2,330) -- 2 supplier invoices due, and 1 unposted inventory movement; as
  `storekeeper1` (no Billing permissions) it was empty. **In the browser** the page rendered the three alerts with links to the
  sales/purchase invoice screens and the navigation showed a badge of 8.

**Not** part of this slice: email / SMS / WhatsApp / push and templates (§101 -- they need provider credentials, which is a
decision for whoever owns the accounts); a "seen"/snooze state; alerts for budget exceeded, large discount, suspicious transaction
and payment failed, none of which has data behind it yet; pushing an alert out through the webhook channel.

## Vertical slice done end-to-end: Duplicate Supplier Invoice (§102)

A purchase invoice had only Billing's own number, so the same supplier invoice keyed twice looked like two different invoices and
would be paid twice.

- **What it does.** `PurchaseInvoice` now optionally carries the supplier's own invoice number (`SupplierInvoiceNumber`, as keyed) and a
  comparison key (`SupplierInvoiceKey`: letters and digits only, upper-cased), so `INV-0042`, `inv 0042` and `INV0042` are the same
  invoice. Creating a second live invoice for the same supplier with the same key is refused (409
  `PurchaseInvoice.DuplicateSupplierInvoice`, naming the invoice already recorded). A **cancelled or voided** invoice has been withdrawn,
  so its corrected replacement may reuse the number. Another supplier may use the same number.
- **Race-proof.** A filtered unique index on (supplier, key) where the status is not Cancelled/Voided stops two people entering the same
  invoice at once; the handler's check gives the friendly answer, the index is the backstop (tested by inserting past the handler).
- **Deliberately not done: a "same supplier, amount and date" heuristic.** It would wrongly block legitimate repeat purchases (and the
  existing flows that create several identical drafts), so detection applies to the supplier's number only. An invoice keyed with no
  supplier number is not protected -- the field is optional so no existing caller breaks, and the UI puts it in the create form with the rule
  stated. Making it mandatory is a separate decision.
- **Migration** `AddSupplierInvoiceNumber` (two nullable columns and the filtered index; existing rows untouched). **UI:** a "Supplier
  invoice no." field on the create form and a column in the list.
- **Verified for real.** 21 new Application test cases (normalisation incl. Arabic, each way of writing the same number refused, the message,
  other supplier / other number / no number, cancelled and voided replacement, posted and part-paid still blocking, the validator, the
  database index). **Live:** created an invoice with `DUPCHK-0042`, a second as `dupchk 0042` got 409 naming the first, after cancelling the
  first the replacement was accepted; test rows removed. The create form and the new column render in the browser.

**Not** part of this slice: a duplicate *payment* control and unusual-refund detection (also in §102), and blocking on supplier + amount + date.

## Vertical slice done end-to-end: Budget Control on Purchase Invoice Posting (§54)

Budget Control was a pipeline behavior on `PostJournalEntryCommand`, so it only ever saw entries someone posted by hand. A purchase
invoice builds and posts its own entry inside its handler, so invoices could push a budgeted expense account past its budget with nothing
objecting -- the rule existed but the largest source of expense postings walked around it.

- **Change.** The rule was extracted from the behavior into `BudgetControlCheck.FindFirstViolationAsync(dbContext, entry)` (the behavior now
  delegates to it, behavior unchanged), and `PostPurchaseInvoiceCommandHandler` calls it on the entry it has just built, before submitting or
  posting. The check reads only the entry's lines and posted history, so the unsaved entry is fine. A violation returns the same
  `JournalEntry.BudgetExceeded` error and leaves the invoice a Draft with no entry created (nothing had been saved).
- **Semantics unchanged:** only combinations that have a budget line are controlled; the budget is fiscal-year-to-date summed across every
  budget that has a line for the account; blocking only.
- **Verified for real.** 5 new Application tests through the real create/post handlers (unbudgeted account posts freely, within budget
  including exactly the budget, over by a cent refused whole with nothing booked, earlier posted spend counts, one account's budget does
  not block another) plus the existing 8 Budget Control tests still passing. **Live:** with a 10.00 September budget on 6100 (which
  already carried 4,000 of posted activity) 12.00 and 6.00 invoices were refused with 400 `JournalEntry.BudgetExceeded` naming the account,
  the projected 4012 and the budgeted 10; they stayed Draft and no journal entry existed for them. Test budget and drafts removed.
  (A first live attempt on account 5000 posted freely -- correctly: two other budgets already on that account summed to more than the
  spend -- and was redone on an account with no other budget.)

**Follow-up in the same area -- outgoing cheques.** `IssueOutgoingChequeCommandHandler` applies the same check (issuing a cheque is a decision
to spend; an over-budget one is refused and no cheque is issued). It was deliberately **not** applied to the other posting routes that
build their own entry -- a bank withdrawal, an accrual, petty cash replenishment, depreciation, prepaid recognition, the inventory
bridge -- because those record something that has already happened or is systematic: refusing to record a withdrawal would not stop the
spending, it would leave the books disagreeing with the bank. Tests pin both halves (a cheque over budget is refused and counts earlier
spend; a withdrawal and an accrual over budget are still recorded).

**Not** part of this slice: warn / require-approval modes (§54 lists them), a UI hint before the user tries to post, and a way to see
committed-but-unposted spend (draft invoices) against the budget.

## Vertical slice done end-to-end: Supplier Purchase Limit (§122)

§122 lists "Approval Limits" and "Purchase Limits". The second is the one with a clear meaning and a precedent in this codebase: a customer's
credit limit is enforced when a sales invoice posts. The supplier-side mirror is a cap on what the business will owe a supplier at once.

- **Rule.** `Supplier.PurchaseLimit` (null = none, and zero is refused -- remove the limit instead). `PostPurchaseInvoiceCommandHandler`
  refuses (400 `PurchaseInvoice.PurchaseLimitExceeded`, naming the supplier, what would be owed and the limit) an invoice that would take
  what is already owed -- the balance of Posted and PartiallyPaid invoices, net of payments and credits -- plus the invoice past the limit.
  Drafts, cancelled and voided invoices are not owed and do not count; paying down frees headroom; removing the limit lifts the block.
  A refused invoice stays a Draft with nothing booked.
- **Who sets it.** `PUT /suppliers/{id}/purchase-limit`, new permission `billing:suppliers:set-limit`, separate from editing the supplier
  and from `set-status` -- the person raising invoices should not be able to raise their own ceiling.
- **UI.** Suppliers gains an "Owed / limit" column (red when over, e.g. a limit lowered after the fact) and a Limit action with a dialog
  (blank removes it; non-positive is refused before it is sent). The supplier list now also returns `openPayables`.
- **Migration** `AddSupplierPurchaseLimit` (one nullable column).
- **Verified for real.** 9 new Application tests (no limit, exactly at / one cent over, part-paid counts by its balance and paying frees
  room, refused invoice stays Draft, per supplier, drafts/cancelled excluded, removal, the list's limit and owed, validator and not-found).
  **Live:** the storekeeper got 403, a zero limit 400; with the limit set to what was owed + 10 an 11.00 invoice was refused
  ("would bring what is owed to Acme Office Supplies to 5711, exceeding their purchase limit of 5710") and the list showed limit 5710 /
  open 5700. **Browser:** the new column and dialog (invalid value disables Save; saving 7,000 showed "5,700.00 / 7,000.00"). Test limit
  and draft removed.

**Not** part of this slice: **approval limits** -- a cap on what one *person* may approve. That needs a decision on where such limits live
(per user, per role in the Identity module, or a two-tier permission such as "may post invoices over X"), and it would be inventing an
authorization model across modules, so it is left for a decision rather than guessed. Also not built: per-invoice caps and a purchase-limit
line in the Alerts feed.

## Vertical slice done end-to-end: Notification Engine (spec §100-101)

The Alerts page shows what needs attention when someone opens it; the engine goes to the person. Everything about it that does not
need an outside account is real: who is told what, when, in which language, on which channel, and what is recorded when a channel
cannot deliver.

- **Who is told what.** `BillingAlertsBuilder` (the Alerts logic, now taking a permission test instead of the current user) is run for each
  active user who holds any alert permission -- once per distinct set of permissions -- so nobody is told about data they cannot open.
- **How often.** At most once a day per person per channel per alert (unique on person + channel + alert + day, the engine checks and the
  index stops a race). The inbox does not pile up: while an earlier in-app item about the same alert is unread, no new one is added.
- **Channels (§101).** In-app (on unless switched off) and email (through `IEmailService`; every other channel is off until asked for).
  SMS, WhatsApp and push are ports (`ISmsProvider`, `IWhatsAppProvider`, `IPushProvider`) whose default says "no provider is configured on
  this server" -- recorded as `NotConfigured` with that reason, not pretended as sent. A missing phone number is `NoAddress`; a provider
  that throws is `Failed` with only the exception type recorded (a provider's message may hold secrets). A real provider replaces the default
  in DI without touching the engine.
- **Wording.** Built-in templates, English and Arabic, with `{count}` and `{amount}` placeholders, short enough for a text message;
  each person picks their language. An alert type with no template falls back to its own words.
- **Own controls only.** `GET/PUT /billing/notifications/preferences`, the inbox `GET /billing/notifications`, `PUT .../{id}/read` and
  `read-all` -- all the caller's own (someone else's notification is a 404); `POST .../run` needs the new `billing:notifications:manage`.
- **Schedule.** A Hangfire recurring job `billing-notifications` at 06:00; a failed run is logged and retried the next day.
- **UI.** A Notifications page (inbox with mark read / all read, a language choice, and an alert x channel matrix with the provider-less
  channels disabled and labelled) and an unread badge on its navigation item. Migration `AddBillingNotifications` (three tables).
- **Verified for real.** 25 new Application tests (wording in both languages with no placeholder left, the sender for every channel and every
  failure, the engine: defaults, permission gating, deactivated and unrelated users, once-a-day, inbox not piling, chosen channels,
  language, own-data-only). **Live:** as admin the engine created 6 notifications for the 2 users who hold alert permissions and a second
  run created 0; the storekeeper (no Billing access) got none and a 403 on run; controller1 choosing Email + SMS in Arabic got an Arabic
  email row `Delivered` and an SMS row `NotConfigured` ("No SMS provider is configured on this server"); marking read works, another user's
  item is 404. **Browser:** inbox, language, the matrix (18 provider-less boxes disabled), and a save round-trip. Test data removed.
- **Caveat worth knowing.** Email "Delivered" means handed to the mail service. `SmtpEmailService` silently skips when no SMTP host is
  configured (it logs a warning), so with no mail server set up an email row still says Delivered; production needs the SMTP settings.

**Not** part of this slice: the SMS / WhatsApp / push providers themselves, admin-editable templates, per-alert thresholds, and quiet hours.

## Vertical slice done end-to-end: API Key Access Limits (spec §99)

A leaked key is only as dangerous as where it can be used from and how hard it can be hammered. Both are now limited per client
application, and both are checked before any request runs.

- **IP allow-list.** `ClientApplication.AllowedIpRanges`: single addresses or CIDR ranges, IPv4 or IPv6, stored in one canonical form
  (`203.0.113.77/24` becomes `203.0.113.0/24`, a lone address a /32 or /128, an IPv4-mapped IPv6 address its IPv4 form, duplicates dropped,
  sorted). Empty means from anywhere. `ApiKeyAuthenticator` refuses a valid key presented from outside the list -- audited as
  `AuthenticationFailed` "source address not allowed" with the source address (throttled like every other rejection), and answered with the
  same uniform 401, so a thief learns nothing. The key itself stays valid.
- **Rate limit.** `RateLimitPerMinute` per application (1-100000; null means the server default of 600), enforced by
  `ApiKeyRateLimitMiddleware` after authentication with a fixed one-minute window per **application**, so all its keys share it and
  rotating keys does not reset the count. Over the limit: 429 `Auth.ApiKeyRateLimited` with `Retry-After`. People signed in with a token are
  never touched. It is held in memory, so with several API instances each keeps its own window (the ceiling is the limit times the number
  of instances): a guard against a runaway client, not a billing quota.
- **Setting them.** `PUT /integrations/client-applications/{id}/access-limits` (same permission as editing an application; API keys cannot
  reach it); invalid ranges are refused before anything changes; the change is audited with before and after. The list returns both.
- **UI.** Each application shows "Calls from" and "Rate limit", with an Access limits dialog (one range per line, blank for none).
  Migration `AddClientApplicationAccessLimits` (two columns, existing applications unrestricted).
- **Verified for real.** Domain 47 new cases (canonical forms, malformed input, every prefix boundary, IPv6, mapped, mixed families, the
  entity's rules); Application 8 (allowed and refused addresses, the audit, lifting the limit, the limit reaching the request, the command
  and validator, the list); API 7 (window, reset, per-application counting, 500 concurrent callers never exceeding the limit, the middleware,
  people unaffected). **Live:** a key worked from anywhere; with the list set to 203.0.113.0/24 it got 401 from localhost and the audit
  recorded the source `::1`; with localhost allowed and 3 a minute, two more requests passed and the third got 429 with `Retry-After: 42`
  while the person's own token made six in a row untouched; an invalid range was 400. **Browser:** the dialog pre-filled, saved, and showed
  the normalised, sorted result. Test data removed.

**Not** part of this slice: a distributed limiter shared across instances, per-key (rather than per-application) limits, and burst allowances.

## Vertical slice done end-to-end: Depreciation Methods (spec §38)

The fixed-asset register only ever depreciated straight-line; §38 also lists Declining Balance, Double Declining Balance and Units of
Production. The enum had deliberately been left without them "rather than as values with no working calculation behind them" -- this
adds the calculation and then the values.

- **`DepreciationCalculator.Next`** -- a pure function of the asset and its history, used by the run, by the preview on the asset list,
  and by the tests, so they cannot disagree.
  - *Straight-line*: (cost - residual) / life, as before.
  - *Declining balance* (150%) and *Double declining balance* (200%): the book value (cost less depreciation so far and impairment)
    times factor / life-in-months -- 12,000 over 60 months at 200% charges 400 in month 1, i.e. 40% a year. The charge switches to straight-line
    over the remaining months once that is larger (standard practice), which is what makes the asset reach its residual value at the end of its
    life instead of tailing off forever.
  - *Units of production*: (cost - residual) x units used in the period / total expected units. Needs the period's units; refuses a run that
    would take cumulative units past the expected total.
  - Whatever the method, the charge is capped at what is left to depreciate after depreciation already run **and** impairment, so it can never
    take the asset below its residual value.
- **Model.** `FixedAsset.DepreciationMethod` (the value is chosen at registration) and `TotalExpectedUnits` (required for, and only allowed on,
  units-of-production); `DepreciationEntry.Units`. Migration `AddDepreciationMethods` (two nullable columns; existing assets stay straight-line).
- **Run and list.** `RunDepreciationCommand` takes `UnitsProduced` (ignored except for units-of-production). The asset list now shows each
  asset's method and what the **next run would charge** (blank "by use" for units-of-production).
- **Split and merge.** Parts of a declining-balance asset inherit its method; assets can only be merged when they share a method; a
  units-of-production asset can be neither split nor merged (each part would need its own share of the expected units).
- **UI.** A method selector (and the expected units when relevant) on the create form, Method and Next charge columns, and a "units used this
  period" dialog when running depreciation on a units-of-production asset.
- **Verified for real.** 19 new Application tests: exact first-month figures for each method, full depreciation by the end of life for both
  declining methods with a residual value (sum exactly cost - residual, never before or past it), the switch to straight-line, impairment
  interplay, units-of-production proportions and refusals, entity rules, and the handlers end to end (DDB 400 then 386.6667, list preview 373.7778
  after, units recorded, cap at the expected total, split and merge rules). The existing 50 fixed-asset, split and merge tests still pass. **Live:** a
  double-declining asset charged 400.00 and showed 386.67 as its next charge; a units-of-production asset with 1,000 expected units charged
  3,000.00 for 250 units; a run without units and one that would exceed the expected total were refused (400); registering units-of-production
  without an expected total was refused. **Browser:** the list columns, and the units dialog with its button disabled until a value is entered.
  Test data removed.

**Not** part of this slice: switching an existing asset's method, a custom declining factor, depreciation by days rather than whole months, and
half-year or mid-month conventions.

## Vertical slice done end-to-end: Budget Versions (spec §52)

A budget only ever existed as the `Original` -- there was no way to record a mid-year revision or keep a forecast alongside
the approved plan, and Budget Control had no notion that a revision should replace what it revises rather than add to it.

- **Three versions.** `Original` (created empty, built up with `AddBudgetLine`, then fixed), `Revised` (`Budget.CreateVersion`
  copies every line from its source as a starting point, since a revision is usually a change to a plan, not a rewrite of
  it) and `Forecast` (same, but never controls spending). A budget can only be the source of one *revision* -- revising
  something already revised is refused, naming the revision that already exists, so the year never forks into two live
  plans -- but any number of *forecasts*, since those are just estimates and never compete for authority. A forecast cannot
  itself be revised or forecast further.
- **An Original's lines are fixed once approved.** Change the plan by revising it: `SetBudgetLineAmount` and
  `RemoveBudgetLine` are refused on an Original (`Budget.LinesFixed`) and on a budget a revision has already replaced
  (`Budget.Superseded`, whichever version it is) -- editing history would silently change what a past revision was measured
  against. Only a `Revised` or `Forecast` budget's lines can be changed.
- **Only the current plan controls.** `BudgetVersioning.ControllingIds` is what `BudgetControlCheck` now sums: every budget
  except forecasts and whatever a revision has replaced. Revising a budget therefore does not double its effective limit --
  the revision's lines are what count from the moment it exists, and the original stops mattering for control (it stays as
  the record of what was first approved).
- **UI.** The Budgets list marks each row's role (a superseded original, what a revision or forecast was made from, whether
  it currently controls spending) and offers Revise / Forecast actions (Revise disabled once a budget has been superseded or
  is itself a forecast); a revision or forecast's lines gain inline amount editing and a Remove action.
- **Verified for real.** 38 Application tests (all existing Budget tests plus new ones): entity rules for versioning and line
  editability, which budgets control and which are superseded, a revision replacing -- not adding to -- the original's limit
  in a real Budget Control check, a forecast never controlling even at a lower amount, the one-revision rule, building on a
  forecast refused, editing an Original or a superseded budget refused through the real handlers, and the list's role flags.
  **Live:** created a 10-limit original, its line was refused for editing (409); created a revision with a 100 limit, after
  which editing the original was refused as superseded and a second revision of it was refused naming the first; a $1
  invoice against the same account was refused citing the revision's 100 limit specifically (not the original's 10, not
  merely "already over budget"). **In the browser:** Revise disabled on the superseded original but not on the revision,
  a Forecast created from the revision showing "from LIVE-VER-CHECK-REV1" and not controlling, and an inline amount edit
  on the revision (250) that reloaded correctly. Test data removed.

**Not** part of this slice: Latest Estimate and Scenario A/B (§52 lists them with no described difference from Forecast);
warning/require-approval Budget Control modes; a UI diff between a revision and what it replaced.

## Vertical slice done end-to-end: Duplicate Payment (spec §102)

After duplicate supplier invoices (§102), the next fraud control in the same list with a clear, unambiguous meaning was
Duplicate Payment -- recording the same real-world payment (a wire, a bank transfer, a cheque) twice, usually a data-entry
slip or a double-click.

- **What it does.** `CustomerPayment` and `SupplierPayment` can now carry a `PaymentReference` -- the bank/wire reference or
  cheque number the payment was recorded from, as keyed -- with the same normalised comparison key as the supplier-invoice
  check (`ExternalReferenceKey`, pulled out of `PurchaseInvoice` into `GreenLand.Domain.Common` so both share one rule
  instead of two copies of the same logic). The same reference recorded twice for the same customer or supplier is refused
  (409, naming the payment already recorded), however it is punctuated (`WIRE-0042`, `wire 0042`, `WIRE0042`). A cancelled
  payment has been undone, so its reference is free to reuse.
- **All four ways a payment is recorded, covered.** `RecordCustomerPayment`, `RecordCustomerAdvance`,
  `RecordSupplierPayment` and `RecordSupplierAdvance` all write the same two tables, so a reference used as a normal payment
  blocks reuse as an advance and vice versa -- they share one reference space per customer or supplier, not four separate ones.
- **Race-proof.** A filtered unique index on (customer or supplier, key) where the status is not Cancelled backs the check,
  the same pattern as the supplier-invoice rule.
- **UI.** A "Reference" field on both the payment and advance forms on Customer Payments and Supplier Payments, and a
  Reference column in each list.
- **Verified for real.** 19 new Application tests (the normaliser, every one of the four commands, cross-checked that an
  advance and a normal payment share one reference space, a cancelled payment freeing its reference, a different
  customer/supplier reusing the same reference, validators, the database index as a backstop). The existing 146
  customer/supplier-payment and purchase-invoice tests still pass unchanged. **Live:** a wire reference was accepted, a
  second use of it (differently punctuated) was refused naming the exact payment number, recording with no reference at all
  still worked, cancelling the first payment freed its reference for reuse, and the supplier side behaved identically with a
  bank transaction reference. Test payments and their journal entries were removed afterward, and the two invoices they
  had touched were restored to their exact prior `AmountPaid`/`Status` (0 / Posted), since deleting a payment record
  directly does not itself roll back the invoice run-state the way the real Cancel command does.

**Not** part of this slice: Unusual Refund, Unusual Discount, High-value Transaction, Repeated Cancellations and Backdated
Transaction (§102's other listed controls) -- each needs a threshold or a policy decision (what counts as "unusual" or
"high-value") that is a business call, not something to guess at; Suspicious Stock Adjustment is Inventory's, not Billing's.

## Vertical slice done end-to-end: Webhook Delivery-History Cleanup (spec §98)

The webhooks slice above shipped with this explicitly deferred: "delivery-history retention/cleanup (deliveries
accumulate)". `WebhookDelivery` rows are never pruned by anything else, so a busy subscription's history grows without
bound; this closes that gap.

- **What it does.** `WebhookDeliveryCleaner` removes a delivery once it is old enough that nobody would still be
  looking at it: 30 days after `DeliveredAt` for a `Delivered` record (kept only as proof it was sent), 90 days after
  `LastAttemptAt` for a `Failed` one (kept longer, since that is exactly the case someone comes back to investigate or
  retry). A `Pending` delivery -- still waiting for its next retry -- is never touched, however old, since the
  dispatcher itself owns that lifecycle.
  - Runs daily via Hangfire (`webhook-delivery-cleanup`, `Cron.Daily(7)`), following the same job-wrapper pattern as
    the billing-notifications job: a failed run is logged and never takes the scheduler down, so the next daily run
    tries again.
  - Also reachable on demand: `POST /api/v1/integrations/webhooks/deliveries/prune` (`integrations:webhooks:write`),
    for someone who does not want to wait for the next scheduled run.
  - Batched (500 rows at a time) so a large backlog does not hold one long-running query or transaction; safe to run
    back-to-back (idempotent -- a second run immediately after finds nothing due).
  - Like everything else in this codebase, "removed" is the global soft-delete convention (`IsDeleted` +
    interceptor): the row stops appearing in any normal query but the audit trail underneath is not physically erased.
    This bounds *query* cost, not disk usage -- consistent with how the rest of the system treats deletion.
- **No migration.** No new columns or tables -- pure Application/Presentation-layer code reading and soft-deleting the
  existing `WebhookDelivery` rows. Confirmed with `dotnet ef migrations has-pending-model-changes` after the change:
  "No changes have been made to the model since the last migration."
- **Verified for real.** 7 new Application tests (retention-window boundary for both statuses, Pending never removed
  however old, no-op when nothing is due, the soft-delete proof via `IgnoreQueryFilters()`, batching across 30 records,
  and that a second run right after the first deletes nothing). The existing 174 integration/webhook/API-key tests
  still pass unchanged. **Live:** a test client application and webhook subscription were created through the real
  API, then four `WebhookDelivery` rows were seeded directly in Postgres spanning every case -- a `Delivered` row 40
  days old, a `Failed` row 100 days old, a `Delivered` row 5 days old, and a `Pending` row 10 years old. Calling
  `POST .../deliveries/prune` reported `{"deleted":2}`, and the deliveries list afterward showed exactly the 5-day-old
  `Delivered` row and the `Pending` row remaining -- the two due ones gone. A direct query confirmed the two pruned
  rows are `IsDeleted = true` rather than physically removed, matching the documented convention. The seeded
  subscription, client application and all four delivery rows (soft-deleted or not) were then deleted for real, since
  they were test fixtures with nothing else referencing them.

**Not** part of this slice: per-subscription retention overrides; archiving a pruned delivery elsewhere before it ages
out of the soft-delete window (nothing currently reads soft-deleted rows, so there is nowhere to archive to yet).

## Vertical slice done end-to-end: The remaining Financial Dimensions (spec §7)

Step 6 shipped with only Cost Center and Profit Center built; the other ten dimensions spec §7 lists were
explicitly deferred. This closes that gap completely.

- **Ten new reference tables, one design decision.** Two designs were considered: one dedicated entity per
  dimension (matching Cost/Profit Center exactly -- ten tables, ten CRUD verticals, ten admin pages) versus
  one generic `FinancialDimensionValue` table with a `Type` discriminator and a join table (far fewer files,
  but a different shape from the two dimensions already shipped). Went with the dedicated-entity design to
  match the established precedent exactly, at the cost of more files: `Company`, `Branch`, `Department`,
  `Project`, `BusinessUnit`, `Employee` (Billing's own, distinct from HR's the same way `CostCenter` is kept
  separate from HR's own -- see that entity's doc comment), `SalesChannel`, `Region`, `Contract`,
  `CustomDimension` (the spec's own catch-all slot). Each is flat (Code/Name/IsActive, no parent) since only
  Cost Center is described as hierarchical; each gets its own `Create`/`SetActive`/`List` CQRS trio, controller,
  and permission pair (`billing:<dimension>:read`/`write`), identical in shape to Cost/Profit Center's own.
- **`JournalEntryLine`** gained ten more nullable FK columns (`CompanyId`, `BranchId`, ... `CustomDimensionId`),
  all optional so every existing line/caller keeps working unchanged. `JournalEntryBuilder` validates each the
  same existence-only way Cost/Profit Center already were (one query per dimension actually referenced, not
  ten unconditional ones), and `GetJournalEntryByIdQueryHandler`/`JournalEntryDto` resolve and return each
  one's code the same lookup-by-id way Cost/Profit Center's own codes are resolved.
- **Naming collisions, resolved the established way.** `Employee` collides with HR's own `Employee` type and
  `Employee`s `DbSet` name; fixed by fully-qualifying HR's reference in `IApplicationDbContext`/
  `ApplicationDbContext` (two lines) and aliasing Billing's own to `BillingEmployee` everywhere it's used,
  the exact pattern `BillingCostCenters`/`BillingSuppliers` already established for the same kind of collision.
  The route and permission are `dimension-employees`/`billing:dimension-employees:*` to avoid reading as HR's
  own employee endpoints.
- **Migration** `AddRemainingFinancialDimensions` (ten `CREATE TABLE`s, ten new nullable FK columns + indexes
  on `JournalEntryLines`; nothing existing altered).
- **Verified for real.** 30 new domain tests (three per dimension: starts active, deactivate/reactivate
  toggles, empty name rejected) and 20 new Application tests (two per dimension: create succeeds, duplicate
  code conflicts) -- all ten dimensions' own code paths individually covered. `JournalEntryBuilder`'s shared
  validation/carry-through mechanism itself is covered by two new representative tests using Company (an
  invalid-id rejection and a valid-id-carried-onto-the-line case) rather than duplicating that same test ten
  times for a code path that is mechanically identical per dimension. Full Application suite: 2630/2640 (the
  one pre-existing EMR failure already flagged separately, plus nine Inventory tests that failed only inside
  the full 2640-test parallel run and passed cleanly -- 53/53 -- when re-run together in isolation, so treated
  as this run's own resource contention rather than a regression: nothing in this slice touches Inventory
  code, and the DbContext/permission-seeder changes it does touch are purely additive). No conflict with the
  already-committed webhook-cleanup or Excel-import work earlier in this session. **Live:** created a real
  value through all ten new endpoints, then a journal entry with one line tagging all ten at once -- the read
  back showed every one of the ten codes resolved correctly, the untagged second line showed all ten as null,
  and posting a line with a nonexistent region id was refused with `JournalEntry.InvalidRegion` before
  anything was written. All test fixtures (the journal entry, its lines, and all ten seeded dimension values)
  were deleted afterward.

**Not** part of this slice: hierarchy for any of the new ten (only Cost Center is hierarchical per spec);
wiring these into Budget scoping, Fixed Asset assignment, or report drill-down beyond the Journal Entry level
itself -- Budget's own Department/Branch/Project scopes (spec §51, Step 16) are the next natural consumer now
that the dimensions they need finally exist.

## Vertical slice done end-to-end: Budget Department/Branch/Project Scopes (spec §51)

The remaining piece of spec §51's scope list, unblocked the moment the Financial Dimensions slice above
landed. `BudgetLine` now carries the same optional Department/Branch/Project ids `JournalEntryLine` does, and
every consumer that already grouped by `(AccountId, CostCenterId)` -- `GetBudgetVsActualQueryHandler` and
`BudgetControlCheck` -- now groups by all five (`AccountId, CostCenterId, DepartmentId, BranchId, ProjectId`)
instead, so a department-scoped line, a branch-scoped line and an unscoped line for the same account and
period are tracked, reported and controlled completely independently.

- **A real bug caught by a real test, not shipped.** The existing filtered-unique-index pair on `BudgetLines`
  (one for `CostCenterId IS NULL`, one for `IS NOT NULL`) only ever discriminated on Cost Center. The moment a
  second optional scope existed, two legitimate lines sharing no Cost Center but different Departments
  collided on that index and failed to save -- caught immediately by the first new test written, before this
  ever reached the API. Fixed by dropping both filtered indexes: correctly extending them to all four optional
  scopes would need one filtered index per null/not-null combination (2⁴ = 16) for a genuine NULL-safe
  guarantee, disproportionate for a low-concurrency admin action. `AddBudgetLineCommandHandler`'s own
  duplicate check (equality across all four scope ids, not just Cost Center) is the real guarantee now, backed
  by a plain (non-unique) index for lookups.
- **A second real bug caught live, not by a unit test.** `BudgetsController.AddLine`'s own request DTO never
  had Department/Branch/Project fields at all -- every test used the command/handler directly, so nothing
  caught that the HTTP layer would silently drop them. Live curl testing against the real running API is what
  surfaced it: a "department-scoped" line came back as an exact duplicate of the unscoped one, because the
  department id never left the controller. Fixed by adding the three fields to `AddBudgetLineRequest` and
  threading them through to the command.
- **Frontend.** Minimal `Department`/`Branch`/`Project` Angular services (list/create/setActive, matching
  `CostCenterService`'s own shape) were added purely to power three new optional dropdowns and three new
  table columns on the existing Add Budget Line form, Budget Lines table and Budget vs Actual table --
  dedicated admin list/create pages for these three (and the other seven from the Financial Dimensions slice)
  are not part of this slice; they're reachable via the API today and a natural follow-up.
- **Verified for real.** 2 new representative tests (one in `BudgetLifecycleTests` proving a Department-scoped
  line and an unscoped line for the same account/period coexist and report their own budgeted/actual amounts
  separately; one in `BudgetControlBehaviorTests` proving a Department-scoped budget only controls entries
  tagged with that same department, not unscoped activity on the same account) -- Branch and Project follow
  the identical grouping-key mechanism, so this is coverage of the mechanism itself, not three repeats of the
  same scenario. Full Application suite 2641/2642 (the one pre-existing EMR failure, unrelated and already
  flagged, unchanged). Migration `AddBudgetLineDimensionScopes` (three new nullable FK columns, the two
  flawed filtered indexes dropped, one plain index added). `nx run his-billing:build:production` clean.
  **Live end-to-end** against the running API and real Postgres: created a real Department, a budget with an
  unscoped line (1000) and a Department-scoped line (2000) for the same account and period, then posted two
  real journal entries -- one unscoped, one tagged with that Department. Budget Control evaluated each key
  independently: the unscoped posting was refused (its own key's cumulative activity, pre-existing plus new,
  exceeded 1000) while the Department-scoped posting succeeded (its own key had room within 2000) --
  definitive proof the two scopes are tracked, not conflated. Budget vs Actual then reported both lines
  separately with the exact right actual amounts. **In the browser:** logged in, opened the existing live
  budget, and confirmed the new Department/Branch/Project dropdowns and table columns render on the Add
  Budget Line form, the Budget Lines table and the Budget vs Actual table. The posted entry was reversed and
  the unposted one deleted directly (its own state machine refuses `Cancel` once `Approved`, a pre-existing
  rule this slice didn't touch), then the budget, its lines and the test Department were removed.

**Not** part of this slice: dedicated admin management UI for any of the eleven non-Cost-Center dimensions
(reachable via the API only); a DB-level uniqueness guarantee spanning all four optional scopes (documented
trade-off above, application-layer enforced instead); wiring these three dimensions into Fixed Asset
assignment or the Financial Statement reports.

## Vertical slice done end-to-end: Accounting Rules Engine (spec §83)

The spec's own literal example: "Event: SalesInvoicePosted / Debit: Customer Receivable Account / Credit:
Sales Revenue Account" -- admin-configured data instead of a command handler hardcoding which accounts a
business event posts to. Every existing caller (this session's own tests, the UI) already passed explicit
accounts on every invoice; this makes that optional rather than replacing it.

- **`PostingRule`** maps one of a fixed catalog of events (`SalesInvoicePosted`, `PurchaseInvoicePosted` --
  a closed set a handler looks up by exact string, not free text an admin types in, the same reasoning
  `WebhookEventTypes` already follows) to a Debit/Credit/Tax account, named generically rather than
  "Receivable"/"Revenue" so the same shape serves every event (for `PurchaseInvoicePosted` the debit side is
  the expense account, the credit side is payable). One row per event exists for the life of the system,
  edited in place (`UpdatePostingRuleCommand`) rather than superseded by a new row the way this session's
  other reference data revises -- a config value, not a history.
- **`PostingRuleResolver`**, shared by both wired commands: if the caller already supplied both an account,
  the rule is never even queried; otherwise it fills in whichever side (or both) is missing from the active
  rule for that event. Neither `CreateSalesInvoiceCommand` nor `CreatePurchaseInvoiceCommand`'s own account
  parameters changed meaning -- they are simply optional now, and an explicit value always wins over the
  rule, so nothing that already worked changed behavior.
- **A lesson applied from the slice above.** `AddBudgetLineCommand`'s controller silently dropped its new
  fields because they lived on an intermediate request DTO the controller had to remember to forward. Sales
  and Purchase Invoice's controllers bind `CreateSalesInvoiceCommand`/`CreatePurchaseInvoiceCommand` directly
  from the request body with no such DTO in between, so there was no second place to forget to wire the new
  optional parameters through -- confirmed live rather than assumed.
- **Admin UI.** A Posting Rules page: pick an unconfigured event, set its Debit/Credit/Tax accounts, edit an
  existing mapping in place, activate/deactivate. The Sales/Purchase Invoice creation forms' own account
  pickers are now optional (placeholder "(use posting rule)"), clearable, with no other change to either page.
- **Verified for real.** 7 new domain tests (`PostingRule`'s own validation, `SetAccounts` editing in place),
  7 new Application tests (create/duplicate-event conflict/inactive-account rejection/update/activate/list
  event catalog), and 5 new tests across the two invoice handlers (resolves from a configured rule, fails
  clearly with none configured, an explicit override still wins over a configured rule) -- Purchase Invoice's
  own two tests are the second-event proof that the mechanism generalizes, not a repeat of Sales Invoice's
  scenarios. Full Application suite 2653/2654 (the one pre-existing EMR failure, unchanged). Migration
  `AddPostingRules` (one new table; nothing existing altered). `nx run his-billing:build:production` clean.
  **Live end-to-end** against the running API and real Postgres: creating a sales invoice with no accounts
  specified and no rule configured was refused with `PostingRule.NoAccountConfigured`; configuring a
  `SalesInvoicePosted` rule and retrying the identical request succeeded, with the created invoice's own
  receivable/revenue accounts confirmed to be exactly the rule's; an explicit override with different
  accounts still worked unchanged; deactivating the rule reverted to requiring explicit accounts again;
  updating the rule's mapping and re-listing confirmed the edit landed on the same row, not a new one; the
  identical resolve-then-post-then-verify sequence was repeated for `PurchaseInvoicePosted` as the second-event
  proof. **In the browser:** the Posting Rules page listed both live-created rules with resolved account
  codes, and the Sales Invoice page's account fields showed the new "(use posting rule)" placeholder. All
  test invoices (still Draft, so no GL side effect) and both posting rules were removed afterward.

**Not** part of this slice: spec §84 Posting Profiles (mapping by Customer Group/Item Category/Tax Code/
Payment Method, so the same event resolves to different accounts depending on the transaction -- a real
further step once a concrete need for per-transaction account variation shows up); wiring the remaining
auto-posting commands (customer/supplier payments, deposits/withdrawals, cheques, depreciation, tax
transactions, ...) into the same engine, each a mechanical repeat of this same pattern.

## Vertical slice done end-to-end: Asset Categories and Asset Classes (spec §36)

The last named gap in spec §36's own Fixed Asset field list: "Asset Categories. Asset Classes." -- read as a
two-level classification (a category like "IT Equipment", a class within it like "Laptops"), since the spec
lists them as two separate items with no further elaboration.

- **`AssetCategory`** (flat, matching `ProfitCenter`'s own pattern) and **`AssetClass`** (always belongs to
  exactly one category, unlike `CostCenter`'s optional parent) -- each with the same Create/SetActive/List
  CQRS trio and permission pair every other reference dimension this session added already has.
- **Set at registration, not after the fact.** Unlike `CostCenterId` (only ever assigned later via
  `TransferFixedAsset`, since where an asset currently sits can change), a category is intrinsic to what the
  asset is, so both are optional `FixedAsset.Create` parameters. Specifying a class alone is enough --
  `CreateFixedAssetCommandHandler` fills in its own category automatically; specifying both requires them to
  actually agree, refused with `FixedAsset.CategoryClassMismatch` otherwise.
- **Verified for real.** 7 new domain tests, 7 new Application tests (create/duplicate-code conflict/
  inactive-category rejection for both entities), and 3 new `FixedAsset` creation tests (category+class both
  carried, class-alone implies its category, mismatched category+class refused). Full Application suite
  2662/2663 (the one pre-existing EMR failure, unchanged). Migration `AddAssetCategoriesAndClasses` (two new
  tables, two new nullable FK columns + indexes on `FixedAssets`). `nx run his-billing:build:production`
  clean. **Live end-to-end** against the running API and real Postgres: created a category and a class under
  it, registered a real asset by class alone and confirmed its category was filled in automatically on read,
  then confirmed a mismatched category+class combination was refused before anything was written. **In the
  browser:** the Fixed Asset creation form showed the new Asset Category/Asset Class dropdowns (the second
  filtered to the first's own classes). The test asset (registration only, no depreciation run, so no GL
  side effect) and both reference values were removed afterward.

**Not** part of this slice: propagating category/class to the assets `SplitFixedAsset`/`MergeFixedAssets`
create (both currently leave them unset on the new asset); dedicated admin management pages for either
entity (reachable via the API only, matching this session's other supporting-dimension slices).

## Vertical slices synced from a parallel session (2026-09-24 to 2026-09-26)

The user ran a separate session on another device across these three days, working from its own
fresh code audit against the 237-section spec rather than continuing this file (that audit ended up
at the repo root as `progress.md`, superseded by this sync -- kept for now as raw source material, not
deleted). This section reconciles that work into the canonical tracker: each entry below is drawn from
the actual commit and its message, not independently re-verified live by this session the way this
file's other entries are (no "Verified for real" claim is made here beyond what each commit's own
message documents). 17 commits, `1183047b..908c2ba7`.

### Multi-line Sales/Purchase Invoices with per-line tax (spec §14, §16, §39)

Both invoices were single-amount placeholders -- the single biggest gap this file had flagged
repeatedly. `SalesInvoiceLine`/`PurchaseInvoiceLine` now carry an Inventory item or service
description, quantity, price, a fixed/percentage discount, their own revenue/expense account, and a
tax code or tax group. The header's `Amount` stays the stored grand total (so payments, credit/debit
notes, aging, and credit/purchase-limit checks keep reading the same column unchanged), but posting
now builds one balanced entry grouped by account (Dr AR / Cr Revenue per account / Cr Output Tax,
mirrored for AP) plus a `TaxTransaction` per taxed line and tax code -- the Tax Engine finally has
real per-line data to report on. `TaxTransaction` now stores its own tax account (tax accounts come
from the posting rule's `TaxAccountId`, configured but never read before); tax summary and
reconciliation skip reversed entries so a voided invoice drops out of both. Posting re-checks the
line's tax against current configuration and refuses if a tax group changed since drafting. GRNI
linking repoints every line, and the three-way match now compares the net (pre-tax) total. Migration
`AddSalesPurchaseInvoiceLines` backfills every existing invoice as one untaxed line.

### Discount Engine (spec §42-43)

`DiscountRuleSet` (bilingual, soft-deactivating, append-only, mirroring the `TaxGroup`/`TaxGroupMember`
pattern) bundles ordered `DiscountRule`s, scoped by customer / customer group (`CustomerGroup`, added
alongside) / supplier / contract, each fixed or percentage, staged Line/Item/Invoice, scoped to an
item or category, with quantity/invoice-amount tiers (the same resolution `PriceListLine` tiers
already use). `DiscountKind` enforces meaning for all 15 spec-listed kinds (e.g. a coupon can't be
automatic). `DiscountCalculationPolicy` (one per direction, the `PostingRule` shape) holds §43's
calculation order as configuration plus a tax-before/after-discount switch, defaulting to the spec's
own example order. `InvoicePricing` prices a whole invoice at once (the invoice-level discount is
shared across lines); `InvoicePricingResolver` resolves discount and tax together and re-prices at
posting, refusing a draft whose pricing changed since it was quoted. Migration `AddDiscountEngine`
backfills every existing line's discount as its manual Line-stage discount.

### Order-to-Cash: Quotations, Sales Orders, Reservation, Delivery Notes (spec §16, §126, §187)

The sell-side mirror of Inventory's existing Requisition→PO→GRN pipeline. `Quotation`
(Draft/Sent/Accepted/Rejected/Expired, numbered revisions, an old one Superseded, Accepted→Converted
into a Sales Order with no re-keying) → `SalesOrder` (Draft→Submitted→(PendingApproval)→Confirmed,
then Reserved/PartiallyDelivered/Delivered/Invoiced derived from per-line quantities so the header
can never disagree with its lines; approval optionally routed through the same generic Workflow
engine purchase orders already use) → reservation via Inventory's own hard `StockReservation` (a new
`SalesOrder` type, per lot/location bucket, FEFO) → `DeliveryNote` (partial or full, issuing from the
line's own reservation first, then Available stock). "Invoice from Delivery"/"Direct Invoice" (for
services) draft a `SalesInvoice` through the normal drafting path, carrying the order's price/
discount/tax/account choices over (fixed discounts prorated to the part billed), re-priced by the
same Discount Engine, and refused if today's rules would price a line differently unless explicitly
accepted; cancelling/voiding the invoice hands quantities back to the order and delivery. Quotation,
order, and invoice lines share one `PricedSalesLine` base. Migration `AddSalesOrderToCash` is purely
additive (six new tables plus three nullable source-link columns on sales invoices/lines).

### Landed Cost allocation against goods receipts (spec §131-132)

`LandedCostAllocation` (Draft→Posted/Cancelled) spreads a shipment's inventory-cost charges
(shipping/customs/insurance/handling) over its received lines by quantity, weight, value, volume, or
a custom factor, rounded to 4dp with the remainder on the largest line so shares always sum back to
the charge exactly. Posting raises the receipt line's landed unit cost (the supplier's own `UnitCost`
stays intact, so the three-way match is unaffected), the batch's FIFO `InventoryCostLayer`, and the
running average, so later issues carry the landed price -- the share belonging to units already
issued goes to Consumption Expense instead of stock. Charges are credited to GRNI (goods-supplier
charges, cleared by their linked purchase invoice) or a new `LandedCostPosted` posting rule's accrual
(third-party charges) -- never AP directly, so the AP subledger stays exactly the set of posted
purchase invoices. A receipt carrying landed cost can no longer be voided (a void takes stock out at
the supplier price alone and would strand the capitalized part). Maker-checker permissions
`billing:landed-costs:read/write/post`; page `/landed-costs` (receipt picker, charge editor, per-line
cost-impact preview).

### Credit Management Engine (spec §13, §124-125)

Exposure = outstanding invoice balances + un-invoiced value of confirmed sales orders (overdue shown
as the part of outstanding past its terms), checked at sales order submission *and* confirmation
(both re-checked against exposure without the document itself, so re-checks never double-count) and
at invoice posting -- closing the gap where an order could be confirmed for a customer already over
their limit before anyone noticed. What a breach does is configuration: a system-wide
`CreditControlPolicy` with a per-customer override (Warn / Block / Require Approval; no row = Block,
matching the prior hardcoded behavior). Require Approval routes a `CreditLimitApproval` through the
generic Workflow engine (`billing-credit-limit-approval`, refused outright if unpublished, the same
seam Sales Order approval uses); `billing:credit:override` lets a document through on the spot and
records who did it. Customers page shows exposure and edits limit/action; order/invoice pages offer
override or approval request on a breach.

### Rounding Engine (spec §94)

`RoundingPolicy` (one admin-edited row, the `PostingRule`/`DiscountCalculationPolicy` shape) names a
rule (decimals + method: half-even, half-away-from-zero, truncate, always-up) per figure kind:
pricing (qty × unit price), line discounts, invoice discounts and their share-out, tax components,
recorded exchange rates, and the method for converting into a currency at its own precision. Read by
the Discount Engine, invoice tax resolver, `TaxTransaction`, the manual tax leg, `JournalEntryBuilder`,
currency revaluation, and exchange-rate entry -- replacing the previously scattered `Math.Round` calls
each of those made independently (4dp half-even in pricing/tax, half-away-from-zero elsewhere). No
row = `RoundingRules.Default`, reproducing every prior figure exactly. Page `/rounding-rules`.

### Sensitive Financial Permissions + Export Gating (spec §59-61, §199)

Audited what already existed as separately-grantable sensitive permissions (Change Exchange Rate,
Reopen Fiscal Period/Year, inventory valuation view, Adjust Inventory Cost) and added the five §61
explicitly calls for: `billing:cost:view`, `billing:margin:view`, `billing:net-profit:view`,
`billing:bank-balance:view`, and `billing:reports:export` (§199). A query holding one of these figures
returns it as `null` to a caller without the grant (income statement's net income; cash forecast's
cash position, bank positions, and projection; the dashboard) rather than refusing the whole report.
The CSV export filter now covers billing lists/reports, refuses any billing export without
`billing:reports:export` (audited as `billing.export`), and AR/AP aging plus trial balance gained an
Export CSV button for holders.

### Recurring Journals and Journal Templates (spec §82, §164, §176-177)

`RecurringJournalTemplate` is a balanced set of lines (account + dimensions). Without a frequency it's
a plain on-demand template (§176, "Draft Entry" button); with one (Daily/Weekly/Monthly/Quarterly/
Yearly/every N days, a start date, an optional end date or occurrence count) it's a real recurring
journal, generated by a nightly Hangfire job (`billing-recurring-journals`, 02:00) that catches up
every occurrence due after downtime -- monthly steps count from the start date so a schedule starting
on the 31st lands on each month end rather than drifting. Generation is idempotent (§164): each
occurrence saves its entry, a `RecurringJournalRun`, and the template's own advance together in one
transaction, and the run's unique (template, occurrence) index makes a retried or overlapping run
fail to double-post rather than actually double-post. An occurrence that can't generate (period
closed, account deactivated) stops that template rather than silently skipping forward. Entries draft
for normal maker-checker review unless the template auto-posts, and go through the same
`JournalEntryBuilder` as hand-keyed ones. Page `/recurring-journals` with a "Generate Due Now" action.

### CEO/CFO Financial Dashboard (spec §74-77, §201-203)

`/dashboard` is read-only (§151-152: one query aggregating the posted ledger and open invoice
subledgers, no new read model of its own, so it can never disagree with the statements it links to).
Year-to-date (as of a chosen date) Revenue/Expenses/Cost of Sales/Gross Profit/Net Profit/
Receivables/Payables/Cash tiles; 12-month revenue/expense/gross/net/net-cash-flow trend charts; top 5
customers/suppliers; AR/AP aging (the aging reports' own handlers, not reimplemented); budget vs
actual for the fiscal year's latest budget; current/quick ratio, working capital, gross/net margin %,
DSO, DPO, overdue AR/AP % (§201-202). Every tile/ratio/row links to the report it's drawn from (§75).
Cost of sales = the accounts Inventory's own posting map costs consumption to; current assets/
liabilities = cash + receivables + inventory / payables + GRNI, since the chart of accounts has no
current/non-current split. Cost/margin/net-profit/cash figures are `null` for viewers without the §61
grants. New `billing:dashboard:read`.

### Credit/Debit Notes reverse tax proportionally; zero-rated tax is reportable (spec §10-11, §39-41, §81, §184-185)

A credit or debit note used to reduce the invoice balance against a single revenue/expense account
and leave the output/input tax untouched, overstating the tax return whenever a customer or supplier
was credited. A note now takes back its own share (amount ÷ invoice total) of every revenue/expense
account *and* every tax transaction the invoice recorded, posting the tax leg to the original tax
account and recording negative `TaxTransaction`s that point at what they reverse -- each reversal
capped at what's still open, so a run of partial notes always nets to zero regardless of rounding.
Cancelling a note reverses its entry, which already drops its tax transactions out of summary/
reconciliation. Separately, a zero-rated line now records a `TaxTransaction` with the taxable amount
and zero tax (previously unrepresentable -- the entity only ever held positive tax, so zero-rated
sales were invisible to reporting), and `TaxTransaction` now remembers which invoice line it was
charged on (backfilled from its own description for existing rows), so a return can reverse a
specific line's own tax rather than guessing.

**Not covered by any of the above** (per the parallel session's own audit, `progress.md`, unchanged by
this sync): multi-currency invoices (now the single largest remaining document-side gap -- GL-level
multi-currency already exists via `Currency`/`ExchangeRate`/`CurrencyRevaluationEntry`, but
`SalesInvoice`/`PurchaseInvoice` themselves are base-currency only); multi-tenancy/SaaS isolation
(§141-142, not started at all -- flagged there as a decision to make *now*, not a feature to schedule
later, since retrofitting a `Tenant` layer above `Company` after 80+ entities already reference
`CompanyId` directly is exactly the "rewrite the financial core" scenario §230 warns against);
Intercompany/Consolidation (§49-50, not started, lower severity per the spec's own wording); RBAC
data-scope permissions (§60, by branch/department/project); a discount-approval workflow for large
manual discounts; a separate discount/rounding-difference GL contra-revenue account (discounts post
net); Sales Returns; §124-125's minimum-price/maximum-discount/minimum-margin sales controls; landed
cost / GRNI reversal.

## Session log

### 2026-08-25
- Read the full 237-section spec (both copies confirmed byte-identical) and inventoried the
  existing codebase (agent-assisted) to establish the baseline above.
- Created this tracker.
- Per §229/Final Instruction ("don't start with UI, start with Domain"), began Step 1: built the
  Financial Core domain entities listed above under `backend/src/Core/GreenLand.Domain/Entities/Billing/`,
  with unit tests under `backend/tests/GreenLand.Domain.Tests/Entities/Billing/`.
- Verified: `dotnet build` clean on `GreenLand.Domain`, `GreenLand.Domain.Tests`, and
  `GreenLand.Application`; `dotnet test` on `GreenLand.Domain.Tests` — 305/305 passing (30 new).
- Opened [PR #13](https://github.com/AbdelrhmanFrehat/HIS/pull/13) with that domain-model slice.
- Continued same-day: took the `Account` entity all the way through EF configuration, migration,
  application layer, API, and a real frontend screen (see "Vertical slice" above), so there's
  something real to see in the running app instead of only backend code.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 480/480, Application 391/391 —
  both suites grew from upstream `main` merging in during PR prep, not from this slice alone);
  `nx run his-billing:build:development` clean; migration applied and `billing.*` tables confirmed
  via `psql`; full flow smoke-tested against the real running API with `curl` (login → create
  account → list shows it → conflict correctly rejected on duplicate code → deactivate/reactivate);
  then confirmed the same data rendering correctly in the actual browser at `localhost:8090/billing/accounts`
  after logging in as `admin`. Test data was cleaned up after the `curl` verification pass (deactivated,
  since accounts are never hard-deleted by design) before creating the one real account left for
  demo purposes.
- Next: either keep building out Step 1-3 breadth (Currency/FiscalPeriod CRUD + UI, following the
  same pattern), or move to Step 4-5 (Accounting Rules + Posting Engine) so journal entries can
  actually be created/posted through the API instead of only in domain unit tests — worth deciding
  which before continuing next session.
- Continued same-day: extended the same pattern to `Currency` and `FiscalYear`/`FiscalPeriod` —
  full CRUD plus lifecycle actions (Close/Lock/Reopen, SoftClose/Close/Lock/Reopen), with Reopen
  gated behind its own high-privilege permission and writing a real audit event per spec §4. Two
  more frontend screens (Currencies; Fiscal Years & Periods master/detail).
- Verified for real: `dotnet build` clean; `dotnet test` — Domain 480/480, Application 391/391;
  `nx run his-billing:build:development` clean; full flow smoke-tested against the live API with
  `curl` for both entities (create → list → for fiscal year: close → reopen), then confirmed the
  `billing.fiscal_year.reopened` audit row actually exists via `psql` (not just "the code returned
  200") and confirmed both new pages rendering correctly in the real browser. The USD currency and
  FY2026/January 2026 fiscal year created during this pass were left in place (not cleaned up) —
  unlike the earlier Account smoke test, these are real reference data the next phase (Journal
  Entry posting) will need, not throwaway test artifacts.
- Now `Account`, `Currency`, `FiscalYear`, `FiscalPeriod` all have full CRUD end-to-end. Only
  `JournalEntry`/`JournalEntryLine` remain domain-and-DB-only. Next session: this makes Step 4-5
  (Accounting Rules + Posting Engine) the natural next move — there's now a real account, currency,
  and open fiscal period to post a journal entry against, whereas starting the posting engine
  earlier would have had nothing real to reference.
- Continued same-day: built the posting engine (see "Vertical slice: Journal Entries" above) —
  Create/Submit/Approve/Post/Cancel/Reverse, with real accounting-rule enforcement (posting-account
  only, active-account only, base-currency only) and the fiscal-period-closed gate at Post time.
- Verified for real, thoroughly, against the live API with `curl`: rejected a line posted to a
  header (non-posting) account (400, as expected); created and fully drove a balanced entry through
  Draft → PendingApproval → Approved → Posted; reversed it and confirmed the reversal entry has
  debit/credit correctly swapped, is itself auto-posted, and the original flips to `Reversed` with
  the correct `reversedByJournalEntryId` link; separately closed a fiscal period mid-flight and
  confirmed posting into it is rejected with a clear `JournalEntry.PeriodClosed` error, then
  reopened it and confirmed the same post now succeeds. `dotnet build`/`dotnet test` clean (Domain
  480/480, Application 391/391); `nx run his-billing:build:development` clean; the new screen
  confirmed rendering correctly in the real browser (list, per-status action buttons, live
  running-balance indicator on the create form) after a Vite dependency-reoptimization hiccup
  (new `rxjs-interop`/`rxjs` imports triggered a stale dep-cache 504 the first load; a second
  reload fixed it — noted here in case it recurs, not a code defect). Two Cash/Revenue posting
  accounts and three journal entries created during this pass were left in place as real
  demonstration data, same rationale as the earlier Currency/Fiscal Year data.
- All 4 non-JournalEntry Step-1 entities plus the posting engine itself are now working end-to-end.
  Next session candidates: (a) Financial Dimensions (Cost Center/Profit Center) so journal lines can
  carry more than just an account, (b) a real Exchange Rate entity so non-base-currency lines stop
  being rejected outright, or (c) move on to Step 6-8 breadth (Security/Audit hardening, RBAC data
  scoping) before Phase 2 (AR/AP) — worth a decision before continuing.
- Continued same-day: chose (b) since it directly closed a gap this same session had just flagged
  as a known limitation. Built the `ExchangeRate` entity and wired `CreateJournalEntryCommandHandler`
  to actually look up and apply a real rate for non-base-currency lines instead of rejecting them
  (see "Vertical slice: Exchange Rates" above).
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 484/484 — 4 new; Application
  391/391); `nx run his-billing:build:development` clean; migration `AddExchangeRates` applied
  automatically on the next backend start. Smoke-tested against the live API: rejected an attempt
  to set a rate for the base currency itself; created a EUR currency and a 1.08 EUR->USD rate;
  created a 200 EUR journal entry and confirmed both lines show `exchangeRate: 1.08` and
  `baseCurrencyDebitAmount`/`baseCurrencyCreditAmount` of exactly `216.00` -- the actual converted
  figure, not a placeholder; created a third currency (GBP) with no rate configured and confirmed
  posting in it is rejected with a specific `JournalEntry.NoExchangeRate` error naming the missing
  currency and date. Confirmed both the new Exchange Rates screen and the updated per-line currency
  picker on the Journal Entry screen render correctly in the browser, and caught/fixed one piece of
  now-stale UI copy ("only base-currency lines accepted") that this same change made false.
- Multi-currency posting is now real, not just modeled. Remaining next-session candidates:
  (a) Financial Dimensions (Cost Center/Profit Center), (b) FX gain/loss + period-end revaluation
  (spec §46) now that real rates exist to revalue against, or (c) Step 6-8 breadth (Security/Audit
  hardening, RBAC data scoping) before Phase 2 (AR/AP).
- Continued same-day: chose (a), Financial Dimensions. Investigated whether to reuse HR's existing
  `CostCenter` entity first rather than assume a new one was needed -- confirmed no module in this
  codebase already references another module's domain entities, so built Billing-specific
  `CostCenter` (hierarchical) and `ProfitCenter` instead, and wired both into `JournalEntryLine`,
  `CreateJournalEntryCommandHandler` (validates them like accounts/currencies), `GetJournalEntryById`
  (returns dimension codes, not just ids), and `JournalEntry.CreateReversal` (carries dimensions
  over to the reversal). Two new CRUD screens (Cost Centers, Profit Centers) plus optional
  dimension pickers added to the Journal Entry line form.
- **Caught a real regression via the test suite, not just by building**: after adding the
  migration, 386/391 Application tests failed with `SQLite Error 1: table "CostCenters" already
  exists` -- HR already has a same-named table in a different Postgres schema (no collision there),
  but the SQLite fixture the Application tests run against has no concept of schemas, so the two
  collided. Renamed Billing's table to `BillingCostCenters`, regenerated the migration, and
  confirmed both suites green again (Domain 494/494, Application 391/391) before moving on.
- Verified for real: `dotnet build`/`dotnet test` clean; `nx run his-billing:build:development`
  clean; `psql` confirms all 9 `billing.*` tables exist; full flow smoke-tested against the live
  API (parent + child cost center, a profit center, then a journal entry line carrying both --
  confirmed the response returns the correct codes, and that the *other* line on the same entry
  correctly has null dimensions since none were given); confirmed an invalid cost center id is
  rejected; confirmed all three new/changed screens (Cost Centers, Profit Centers, Journal Entries
  with its new pickers) render correctly in the real browser.
- Financial Core (Step 1-5) plus one full dimension (Step 6, partial) are now solid. Next-session
  candidates unchanged from before except (a) is now done: (b) FX gain/loss + period-end
  revaluation, or (c) Security/Audit hardening (RBAC data scoping, approval workflow engine) before
  starting Phase 2 (AR/AP) -- AR/AP is probably the highest-value move now, since Financial Core is
  reasonably rounded out and AR/AP is what makes the system usable for an actual first invoice.
- Continued same-day: chose AR/AP (Phase 2, Step 9) — the first slice to leave Financial Core and
  build the first real Financial Event. Built `Customer` + `SalesInvoice` and the auto-posting
  `PostSalesInvoiceCommandHandler`/`VoidSalesInvoiceCommandHandler` (see "Vertical slice: Accounts
  Receivable" above). Migration `AddAccountsReceivable` applied — 11 `billing.*` tables now exist.
- **Caught two real bugs this slice, both only by exercising the running system, not by
  `dotnet build`**: a `curl` smoke test on `GET /api/v1/billing/sales-invoices` returned HTTP 500
  from an EF-untranslatable `OrderBy`-after-DTO-projection in `ListSalesInvoicesQueryHandler`; fixing
  it exposed that *no* Application-layer test existed for any Billing feature all session, so 9 tests
  were retroactively added, which in turn caught a GUID-prefix-collision bug in the new test's own
  invoice-number factory (Version-7 GUIDs collide on their *leading* hex chars within the same
  millisecond, not the trailing ones production code correctly uses). Full detail in the slice
  section above.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 506/506 — 12 new; Application
  400/400 — 9 new, all for Billing); `nx run his-billing:build:development` clean; restarted the
  backend (had to explicitly pass `--urls http://localhost:5080` — the default launch profile is
  `:5185`, but the frontend dev proxy (`frontend/tools/dev-proxy.mjs`) is hardcoded to `:5080`, so
  starting without the override silently 502'd every API call from the browser); full flow
  smoke-tested against the live API with `curl` (create customer → create draft invoice → list
  returns 200, not 500 → post → `psql` confirms a Posted `JournalEntry` with `SourceType:
  "SalesInvoice"` and the correct Dr Receivable/Cr Revenue split → void → `psql` confirms the
  original flips to `Reversed` and the reversal `JournalEntry` is `Posted` with debit/credit
  correctly swapped against the same two accounts); confirmed the Customers and Sales Invoices
  screens both render correctly in the real browser with the live data. The Acme Corp customer and
  its (now voided, for testing the void path) invoice were left in place as real demonstration data.
- AR now has a real, verified, auto-posting first Financial Event. Broader Application-test coverage
  for the *other* already-built Billing features (Account, Currency, FiscalYear/Period, JournalEntry,
  ExchangeRate, CostCenter/ProfitCenter) is still a gap (spec §216-218 Testing Requirements) — flagged
  but not filled this session. Next-session candidates: (a) fill that test-coverage gap across the
  rest of Billing, (b) AP (vendor/purchase-invoice side, symmetric to what AR just got), or
  (c) FX gain/loss + period-end revaluation, still outstanding from two slices ago.

### 2026-08-25 (continued)
- Continued same-day: chose (b), AP -- the natural completion of Step 9 now that AR exists, and a
  chance to apply the two lessons the AR slice had just learned instead of re-deriving them. Built
  `Supplier` + `PurchaseInvoice` and the auto-posting `PostPurchaseInvoiceCommandHandler`/
  `VoidPurchaseInvoiceCommandHandler`, mirroring the AR shape exactly but Dr Expense / Cr Payable
  instead of Dr Receivable / Cr Revenue (see "Vertical slice: Accounts Payable" above). Named the
  new table `BillingSuppliers` and ordered the list query before the DTO projection from the start,
  rather than waiting to hit the same two bugs again. Migration `AddAccountsPayable` applied — 13
  `billing.*` tables now exist. Also hit and fixed a real ambiguous-reference compile error along
  the way: `IApplicationDbContext.cs` and `ApplicationDbContext.cs` both `using` Billing and
  Inventory namespaces, so adding `Billing.Supplier` made the existing bare `Supplier` (meant as
  Inventory's) ambiguous — fully qualified both DbSet declarations to fix, same pattern as the
  `CostCenter` disambiguation.
- Wrote Application-layer tests (4 files, 9 tests) alongside the feature this time, not
  retroactively -- all passed on the first run, including `ListPurchaseInvoicesQueryHandlerTests`,
  confirming the AR slice's two bugs (DTO-projection ordering, GUID-prefix collision) were genuinely
  fixed as reusable lessons and not one-off patches.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 517/517 — 11 new; Application
  409/409 — 9 new); `nx run his-billing:build:development` clean, both new lazy chunks
  (`supplier-list-page`, `purchase-invoice-list-page`) present in the build output; restarted the
  backend on `:5080` (same proxy-port requirement noted in the AR slice); full flow smoke-tested
  against the live API with `curl` (created two new posting accounts, Accounts Payable 2100 and
  Office Supplies Expense 5000, since none existed yet -- caught and fixed a field-name mistake of
  my own along the way, the create-account command takes `type` not `accountType`; created a
  supplier → created a draft invoice → list returned 200 on the first try, not 500 → posted →
  `psql` confirmed a Posted `JournalEntry` with `SourceType: "PurchaseInvoice"` and the correct
  Dr Expense/Cr Payable split → voided → `psql` confirmed the original flipped to `Reversed` and the
  reversal `JournalEntry` is `Posted` with debit/credit correctly swapped); confirmed the Suppliers
  and Purchase Invoices screens both render correctly in the real browser with the live data. The
  Acme Office Supplies supplier and its (now voided) invoice were left in place as real
  demonstration data, same rationale as the AR side.
- AR/AP (Step 9) now has both sides working end-to-end with symmetric auto-posting. Next-session
  candidates: (a) the Application-test coverage gap for the rest of Billing (Account, Currency,
  FiscalYear/Period, JournalEntry, ExchangeRate, CostCenter/ProfitCenter) is now the most-flagged
  outstanding item across two slices running, (b) FX gain/loss + period-end revaluation, or
  (c) Step 10 (Inventory accounting integration) or Step 11 (Sales), continuing Phase 2 breadth.

### 2026-08-25 (continued)
- Continued same-day: chose (a) -- the test-coverage gap had now been flagged as the top
  next-session candidate across two consecutive slices without being addressed, so closed it before
  adding more surface area. Added 32 Application-layer tests across the 8 Billing features that had
  never had any (see "Test coverage gap closed" above), prioritized by risk rather than exhaustive
  per-handler coverage -- heaviest on `JournalEntries` since it's the posting engine, lighter on
  simple CRUD features like `ProfitCenters`.
- Verified for real: `dotnet build` clean; `dotnet test` -- Domain 517/517 (unchanged, no domain
  code touched), Application 441/441 (32 new, all green on the first run). No migration, API, or
  frontend changes were needed since this slice added no new behavior, only tests for existing
  behavior -- so no live-API or browser verification pass was needed either, unlike every feature
  slice before it.
- The most-flagged outstanding gap is now closed. Next-session candidates, unchanged from before
  except (a) is now done: (b) FX gain/loss + period-end revaluation (spec §46), or (c) Step 10
  (Inventory accounting integration) or Step 11 (Sales), continuing Phase 2 breadth beyond AR/AP.

### 2026-08-25 (continued)
- Continued same-day: investigated (b) and (c) before committing to either. (b) turned out to be
  premature -- AR/AP is base-currency-only right now, so there's no foreign-currency balance
  anywhere in the subledger to revalue against; building the revaluation engine now would have
  nothing real to exercise it on. (c) turned out to be a much bigger undertaking than expected --
  Inventory's `Item` and `PurchaseOrderLine` have no cost/price field anywhere, so posting a Goods
  Receipt to the GL would first require inventing an Inventory Valuation Architecture (one of the
  spec's own explicitly separate Final Deliverables, §235.Q), not a natural single-session slice.
  Chose Customer/Supplier Payments instead (spec §78-80, already cited under Step 9) -- it closes
  the most obvious functional hole AR/AP was left with (a Posted invoice had no path to being paid),
  stays entirely within Billing's own domain, and mirrors the AR/AP pattern precisely.
- Built `CustomerPayment`/`SupplierPayment` (see "Vertical slice: Customer / Supplier Payments"
  above) and a `Paid` status on both invoice types. Hit one real design puzzle along the way (the
  Journal Entry's SourceId can't reference the payment's own id, since the JE must exist before the
  payment record can be built) -- resolved by tagging it with the invoice id instead, which was
  already known and arguably more useful for traceability. Migration `AddPayments` applied -- 15
  `billing.*` tables now exist.
- Verified for real: `dotnet build` clean; `dotnet test` -- Domain 528/528 (11 new), Application
  449/449 (8 new, all green on the first run -- the order-before-join and full-GUID-number-factory
  lessons from the AR slice held again); `nx run his-billing:build:development` clean, both new lazy
  chunks present. Restarted the backend on `:5080`; full flow smoke-tested against the live API:
  created a proper Receivable posting account (the one from the original AR demo data had
  accidentally been the same account as Cash), created and posted a fresh sales invoice and purchase
  invoice, recorded a payment against each -- both list endpoints returned 200 on the first try, not
  500 -- confirmed via `psql` that both journal entries are correctly balanced (Dr Cash/Cr
  Receivable and Dr Payable/Cr Cash respectively) and `Posted`; confirmed both invoices flipped to
  `Paid`; confirmed attempting a second payment against an already-Paid invoice is rejected with
  `CustomerPayment.InvoiceNotPosted`; confirmed all four affected/new screens (Customer Payments,
  Supplier Payments, and the `Paid` tag now showing correctly with no stray action buttons on Sales/
  Purchase Invoices) render correctly in the real browser with the live data.
- AR/AP now covers the full create → post → collect lifecycle for a single invoice, not just
  create → post. Next-session candidates: (a) Payment Allocation (spec §80, many-to-many -- a real
  step up in complexity from this slice's one-payment-per-invoice model), (b) FX gain/loss +
  revaluation (still blocked on AR/AP staying base-currency-only, so lower priority until that
  changes), or (c) Step 10 (Inventory accounting integration, now understood to need a Valuation
  Architecture first) or Step 11 (Sales), continuing Phase 2 breadth.

### 2026-08-25 (continued)
- Continued same-day: chose the "many payments -> one invoice" half of (a) Payment Allocation --
  a well-scoped extension of the Payments slice just landed, versus the full many-to-many model
  which would be a much bigger data-model change (a payment allocated across several invoices, or
  an invoice settled by a payment that also covers others) than a single slice should take on.
  Replaced full-amount-only `MarkPaid` with `ApplyPayment(amount)` on both invoice aggregates,
  added `PartiallyPaid` status and `AmountPaid`/`Balance`, and updated both payment handlers to
  accept a caller-supplied (possibly partial) amount validated against the invoice's remaining
  balance (see "Vertical slice: Partial Payments" above for full detail).
- Removed the invoice's single `PaymentId` field entirely, since multiple payments per invoice
  broke the one-FK-per-invoice model it relied on; also relaxed the unique index on
  `CustomerPayments.SalesInvoiceId`/`SupplierPayments.PurchaseInvoiceId` that had enforced
  "at most one payment per invoice" in the prior slice. Migration `AddPartialPayments` applied,
  including a data backfill for the two already-Paid demo invoices so their `AmountPaid` didn't
  silently show as zero after the schema change.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 534/534, Application 453/453);
  `nx run his-billing:build:development` clean after catching and fixing a real PrimeNG API
  mismatch (`TagSeverity` uses `'warn'`, not `'warning'`); full flow smoke-tested against the live
  API end-to-end including the overpayment-rejection path specifically, not just the happy path --
  created a $1000 invoice, paid $400 (confirmed PartiallyPaid), attempted to overpay by $100 and
  confirmed the exact rejection, then paid the remaining $600 and confirmed both payments exist and
  the invoice reached Paid; confirmed via `psql` both journal entries are independently balanced;
  confirmed the new Balance column and PartiallyPaid tag render correctly in the browser.
- Payment Allocation's first half (partial payments) is done. Next-session candidates: (a) the
  reverse half of Payment Allocation (one payment settling several invoices -- now a clearly bigger
  undertaking having just built the other half, still not attempted), (b) FX gain/loss + revaluation
  (still blocked on AR/AP staying base-currency-only), or (c) Step 10 (Inventory accounting
  integration, needs a Valuation Architecture first) or Step 11 (Sales), continuing Phase 2 breadth.

### 2026-08-25 (continued)
- Continued same-day: built (a), the reverse half of Payment Allocation -- one payment settling
  several invoices in one balanced transaction (see "Vertical slice: Payment Allocation" above for
  full detail). `CustomerPayment`/`SupplierPayment` gained a child-of-aggregate `Allocations`
  collection mirroring the existing `JournalEntry.Lines` pattern; both command handlers now build
  one JE per payment with a single Cash line and one Receivable/Payable line per allocated invoice.
  Migration `AddPaymentAllocations` needed the same manual reordering + raw-SQL backfill trick as
  earlier schema-restructuring migrations in this project, to carry the 4 existing demo payments'
  invoice links into the new child tables instead of silently losing them.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 538/538, Application 453/453);
  `nx run his-billing:build:development` clean; migration applied and backfill confirmed via
  `psql`; full flow smoke-tested against the live API -- two invoices settled by one payment,
  confirmed via `psql` the resulting JE has exactly 3 correctly-balanced lines and a null
  `SourceId` (there being no single invoice to tag it with), confirmed both invoices reached Paid.
- Lost a large amount of this session to a local-machine-only frontend serving problem while trying
  to browser-verify the new UI, worth recording so a future session doesn't repeat the same dead
  ends. Root cause, once finally isolated: this environment's remote browser-automation pane blocks
  genuine dynamic `import()` calls (the mechanism Angular's `loadComponent: () => import(...)` lazy
  routes use for *every* route in this app) while allowing regular `fetch()` and the page's own
  static `<script type="module">` tag to work normally -- confirmed by observing the exact same
  "Failed to fetch dynamically imported module" failure on a freshly built, never-before-touched
  chunk file that `curl` proved the server was serving correctly at that exact moment, and by
  ruling out every other candidate first (browser HTTP-cache poisoning from earlier in the session,
  confirmed genuinely cleared via a `Clear-Site-Data: "cache"` response header and Chrome's own
  console confirmation of the clear, made no difference; a real NG0203 EnvironmentInjector crash
  turned out to itself be a downstream symptom of the same caching mess, not a separate bug --
  disappeared once cache poisoning was ruled out as the frame of reference). Practical effect: full
  in-browser click-through of a lazily-routed Angular screen cannot be verified through this
  session's Browser tool on this machine; curl/API/`psql`-level verification (already the bulk of
  this project's "verified for real" standard throughout) remains fully trustworthy and unaffected.
  Also re-confirmed the pre-existing finding from earlier in this session: `http-server`'s built-in
  SPA-fallback trick (`--proxy http://localhost:PORT?`) only serves `index.html` correctly for a
  route when the serving root's *own* directory (not just a subfolder matching the reverse-proxy's
  un-stripped `/billing` prefix) also contains an `index.html` -- otherwise the fallback serves an
  autoindex directory listing instead. Neither finding required any application code change; both
  are pinned here purely so a future session recognizes the symptom immediately instead of
  re-diagnosing it from scratch.
- Both halves of spec §80 Payment Allocation are now done. Next-session candidates: (a) "payment on
  account" leftover credit for an overpayment across several invoices (a natural small follow-up,
  though still short of a full Refund Engine), (b) FX gain/loss + revaluation (still blocked on
  AR/AP staying base-currency-only), or (c) Step 10 (Inventory accounting integration, needs a
  Valuation Architecture first) or Step 11 (Sales), continuing Phase 2 breadth.

### 2026-08-26
- Continued autonomously: chose Payment Cancellation over the other candidates above -- a payment
  posts immediately with no Draft stage, so until now a payment recorded against the wrong invoice,
  for the wrong amount, or twice by mistake had genuinely no correction path in the domain model at
  all (see "Vertical slice: Payment Cancellation" above for full detail). This is the `Cancelled`
  half of spec §79's Payment Status; `Overpaid`/`Refunded`/`Partially Refunded` remain out of scope
  since those need the separate Refund Engine (spec §81), not attempted here.
- Confirmed the general-purpose `ReverseJournalEntryCommandHandler` already existed and is callable
  on *any* posted journal entry including a payment's own -- but it has no idea a payment or invoice
  exists, so using it directly on a payment's entry would zero out the GL correctly while silently
  leaving the invoice's `AmountPaid`/status wrong. `CancelCustomerPaymentCommandHandler` mirrors it
  almost line-for-line (same reversal mechanism, same caller-chooses-fiscal-period shape) while
  additionally rolling back every allocated invoice via a new `UndoPayment(amount)` -- the exact
  inverse of the existing `ApplyPayment(amount)` -- and marking the payment itself `Cancelled`.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 550/550 -- 12 new; Application
  462/462 -- 9 new); migration `AddPaymentCancellation` applied and the 5 pre-existing payments
  confirmed backfilled to `Status = 'Posted'` via `psql`; full flow smoke-tested against the live
  API on both AR and AP -- created and posted a fresh invoice, paid it in full, cancelled the
  payment, confirmed via `psql` in one pass that the invoice dropped back to `Posted` with zero
  `AmountPaid`, the payment is `Cancelled`, the original entry is `Reversed`, and a new balanced
  `Posted` reversal entry exists with debit/credit swapped; confirmed cancelling an
  already-cancelled payment is rejected with `CustomerPayment.AlreadyCancelled`. `nx run
  his-billing:build:development` clean, both payment screens gained a Status tag and a Cancel
  button mirroring the Journal Entries screen's existing Reverse action.
- Browser click-through of the new Cancel button was not attempted, following directly from this
  session's own diagnosis of the Payment Allocation slice's environment finding just above (the
  remote browser-automation tool blocks the dynamic `import()` mechanism every lazy-loaded route in
  this app depends on) -- re-litigating that would have been pure repetition, not new information.
- Next-session candidates: (a) "payment on account" leftover credit for an overpayment (a small,
  natural follow-up to this slice and the last one, still short of a full Refund Engine), (b) FX
  gain/loss + revaluation (still blocked on AR/AP staying base-currency-only), or (c) Step 10
  (Inventory accounting integration, needs a Valuation Architecture first) or Step 11 (Sales),
  continuing Phase 2 breadth.

### 2026-08-26
- Continued autonomously: chose (a) from above, Customer/Supplier Advances ("payment on account" /
  spec §14 Supplier Advances) -- see "Vertical slice: Customer/Supplier Advances" above for full
  detail. First surveyed the other Cash/Bank-adjacent spec sections (§28-35: Expense Management,
  Petty Cash, Cash Management, Bank Management, Treasury, Cheques, Bank Reconciliation) as
  alternatives before committing -- all turned out to be full standalone modules on the scale of
  Sales/Inventory (multi-entity lifecycles, external statement matching, etc.), not a natural single
  slice, so stuck with the smaller, already-flagged advances follow-up instead.
- Designed this as a **separate** command from the existing `RecordCustomerPaymentCommand` rather
  than extending it with an optional unapplied-remainder, specifically to avoid two problems that
  surfaced during design: (1) changing that command's shape would have broken every existing call
  site (4 test files, the frontend) for a feature most payments never use; (2) allowing a later
  "apply this credit to a new invoice" action to append a fresh allocation onto an *existing*
  payment's `Allocations` collection would have broken `CancelCustomerPaymentCommandHandler`'s
  assumption that every allocation on a payment traces back to that payment's own original journal
  entry -- cancelling would then try to reverse ledger effects a later, separate JE actually posted.
  Keeping advances as their own payment record with permanently-empty `Allocations` sidesteps that
  trap entirely (and Cancel needed zero code changes to keep working correctly on an advance
  payment, verified by extension of its existing test coverage in spirit, if not literally new
  advance-cancel tests this round).
- `CustomerPayment`/`SupplierPayment.Create` gained one new *optional* trailing parameter
  (`unappliedAmount = 0m`) -- backward compatible by construction, so this was the rare backend
  change this whole session that touched zero existing test files.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 555/555, Application 469/469);
  migration `AddPaymentAdvances` applied (all 5 existing payments backfilled to
  `UnappliedAmount = 0`); full flow smoke-tested against the live API on both AR and AP -- created
  dedicated Customer Advances (Liability) and Supplier Advances (Asset) posting accounts, recorded a
  $250 customer advance and a $180 supplier advance, confirmed via `psql` both post correctly
  balanced two-line entries in the right debit/credit direction for each side, confirmed the
  same-cash-and-advance-account rejection. `nx run his-billing:build:development` clean, both
  payment screens gained a "Record an Advance (On Account)" card.
- Browser click-through of the new card was not attempted, for the same environment reason as the
  last two slices.
- Next-session candidates: (a) actually consuming a recorded advance against a future invoice (the
  natural completion of this slice -- still deliberately not attempted, now that recording the
  advance correctly exists), (b) FX gain/loss + revaluation (still blocked on AR/AP staying
  base-currency-only), or (c) Step 10 (Inventory accounting integration, needs a Valuation
  Architecture first) or Step 11 (Sales), continuing Phase 2 breadth.

### 2026-08-26 (continued)
- Continued autonomously: built (a), Apply Credit -- the natural completion of the advance feature
  just landed (see "Vertical slice: Apply Credit" above for full detail). New
  `CustomerPaymentCreditApplication`/`SupplierPaymentCreditApplication` child entities track a
  draw-down separately from `Allocations`, specifically so `Cancel` never has to reason about a
  later, independent Journal Entry it didn't create. `CustomerPayment`/`SupplierPayment` gained
  `AdvanceAccountId` (persisted at advance-recording time, needed later to know which account to
  debit) and a computed `RemainingCredit`. `Cancel()` now also refuses once any credit has been
  drawn against the payment.
- Hit and fixed a real EF Core gotcha new to this project: adding a child entity to an aggregate
  that was already persisted (every prior slice's child-adding, like `AddAllocation`, only ever ran
  against a brand-new, not-yet-saved payment) makes EF's change tracker infer the new child as
  `Modified` instead of `Added`, since it already carries a non-default client-generated key. This
  surfaced as a `DbUpdateConcurrencyException` on `SaveChanges` that read exactly like a RowVersion
  clash, not a missing-insert -- `ex.Entries` naming the actual entity type (`CustomerPaymentCreditApplication`)
  was what actually cracked it. Fixed by explicitly adding the new child to its own `DbSet` right
  after calling `payment.ApplyCredit(...)`, forcing its tracked state to `Added`. Worth remembering
  verbatim if a future slice (Refund Engine, most likely) adds another child to an existing
  aggregate and hits the same wall.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 565/565, Application 480/480 -- 24
  new, including a dedicated Cancel-blocked-by-credit-application test on both AR and AP); migration
  `AddPaymentCreditApplications` applied; full flow smoke-tested against the live API on both AR and
  AP -- created a fresh advance and a fresh invoice, applied part of the credit, confirmed via
  `psql` the invoice went `PartiallyPaid`, the new Journal Entry is balanced in the correct
  debit/credit direction for each side, and the advance's own `Amount`/`UnappliedAmount` stayed
  untouched while `RemainingCredit` dropped correctly; confirmed over-drawing the remaining credit
  is rejected; confirmed cancelling an advance after credit was drawn against it is now rejected.
  `nx run his-billing:build:development` clean, both payment screens gained an "Apply Existing
  Credit" card.
- Browser click-through not attempted, same environment reason as the last three slices.
- Both halves of spec §80's "payment on account" concept are now complete end-to-end (record an
  advance, apply its credit). Next-session candidates: (a) FX gain/loss + revaluation (still blocked
  on AR/AP staying base-currency-only), or (b) Step 10 (Inventory accounting integration, needs a
  Valuation Architecture first) or Step 11 (Sales), continuing Phase 2 breadth -- AR/AP's Payment
  Engine (spec §78-80) is now about as complete as it gets without line items/tax or a Refund Engine.

### 2026-08-26 (continued)
- User asked directly how much of the 237-section spec is actually done. Answered honestly from
  this file's own tracker: 0/19 roadmap steps "Done" (9 In Progress, 10 Not Started), 0/26 of the
  spec's own §235 A-Z Final Deliverables checked off -- roughly 15-20% of the full spec's scope by
  informed estimate, concentrated in the GL posting engine and a fairly deep AR/AP payments
  subsystem, with entire areas (Reporting, Sales, Purchasing, Cash/Bank, Tax, Fixed Assets, Budget,
  most Financial Dimensions, multi-tenancy) still at zero. User asked to continue.
- Chose Trial Balance (spec §6 Financial Statements, roadmap Step 17 Reporting) -- previously the
  single most glaring "0%" item still reachable without new domain modeling, since every number it
  needs (`JournalEntryLine.BaseCurrencyDebitAmount`/`CreditAmount`, `Account.NormalBalance`) already
  exists (see "Vertical slice: Trial Balance" above for full detail). Deliberately the simplest of
  §6's dozen statements to build first -- the others are reshapes of the same underlying balances.
- Worked out and got right on the first attempt two non-obvious correctness points that would have
  silently produced a wrong report: (1) a trial balance must be cumulative from fiscal-year start,
  not just the selected period's isolated activity, or a balance-sheet account would misleadingly
  reset to zero every period; (2) `Reversed` journal entries must be summed *alongside* `Posted`
  ones, not excluded, since `MarkReversed` only changes the *original* entry's own status -- its
  lines are still real postings that only a separate, later reversing entry nets to zero.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 565/565 unchanged -- pure
  read/reporting, no domain changes; Application 486/486 -- 6 new). No migration needed. Called
  against the live API with real accumulated data from every slice built this session: total debits
  and total credits matched exactly (10,420 = 10,420) across every account with activity -- a
  genuine end-to-end sanity check that the entire session's worth of journal entries stayed
  correctly double-entry balanced throughout. `nx run his-billing:build:development` clean, new
  Trial Balance screen added to the nav.
- Browser click-through not attempted, same environment reason as the last four slices.
- Next-session candidates: (a) more Financial Statements now that Trial Balance's aggregation
  pattern is proven (Balance Sheet and Income Statement are the natural next two -- both are really
  just a Trial Balance filtered to a subset of account types), (b) FX gain/loss + revaluation (still
  blocked on AR/AP staying base-currency-only), or (c) Step 10 (Inventory accounting integration,
  needs a Valuation Architecture first) or Step 11 (Sales), continuing Phase 2 breadth.

### 2026-08-26 (continued)
- Took the (a) candidate from directly above: Balance Sheet and Income Statement, since both really
  are a Trial Balance filtered to a subset of account types, and Trial Balance's aggregation logic
  was proven correct on the previous slice.
- Noticed the third handler needing "cumulative Posted+Reversed activity per account since
  fiscal-year start" was the point where copy-pasting it a third time would violate this project's
  own no-duplication convention, so extracted the shared `PeriodToDateActivity` internal calculator
  and refactored `GetTrialBalanceQueryHandler` to use it too, rather than writing it inline a third
  time. Trial Balance's own 6 tests re-verified unchanged after the refactor.
- Worked out the sign-convention point that would have silently produced a misleading report: each
  account's balance needs to show on its *own* natural (positive-when-healthy) side, not a raw
  debit-minus-credit figure -- so `BuildSection` takes a `creditNormal` flag (Assets/Expenses:
  debit-minus-credit; Liabilities/Equity/Revenue: credit-minus-debit).
- Confirmed and explicitly documented (in the query's own doc comment, and to the user) a real
  limitation rather than treating it as a bug: without a period-end closing/rollforward process
  (spec §116-119), the Balance Sheet's `Assets` won't equal `Liabilities + Equity` until Net Income
  is manually closed into Equity. The frontend surfaces this directly as "Unclosed Net Income" in
  the accounting-equation footer instead of silently looking wrong.
- Verified for real, including a cross-report sanity check beyond a unit test: `dotnet build`/
  `dotnet test` clean (Domain 565/565 unchanged; Application 490/490 -- 4 new). No migration --
  both are pure reads over existing tables. Called live against the same accumulated demo data as
  Trial Balance: Balance Sheet returned `Assets 2510`, `Liabilities 510`, `Equity 0` (a `2000` gap),
  and Income Statement returned `Net Income 2000` (`Revenue 2670 - Expenses 670`) -- an exact match,
  confirming the documented limitation is the real (and only) explanation for the gap. `nx run
  his-billing:build:development` clean, new `balance-sheet-page` and `income-statement-page` lazy
  chunks present.
- Browser click-through not attempted, same environment reason as the last five slices.
- All three of spec §6's simplest Financial Statements (Trial Balance, Balance Sheet, Income
  Statement) are now done. Next-session candidates: (a) Cash Flow Statement (spec §6, notably
  harder -- needs operating/investing/financing classification, not just account-type filtering),
  (b) FX gain/loss + revaluation (still blocked on AR/AP staying base-currency-only), or (c) Step 10
  (Inventory accounting integration, needs a Valuation Architecture first) or Step 11 (Sales),
  continuing Phase 2 breadth -- final choice deferred to next session.

### 2026-08-26 (continued)
- Took candidate (b) from directly above only in the sense of continuing AR/AP breadth, but chose
  Refund Engine (spec §81) over FX gain/loss and Step 10/11 -- `CustomerPayment.Cancel`'s own doc
  comment had said "Not a refund (spec §81 Refund Engine)" since the Payment Cancellation slice
  several sessions back, marking this as a known, deliberately-deferred gap rather than a new idea,
  and it was reachable without new domain modeling (same shape as the already-proven Apply Credit
  slice, just paying cash out instead of settling an invoice).
- Scoped down to exactly the reachable piece: refunding an advance's *unapplied credit* back to cash.
  Left out Sales Return/Purchase Return (also under spec §81) since those need an actual returns
  workflow against posted invoices with line items -- a materially bigger feature, not a small
  extension of what already exists.
- Added `CustomerPaymentRefund`/`SupplierPaymentRefund` as a third sibling collection alongside
  `Allocations` and `CreditApplications` (not a variant of either), for the same reason those two are
  already kept separate: each posts its own independent Journal Entry that `Cancel` doesn't know how
  to reverse, so `Cancel` now also rejects once refunds exist.
- Hit the exact same EF Core Added-vs-Modified gotcha the Apply Credit slice hit and documented
  (adding a child to an already-persisted aggregate needs an explicit `dbContext.<Set>.Add(...)` call)
  -- recognized and fixed immediately this time from the earlier slice's own code comment, rather
  than re-diagnosed from a `DbUpdateConcurrencyException` from scratch. The documentation paid off.
- Caught a real, live bug via curl verification that the test suite had never caught: after building
  everything correctly, the *list* endpoint's `remainingCredit` field didn't reflect a refund just
  issued. Root cause -- `ListCustomerPaymentsQueryHandler`/`ListSupplierPaymentsQueryHandler` never
  `.Include()`d the `Refunds` navigation, so the entity's computed `RemainingCredit` property read an
  empty collection and silently returned a wrong, too-high number instead of erroring. Neither list
  handler had ever had a `RemainingCredit` assertion, meaning the identical gap already existed for
  `CreditApplications` from the previous slice and had gone undetected this whole time. Fixed both
  `.Include()` calls and added a regression test to each list handler specifically targeting this
  class of bug, so it can't silently recur for a fourth credit-drawdown mechanism later.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 572/572 -- 7 new; Application 501/501
  -- 11 new). Migration `AddPaymentRefunds` applied to the live Postgres database, confirmed via
  `psql`. Full live round trip on both AR and AP against the running API: advance recorded, partial
  refund posted with the correct debit/credit direction on each side, list endpoint's
  `remainingCredit` verified correct after the fix above, over-refund rejected, and cancelling an
  advance with a refund already issued against it rejected. `nx run his-billing:build:development`
  clean, both payment screens gained a "Refund Credit" card.
- Browser click-through not attempted, same environment reason as the last six slices.
- Next-session candidates: (a) Cash Flow Statement (spec §6, the one Financial Statement still
  meaningfully harder than a Trial Balance filter), (b) FX gain/loss + revaluation (still blocked on
  AR/AP staying base-currency-only), or (c) Step 10 (Inventory accounting integration, needs a
  Valuation Architecture first) or Step 11 (Sales), continuing Phase 2 breadth -- final choice
  deferred to next session.

### 2026-08-26 (continued)
- Took candidate (a) from directly above: Cash Flow Statement, the last of spec §6's four simplest
  Financial Statements and the one flagged as "notably harder" in this file's own prior notes --
  unlike Trial Balance/Balance Sheet/Income Statement, it needs a classification scheme the existing
  `AccountType` enum can't express on its own.
- Chose the direct method over the indirect method deliberately: the indirect method needs a Net
  Income reconciliation via working-capital changes and non-cash add-backs like depreciation, neither
  of which this system tracks yet, whereas the direct method only needs to know which accounts are
  cash and which category everything else falls into -- reachable with two new `Account` fields
  rather than new domain modeling.
- Added `Account.IsCashAccount`/`Account.CashFlowCategory` (mutually exclusive, enforced in
  `Account.Create`/new `Reclassify` method) and a `ReclassifyAccountCashFlowCommand` so accounts from
  *every prior session* -- including the "Cash" account this whole project has posted through since
  session one -- can be tagged retroactively, not just newly-created ones.
- Worked out the core classification trick before writing any code, then verified it in a unit test
  with a deliberately adversarial fixture: for any entry with at least one cash-account line, each
  *other* line's `(Credit - Debit)` is exactly that account's cash contribution, regardless of how
  many lines are on either side -- double-entry guarantees it reproduces the true cash movement
  without pairing specific lines up. Proved a pure accrual (no cash line) contributes nothing and an
  inter-cash-account transfer (Cash to Bank) nets to zero and appears in no category, both by
  construction rather than a special-cased check.
- Refactored `PeriodToDateActivity` again, same precedent as the Balance Sheet/Income Statement
  slice: extracted `ResolvePeriodAsync` (just the fiscal year/period/entry-id resolution) so the new
  handler's differently-shaped need (raw per-entry lines, not per-account totals) doesn't duplicate
  that resolution logic a second time.
- The live cross-check this time was the most convincing yet, precisely because it ran against the
  full multi-session accumulated dataset rather than fresh fixture data: tagged the real "Cash"
  account and two existing accounts (Accounts Payable, Sales Revenue) as Operating, added two new
  accounts (Equipment/Investing, Bank Loan/Financing) and posted one transaction through each, then
  called the live API. `EndingCash` came back as exactly `2320.00`, matching the Balance Sheet's own
  Cash line balance to the cent, and the four section subtotals summed to exactly `2320.00` too --
  proof the classification logic is correct against every journal entry this entire project has ever
  posted, not just a hand-built scenario.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 576/576 -- 4 new; Application 503/503
  -- 2 new). Migration `AddAccountCashFlowClassification` applied to the live Postgres database.
  Confirmed live that creating an account as both cash and categorized is rejected, and a
  non-existent fiscal period is rejected. `nx run his-billing:build:development` clean, new
  `cash-flow-statement-page` screen, Chart of Accounts screen gained inline reclassification
  controls on both the create form and the existing-accounts table.
- Browser click-through not attempted, same environment reason as the last seven slices.
- All four of spec §6's simplest Financial Statements are now done. Next-session candidates: (a) the
  indirect-method reconciliation or Statement of Changes in Equity (both need more domain modeling
  than reachable in one slice), (b) FX gain/loss + revaluation (still blocked on AR/AP staying
  base-currency-only), or (c) Step 10 (Inventory accounting integration, needs a Valuation
  Architecture first) or Step 11 (Sales), continuing Phase 2 breadth -- final choice deferred to next
  session.

### 2026-08-26 (continued)
- All three of last session's own candidates ((a) indirect method/Statement of Changes in Equity,
  (b) FX gain/loss, (c) Step 10/11) needed more domain modeling than fits in one slice, so looked
  instead for a smaller, already-flagged gap the same way Refund Engine was found two sessions back
  -- found two in the very next roadmap line: "no aging/credit-limit enforcement," plus
  `Customer.CreditLimit`'s own doc comment saying it was "captured as master data only for now"
  since the very first AR session.
- Built both together since they're both small and both close the exact same named gap: AR/AP Aging
  (a point-in-time snapshot bucketed by days past due, deliberately keyed by a plain date rather
  than reusing `PeriodToDateActivity`'s fiscal-period shape, since aging genuinely isn't a
  cumulative-since-fiscal-year-start concept) and Customer Credit Limit Enforcement (checked at
  Sales Invoice Post time, since a Draft invoice doesn't extend real credit yet).
- Made a deliberate, documented judgment call on an ambiguous point: `CreditLimit == 0` means "no
  limit enforced," not "no credit allowed" -- every customer created in every prior session defaults
  to zero, so the stricter reading would have silently frozen all of them the moment this shipped.
- Caught and fixed a real, unrelated test-fixture bug while writing the credit-limit tests: an
  existing invoice-number factory pattern (`id => $"INV-{id:N}"[..8]`) collided the moment a test
  created more than one invoice, because `Guid.CreateVersion7()`'s time-ordering means the first few
  hex characters are identical for any two GUIDs minted within the same multi-week window --
  truncating that early was never actually safe, it just never got exercised by a multi-invoice test
  before. Switched to the untruncated factory already used safely elsewhere in the codebase.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 576/576 unchanged; Application
  511/511 -- 8 new). No migration needed -- both features only read/aggregate data that already
  existed. Live verification against the real accumulated dataset: AR Aging's total matched the
  independently-computed sum of Acme Corp's outstanding invoices exactly; created a fresh low-limit
  customer, posted one invoice within their limit, then confirmed a second invoice that would combine
  to exceed it was rejected with the exact expected message. `nx run his-billing:build:development`
  clean, two new report screens.
- Browser click-through not attempted, same environment reason as the last eight slices.
- Next-session candidates: (a) the indirect-method Cash Flow reconciliation or Statement of Changes
  in Equity (both still need more domain modeling than one slice), (b) FX gain/loss + revaluation
  (still blocked on AR/AP staying base-currency-only), (c) Step 10 (Inventory accounting integration,
  needs a Valuation Architecture first) or Step 11 (Sales), or (d) a smaller AR/AP polish item in the
  same spirit as this session's last two slices -- Supplier Credit Notes/reconciliation (spec §14) is
  the next such gap explicitly named in the roadmap. Final choice deferred to next session.

### 2026-08-26 (continued)
- Took candidate (d) from directly above: Customer Credit Notes / Supplier Debit Notes (spec §10,
  §14) -- explicitly named in last session's own note as the next reachable small gap, and listed
  right alongside Refunds/Aging/Credit Limit in the roadmap's own AR/AP gap list all along.
- Recognized this needed a *third* independent way to reduce an invoice's balance, alongside
  `AmountPaid` (cash) -- added `AmountCredited` to both `SalesInvoice` and `PurchaseInvoice`, with
  `Balance = Amount - AmountPaid - AmountCredited`, and `ApplyCreditNote`/`ApplyDebitNote` mirroring
  `ApplyPayment`'s validation and status transitions exactly rather than inventing a new shape.
  Deliberately reused Paid/PartiallyPaid rather than adding a "Written Off" status this system has
  never needed anywhere else.
- Got a pleasant, unplanned confirmation that a previous session's design choice paid off: exposing
  `Balance` as a computed field directly on `SalesInvoiceDto`/`PurchaseInvoiceDto` (rather than making
  every consumer recompute `Amount - AmountPaid`) meant the AR/AP Aging reports from two sessions ago
  needed *zero* code changes to correctly reflect credit/debit notes -- they already just read
  `invoice.Balance`, and that property already picked up the new third term automatically.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 585/585 -- 9 new; Application 518/518
  -- 7 new). Migration `AddCreditDebitNotes` applied to the live Postgres database. Live round trip on
  both AR and AP: issued a real credit note against an outstanding invoice, confirmed the posted
  Journal Entry's debit/credit lines matched the expected accounts exactly, and confirmed the AR
  Aging report's total for that customer dropped by exactly the credit note amount with nothing else
  changing -- proof `Balance`'s three-way split stayed internally consistent across every place that
  reads it, not just the code that writes it. Repeated for AP with the same result. `nx run
  his-billing:build:development` clean, both invoice screens gained a new card.
- Browser click-through not attempted, same environment reason as the last nine slices.
- Next-session candidates: (a) the indirect-method Cash Flow reconciliation or Statement of Changes
  in Equity (both still need more domain modeling than one slice), (b) FX gain/loss + revaluation
  (still blocked on AR/AP staying base-currency-only), or (c) Step 10 (Inventory accounting
  integration, needs a Valuation Architecture first) or Step 11 (Sales), continuing Phase 2 breadth.
  AR/AP's own gap list is now noticeably short -- credit/debit note cancellation and Sales/Purchase
  Return (needs inventory) are the only two left. Final choice deferred to next session.

### 2026-08-26 (continued)
- Took the smaller of last session's remaining AR/AP gaps: credit/debit note cancellation, the one
  thing the previous slice's own "Not part of this slice" note explicitly deferred, since it
  mirrored an already-proven pattern (`CancelCustomerPaymentCommand`) rather than needing new design.
- Realized mid-implementation that Cancel is unusable without some way to *see* which notes exist to
  cancel -- added the smallest possible read surface (`ListCustomerCreditNotesQuery`/
  `ListSupplierDebitNotesQuery`, a flat per-invoice list) rather than the full ledger view still
  explicitly out of scope.
- Found and fixed a real correctness bug while writing `UndoCreditNote`: both invoices'
  `UndoPayment` used `AmountPaid == 0` to decide whether to report `Posted` or `PartiallyPaid`,
  correct only because `AmountCredited` didn't exist yet when that code was written. With it now
  in play, cancelling a payment while a credit note is still outstanding on the same invoice would
  have wrongly reported the invoice as fully unencumbered. Fixed both `UndoPayment` methods to check
  `Balance == Amount` instead (matching how `ApplyPayment`/`ApplyCreditNote` already did it
  correctly), and added a regression test on both AR and AP for exactly this combined scenario.
- Caught a genuine migration-safety issue before applying: the new `Status` column's naive `""`
  default would have left the two real credit/debit note rows this session's *own* previous-slice
  live verification had created in an unparseable state. Fixed the migration to default existing
  rows to `"Posted"` and confirmed via `psql` after applying that both rows read back correctly --
  the same class of care as the earlier `AddPaymentRefunds`-era migration fixes this session.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 593/593 -- 8 new; Application
  527/527 -- 9 new). Migration `AddCreditDebitNoteCancellation` applied to the live Postgres
  database. The live round trip this time reused the *exact* credit note and debit note the previous
  session's own live verification had issued: cancelled both, confirmed each reversal Journal Entry
  was the precise debit/credit swap of the original, and confirmed AR/AP Aging's totals for those
  two accounts returned to *exactly* their values from before that previous slice's verification ever
  ran (530 and 200) -- as clean a round-trip proof as this session has produced. `nx run
  his-billing:build:development` clean, both invoice screens' note cards now list existing notes
  with a Cancel button.
- Browser click-through not attempted, same environment reason as the last ten slices.
- AR/AP's gap list is now down to exactly one item that doesn't need new architecture: supplier
  reconciliation (spec §14). Everything else remaining -- Sales/Purchase Return, line items/tax,
  Overpaid/Refunded status -- needs either inventory integration or a materially bigger domain
  change. Next-session candidates: (a) the indirect-method Cash Flow reconciliation or Statement of
  Changes in Equity, (b) FX gain/loss + revaluation (still blocked on AR/AP staying
  base-currency-only), or (c) Step 10 (Inventory accounting integration, needs a Valuation
  Architecture first) or Step 11 (Sales), continuing Phase 2 breadth. Final choice deferred to next
  session.

### 2026-08-26 (continued)
- Took the last remaining AR/AP gap named without needing new architecture: spec §88 Subledger to
  GL Reconciliation, distinct from (and more concrete than) the vague "Supplier/Customer
  Reconciliation" bullet points in §10/§14 -- §88 spells out exactly what to compare (AR Subledger
  ↔ AR Control Account, AP Subledger ↔ AP Control Account), so built that.
- Made a deliberate scope call up front rather than discovering it mid-implementation: every other
  report this session is either cumulative-since-fiscal-year-start or an "as of" snapshot date, but
  a subledger-to-GL reconciliation only works if both sides share the exact same cutoff, and the
  invoice's running `AmountPaid`/`AmountCredited` totals have no per-transaction date trail to
  reconstruct a *past* cutoff correctly. Scoped it to "right now" only and documented that
  explicitly rather than quietly building something that looks like it supports historical dates but
  doesn't.
- Wrote the tests to prove something more useful than "always reports zero": each side gets one
  normal-activity test (reconciles exactly) and one deliberately-broken test (a manual Journal Entry
  that touches the control account without going through `ApplyPayment`), asserting the exact
  non-zero difference that produces -- proof the report can actually catch a real break, not just
  echo back consistent internal state.
- The live verification this session produced was the most convincing capstone check yet, precisely
  because it required zero setup: called the report against the full accumulated dataset from
  *every* prior slice this session -- roughly twenty vertical slices' worth of invoices, payments,
  refunds, credit notes, and debit notes -- and both AR (680.00) and AP (200.00) reconciled to
  *exactly* zero difference. Then deliberately broke it on purpose (a manual JE bypassing the
  subledger) to confirm the report actually notices, and reversed that entry afterward so no
  artificial break was left behind.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 593/593 unchanged -- pure read, no
  domain changes; Application 531/531 -- 4 new). No migration needed. `nx run
  his-billing:build:development` clean, two new reconciliation screens.
- Browser click-through not attempted, same environment reason as the last eleven slices.
- AR/AP is now about as complete as it gets without either line items/tax (a materially bigger
  change) or inventory integration (needed for Sales/Purchase Return). Next-session candidates: (a)
  the indirect-method Cash Flow reconciliation or Statement of Changes in Equity, (b) FX gain/loss +
  revaluation (still blocked on AR/AP staying base-currency-only), or (c) Step 10 (Inventory
  accounting integration, needs a Valuation Architecture first) or Step 11 (Sales), continuing
  Phase 2 breadth -- with AR/AP's own gap list now essentially exhausted, one of these three larger
  efforts is the natural next focus. Final choice deferred to next session.

### 2026-08-26 (continued)
- Took candidate (a) from directly above, the Statement of Changes in Equity half specifically (not
  the indirect-method Cash Flow reconciliation, which needs working-capital deltas and non-cash
  add-backs this system still doesn't track) -- reachable the exact same way Cash Flow Statement
  was two sessions ago: extend the existing `PeriodToDateActivity` reporting family rather than
  needing FX or inventory work.
- Made the same deliberate choice the Balance Sheet slice made rather than silently hiding it: Net
  Income is shown as its own explicit field, separate from the Equity accounts themselves, with two
  totals side by side -- what Equity shows today (`TotalEndingEquity`, matching the Balance Sheet's
  own Equity section exactly) and what it would be if actually closed (`ImpliedEndingEquityIfClosed`).
  Considered generalizing the `BuildSection`-shaped helper already duplicated between
  `GetBalanceSheetQueryHandler` and `GetIncomeStatementQueryHandler` for this third consumer, but the
  actual computation is five lines of LINQ -- forcing a shared generic method across three different
  DTO shapes would be more machinery than the problem needs, so left it inline a third time instead.
- The live verification tied together three separate Financial Statements at once, the most
  interconnected proof this session has produced: this system had *no* Equity account anywhere in
  its entire multi-session demo data until this slice, so created one and posted a real owner
  contribution, then confirmed the new statement's `TotalEndingEquity` matched the Balance Sheet's
  own `TotalEquity` exactly, and that `Assets = Liabilities + Equity + Unclosed Net Income` held to
  the cent (4560.00 = 1610.00 + 800.00 + 2150.00) -- all three statements and the accounting
  equation itself, all agreeing.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 593/593 unchanged -- pure read;
  Application 533/533 -- 2 new). No migration needed. `nx run his-billing:build:development` clean,
  new report screen.
- Browser click-through not attempted, same environment reason as the last twelve slices.
- Spec §6's simplest, closing-independent Financial Statements are now essentially done (five of
  them). Next-session candidates: (a) the indirect-method Cash Flow reconciliation (needs
  working-capital deltas and non-cash add-backs like depreciation, still not tracked), (b) FX
  gain/loss + revaluation (still blocked on AR/AP staying base-currency-only), or (c) Step 10
  (Inventory accounting integration, needs a Valuation Architecture first) or Step 11 (Sales),
  continuing Phase 2 breadth. Final choice deferred to next session.

### 2026-08-26 (continued)
- Took candidate (c) from directly above -- but re-scoped away from Inventory specifically after
  checking `docs/backend/2026-08-25-refactor-and-branch-merges.md`: Inventory is an actively-owned
  module another branch (`7mza`) just finished a dedicated correctness/security pass on, and
  Inventory accounting integration (spec §22-27) needs an invasive change to its core
  `InventoryTransaction` ledger entity plus its widely-used posting command signature (22 existing
  test call sites) -- a cross-module change with real collision risk for someone else's in-flight
  work, the same coordination concern this repo's own notes already raised about not touching HR's
  107-component frontend uninvited. Picked up Step 13 Cash/Bank (§28-35) instead: next in the Phase
  2 sequence, entirely inside Billing's own domain, and starting from zero existing code.
- Modeled `BankAccount` as a subledger sitting above a GL `Account`, the exact shape Customer/
  Supplier already established for AR/AP -- reused rather than reinvented. Scoped the slice to
  Deposits/Withdrawals/Transfers (the three transaction types that touch the GL directly) and left
  Petty Cash, Cheques, Treasury, and Bank Reconciliation/Statement Import as documented follow-ups;
  see the vertical-slice section above for the full detail and verification.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 605/605 -- 12 new; Application
  548/548 -- 15 new). Migration `AddBankAccounts` applied to the live database. `nx run
  his-billing:build:development` clean, new `bank-account-list-page` lazy chunk. Live end-to-end
  against the running API: two bank accounts, a deposit, a withdrawal, and a transfer between them,
  each posting a correctly-balanced Journal Entry, with the Trial Balance still balancing afterward.
- Browser click-through not attempted, same environment reason as the last thirteen slices.
- Cash/Bank's own next candidates: Bank Reconciliation (§34, matching a bank statement against these
  transactions -- the highest-value follow-up now that the ledger exists), Petty Cash (§29, a
  simpler self-contained fund/custodian/replenishment cycle), or returning to Step 10 (Inventory)
  once that module's own ownership/coordination question is resolved with the team. Final choice
  deferred to next session.

### 2026-08-26 (continued)
- Took the highest-value follow-up from directly above: Bank Reconciliation (§34), now that the
  Bank Accounts ledger from the previous slice has real transactions worth matching against a
  statement. Scoped to one-to-one manual matching plus the standard adjusted-balance formula --
  left one-to-many matching, automatic/suggested matching, and Bank Statement Import as documented
  follow-ups; see the vertical-slice section above for the full detail and verification.
- Reused two established patterns rather than inventing new ones: `BankReconciliation`/
  `BankStatementLine`'s parent/child shape mirrors `CustomerPayment`/`Allocations` exactly (same EF
  Added-vs-Modified workaround included), and the balance computation mirrors
  `GetArReconciliationQueryHandler`'s materialize-then-aggregate GL-balance pattern.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 619/619 -- 14 new; Application
  565/565 -- 17 new, including two that build a real GL history and assert the exact adjusted-balance
  arithmetic, one reconciling to zero and one deliberately not). Migration `AddBankReconciliations`
  applied to the live database. `nx run his-billing:build:development` clean, new
  `bank-reconciliation-page` lazy chunk. Live end-to-end against the running API: a fresh bank
  account with three transactions (two on the statement, one deliberately left off as
  outstanding/in-transit) reconciled to a confirmed $0.00 difference, with the one held-back
  transaction correctly surfacing as the outstanding item; also confirmed live that re-matching an
  already-matched transaction 409s, that completing a session with a matched difference succeeds,
  and that mutating a Completed session's lines correctly 400s.
- Browser click-through not attempted, same environment reason as the last fourteen slices.
- Cash/Bank's own next candidates: Petty Cash (§29, a simpler self-contained fund/custodian/
  replenishment cycle, no reconciliation-style matching needed), one-to-many/many-to-one matching on
  top of this slice's foundation, Cheques (§33), or returning to Step 10 (Inventory) once that
  module's ownership/coordination question is resolved with the team. Final choice deferred to next
  session.

### 2026-08-26 (continued)
- Took Petty Cash (§29) from Cash/Bank's own next-candidates list -- a simpler, self-contained
  fund/custodian/replenishment cycle needing no reconciliation-style matching, unlike Bank
  Reconciliation's own follow-ups (one-to-many matching, Cheques) which build on top of it instead
  of standing alone.
  Modeled it as a real imprest system rather than posting every expense immediately: an Expense
  voucher reduces the fund's derived balance right away (the cash really did leave the box) but
  posts nothing to the GL until a Replenishment reimburses it, grouped by expense account -- the
  same deferred-posting shape a real petty cash box works under in practice, and the one genuinely
  new design decision this slice needed (everything else reused `BankAccount`/`BankTransaction`'s
  established subledger-over-a-GL-account shape directly).
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 635/635 -- 16 new; Application
  576/576 -- 11 new, including one integration test that walks the entire Fund/Expense/Replenish/
  Expense/blocked-Settle/Replenish/Settle cycle through the real handlers and checks the exact
  Journal Entry lines at each step). Migration `AddPettyCash` applied to the live database. `nx run
  his-billing:build:development` clean, new `petty-cash-page` lazy chunk. Live end-to-end against
  the running API: funded a fresh fund with $500, recorded two vouchers against two different
  expense accounts, replenished (confirmed the resulting Journal Entry groups them into exactly two
  debit lines), a third voucher correctly blocked Settlement until reimbursed, then a final
  Replenish and Settle brought the fund to exactly $0.00 and `Inactive` -- cross-checked against a
  still-balancing Trial Balance.
- Browser click-through not attempted, same environment reason as the last fifteen slices.
- Cash/Bank's own remaining candidates: one-to-many/many-to-one bank matching (builds on the
  existing Bank Reconciliation foundation), Cheques (§33, its own lifecycle -- Issued/Deposited/
  Cleared/Bounced), Treasury/Cash Forecasting (§32), or returning to Step 10 (Inventory) once that
  module's ownership/coordination question is resolved with the team. Final choice deferred to next
  session.

### 2026-08-27
- Took Cheques (§33) from Cash/Bank's own next-candidates list -- a self-contained lifecycle of its
  own (Recorded/Deposited/Cleared/Bounced/Cancelled) rather than a workflow layered on top of Bank
  Reconciliation or Petty Cash's existing foundations.
  Reused the third instance of this session's now-familiar "post immediately vs. defer until the
  real event" pattern: an Outgoing cheque posts at issuance (like a Bank Withdrawal); an Incoming
  one stays unposted until actually Deposited (like a Petty Cash Expense). Modeled both directions
  as one entity with one shared status enum rather than two parallel state machines --
  `JournalEntryId`'s presence is the single source of truth for whether a cheque has reached the GL
  yet, letting `Clear`/`Bounce` share logic across directions and `Cancel` branch on one runtime
  check instead of needing two separate methods.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 655/655 -- 20 new; Application
  586/586 -- 10 new, covering both directions' full lifecycle through the real handlers). Along the
  way, hit and fixed a test-only EF identity-map conflict from reusing one `DbContext` across
  several sequential handler calls with no HTTP-request boundary to give each its own context --
  fixed by clearing the change tracker between steps in the test, no production implication.
  Migration `AddCheques` applied to the live database. `nx run his-billing:build:development` clean,
  new `cheque-page` lazy chunk. Live end-to-end against the running API: issued an outgoing cheque
  (confirmed immediate posting), recorded an incoming one (confirmed zero GL impact until
  deposited), then deposited it and bounced the outgoing one -- confirmed the reversal entry and
  that the Trial Balance still balanced exactly afterward (23,615.00 = 23,615.00).
- Browser click-through not attempted, same environment reason as the last sixteen slices.
- Cash/Bank's own remaining candidates: Treasury/Cash Forecasting (§32), one-to-many/many-to-one
  bank matching (a Bank Reconciliation follow-up), Bank Statement Import (§35), or returning to
  Step 10 (Inventory) once that module's ownership/coordination question is resolved with the team.
  With Bank Accounts, Bank Reconciliation, Petty Cash, and Cheques all now built, Cash/Bank's core
  surface is reasonably complete -- the remaining items are each smaller, more specialized
  follow-ups rather than foundational gaps. Final choice deferred to next session.

### 2026-08-27 (continued)
- With Cash/Bank's core surface reasonably complete after four slices (Bank Accounts, Bank
  Reconciliation, Petty Cash, Cheques) and its own remaining candidates now smaller/more
  specialized, reassessed rather than mechanically continuing deeper into Cash/Bank -- checked
  Steps 11 (Sales) and 12 (Purchasing), both "Not Started," and found their headline workflows
  (Quotation→Sales Order→Reservation→Delivery, Purchase Request→RFQ→PO→Goods Receipt) all need real
  Inventory *write* integration (stock reservation, goods movement), the exact concern that pushed
  Step 10 (Inventory) itself off the table earlier this session. Price Lists (§17-18) stood out as
  Sales's one piece reachable without that dependency -- a read-only reference to Inventory's own
  `Item` by id, not a change to Inventory's code.
- Confirmed live that the read-only cross-module reference is genuinely low-risk the way reasoned:
  the generated migration added a clean cross-schema FK with zero changes to Inventory's own
  migration history, and `IApplicationDbContext` already exposed `Item` (every module shares one
  context), so no new wiring was needed at all.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 672/672 -- 17 new; Application
  601/601 -- 15 new, including eight tests proving the exact tier-resolution arithmetic across a
  realistic four-tier price list -- base, two bulk tiers, and a date-bounded promotion -- the same
  "prove it for real" bar this session's other resolution-shaped handlers set). Migration
  `AddPriceLists` applied to the live database. `nx run his-billing:build:development` clean, new
  `price-list-page` lazy chunk. Live end-to-end against the running API: created Inventory's first
  ever Item via its own existing, unmodified API (proving the read-only reference actually works
  against real data, not just a unit test), then a two-tier price list, and confirmed quantity 1
  resolves to the base price while quantity 15 resolves to the bulk discount.
- Browser click-through not attempted, same environment reason as the last seventeen slices.
- Sales's own remaining candidates all need the Inventory write-path (Quotation/Sales Order/
  Reservation/Delivery, Sales Returns) except Sales Representatives/Commission (§19, its own
  self-contained HR-adjacent piece -- salesperson/team/territory/commission tracking, no Inventory
  dependency). Also still open: Cash/Bank's smaller remaining candidates (Treasury/Forecasting,
  one-to-many bank matching, Bank Statement Import), Purchasing's own price-list-shaped analog if
  one exists in the spec, or returning to Step 10 (Inventory) once ownership is resolved with the
  team. Final choice deferred to next session.

### 2026-08-27 (continued)
- Also fixed a real bug reported live (not part of the roadmap): the his-billing dev server on
  port 4202 turned out to be a leftover static `http-server` pointed at a stale `dist/his-billing`
  build with no `/billing/` base-path awareness -- every asset request 404'd internally and fell
  back to serving `index.html`, which is why the app showed a white screen. Not the sandboxed
  browser tool's already-documented dynamic-import limitation this time; a real, user-facing
  regression. Fixed by stopping that process and starting the real `nx run his-billing:serve`
  Angular dev server instead, verified directly with curl (`/billing/main.js` now returns actual
  JavaScript, not HTML) both hitting the app server directly and through the dev-proxy.
- Took Sales Representatives (§19) next, per Price Lists' own flagged follow-up -- like Price Lists,
  reachable without Inventory write integration since attribution is a pure tag on a `SalesInvoice`
  a Billing feature already owns.
  Assigned a salesperson to an invoice as a separate command rather than a `SalesInvoice.Create`
  parameter specifically to avoid touching that constructor's 14 existing call sites -- the same
  reasoning `Account.Reclassify` already established for Cash Flow classification, reused directly.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 684/684 -- 12 new; Application
  611/611 -- 10 new, including one that builds a realistic eight-invoice mix across every status and
  asserts the exact revenue/commission sum, proving each excluded case -- Draft, Voided, Cancelled,
  unattributed, wrong fiscal period -- is excluded for the right reason). Migration `AddSalespeople`
  applied to the live database. `nx run his-billing:build:development` clean, new
  `salesperson-list-page` lazy chunk, plus an inline picker on the existing Sales Invoices page.
  Live end-to-end against the running API: created a salesperson at 10% commission, assigned and
  posted a real $1,000 invoice, confirmed performance showed exactly 1,000 revenue / 100 commission,
  then cleared the assignment and confirmed it dropped back to zero.
- Browser click-through not attempted, same environment reason as the last eighteen slices.
- Sales's own remaining candidates (Sales Team/Territory, Commission Rules, Sales Targets, Gross
  Profit by Salesperson) are each smaller follow-ups rather than foundational gaps, similar to where
  Cash/Bank ended up after four slices. Also still open: Cash/Bank's own smaller remaining
  candidates, Purchasing's own price-list-shaped or commission-shaped analogs if the spec has one,
  or returning to Step 10 (Inventory) once ownership is resolved with the team. Final choice
  deferred to next session.

### 2026-08-27 (continued)
- Pivoted to a brand-new module rather than another Sales/Cash-Bank follow-up: Fixed Assets
  (§36-38), chosen specifically because it has zero dependency on Inventory or on invoice line
  items, continuing this session's running strategy of avoiding any change to Inventory's own write
  path while another branch owns it.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Fixed Assets"
  above): `FixedAsset`/`DepreciationEntry` domain entities, EF configuration, Create/RunDepreciation/
  Dispose commands, List/ListDepreciationEntries queries, `FixedAssetsController`, two new
  permissions, domain + Application test coverage, the `AddFixedAssets` migration, and a new
  `fixed-asset-list.page` frontend screen wired into routing and the Billing nav.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 703/703 -- 19 new; Application
  614/614 -- 3 new, including a full lifecycle test proving the exact depreciation arithmetic
  across nine monthly runs -- with the final run's clamp to the residual value -- through to
  disposal). Migration applied to the live database, confirmed clean via
  `has-pending-model-changes`. `nx run his-billing:build:production` clean. Live end-to-end against
  the running API: created the three GL accounts the feature needs, registered a real asset, ran two
  real depreciation periods, disposed it, and cross-checked the Trial Balance stayed balanced both
  mid-cycle and after disposal -- then confirmed the identical figures rendering correctly in a real
  browser session at `localhost:8090/billing/fixed-assets` after logging in as `admin`, which also
  incidentally re-confirmed the dev-server bug fixed earlier this session holds (no white screen).
- Next: no specific slice chosen yet -- candidates remain Sales's own follow-ups (Sales Team/
  Territory, Commission Rules, Sales Targets), Cash/Bank's smaller remaining pieces (Treasury/
  Forecasting, one-to-many bank matching, Bank Statement Import), Purchasing (still Not Started, no
  price-list/commission analog built yet), Fixed Assets' own flagged follow-ups (Sale/Revaluation/
  Impairment disposal types), or Step 10 (Inventory) once ownership is resolved with the team.

### 2026-08-27 (continued further)
- Merged 122 commits from `origin/main` into this branch (Workflow platform, EMR worklists, HR/
  Inventory i18n work, nginx fixes, and more from other actively-developed branches) at the user's
  request. Resolved 4 conflicts, all additive (both branches adding new DbSets/permissions/
  navigation entries to the same shared files): `IApplicationDbContext.cs`, `ApplicationDbContext.cs`,
  `ApplicationDbContextModelSnapshot.cs`, `IdentitySeeder.cs`. Verified the merge itself: `dotnet
  build` clean, `has-pending-model-changes` confirmed the hand-merged snapshot was correct,
  `dotnet test` clean (Domain 824/824, Application 864/864 -- both grew from main's own new tests
  folding in). Frontend needed `npm install` to pick up new dependencies main added
  (`@ngx-translate/*`, `chart.js`); `nx build his-billing` then built clean.
- Took Budget (§51-54) next -- a fresh module pivot for the same reason Fixed Assets was: no
  dependency on Inventory or invoice line items, continuing the running risk-avoidance strategy
  around Inventory's write path.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Budget" above):
  `Budget`/`BudgetLine` domain entities (monthly grain, Original version only), EF configuration
  (two filtered unique indexes for the nullable Cost Center scope), CreateBudget/AddBudgetLine
  commands, ListBudgets/ListBudgetLines/GetBudgetVsActual queries (the last reusing the existing
  `PeriodToDateActivity.ResolvePeriodAsync` period-resolution logic other Financial Statements
  already share), `BudgetsController`, two new permissions, domain + Application test coverage, the
  `AddBudgets` migration, and a new `budget-list.page` frontend screen wired into routing and nav.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 835/835 -- 11 new; Application
  870/870 -- 6 new, including a full lifecycle test posting real Journal Entries and proving the
  exact budgeted-to-date/actual-to-date/variance arithmetic for both a single period and a
  cumulative two-period view, plus a same-account-different-cost-centers test proving independent
  reporting). Migration applied to the live database, confirmed clean via
  `has-pending-model-changes`. `nx run his-billing:build:production` clean. Live end-to-end against
  the running API: created a real budget with three lines across two periods and two accounts (one
  Cost-Center-tagged), posted real Journal Entries for actual spend, and confirmed Budget vs Actual
  returned the exact expected figures -- then confirmed the same numbers rendering correctly in a
  real browser session at `localhost:8090/billing/budgets` after logging in as `admin`.
- Hit and fixed a second real (not sandbox-limitation) dev-server bug this session: the already-
  running `his-billing:serve` process didn't pick up the brand-new `/budgets` route into its
  compiled router config after an ordinary file edit, throwing `NG04002: Cannot match any routes`
  in the browser until the dev server process itself was restarted. See the vertical-slice section
  above for the detail worth remembering next time a new top-level route is added.
- User asked for a completion-percentage estimate against the full 237-section spec at this point;
  answered directly in conversation rather than in this tracker, since it's a point-in-time
  judgment call, not a durable fact about what's built.
- Next: same open candidates as before this entry -- Sales's own follow-ups, Cash/Bank's remaining
  pieces, Purchasing (still Not Started), Tax (still Not Started), Fixed Assets' and Budget's own
  flagged follow-ups, or Step 10 (Inventory) once ownership is resolved.

### 2026-08-28
- Took Tax (§39-41) next -- Phase 3's third module, chosen for the same reason Fixed Assets and
  Budget were: no dependency on Inventory. Deliberately also kept it independent of Sales/Purchase
  Invoices (neither has line items or a tax field yet) rather than touching those already-tested
  handlers, recording tax transactions standalone instead -- see the vertical-slice section above
  for the full reasoning.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Tax" above):
  `TaxCode`/`TaxTransaction` domain entities, EF configuration, CreateTaxCode/SetTaxCodeActive/
  RecordTaxTransaction commands, ListTaxCodes/ListTaxTransactions/GetTaxSummary queries,
  `TaxCodesController`/`TaxTransactionsController`, four new permissions, domain + Application test
  coverage, the `AddTax` migration, and a new `tax-list.page` frontend screen wired into routing
  and nav.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 853/853 -- 18 new; Application
  875/875 -- 5 new, including a full lifecycle test posting real Output and Input tax Journal
  Entries and proving the exact Tax Summary arithmetic for both a single period and a cumulative
  two-period view). Migration applied to the live database, confirmed clean via
  `has-pending-model-changes`. `nx run his-billing:build:production` clean. Live end-to-end against
  the running API: created VAT Payable/Receivable accounts, a real 15% tax code, and three real tax
  transactions across two periods, confirmed the Tax Summary matched exactly (150/60/90 then
  195/60/135 cumulative), confirmed deactivating/reactivating the tax code correctly blocked/
  unblocked further recording, and the Trial Balance stayed balanced throughout -- then confirmed
  the same data rendering correctly in a real browser session at `localhost:8090/billing/tax`.
  Proactively restarted both dev servers before verifying, applying the lesson logged after the
  Budget slice about new routes needing a restart.
- Next: no specific slice chosen yet -- candidates remain Sales's own follow-ups, Cash/Bank's
  remaining pieces, Purchasing (still Not Started), Fixed Assets'/Budget's/Tax's own flagged
  follow-ups (Tax Reconciliation in particular, now that a real Tax module exists to reconcile),
  or Step 10 (Inventory) once ownership is resolved with the team.

### 2026-08-28 (continued)
- While pushing the Tax slice, found `origin/billing-financial-core-domain-model` had diverged by
  108 commits -- someone else had merged `main` into the shared branch in the meantime (bringing in
  roughly a hundred commits of HR/EMR/Inventory work from other sessions). Merged that into the
  local branch. Most conflicts were the same additive DbSet-property pattern already handled once
  this session, but `ApplicationDbContextModelSnapshot.cs` itself hit a much harder one this time --
  7 separate regions where my Tax entity blocks and origin's own new entity blocks (from its own
  much larger merge) landed at overlapping insertion points, badly interleaved by git's line-level
  diff. Rather than risk a bad hand-splice across a 24,000-line generated file, resolved it with an
  EF-native technique instead: accepted origin's snapshot wholesale as a buildable placeholder,
  generated a throwaway EF migration to force a full, correct regeneration of the snapshot from the
  live code model, kept only the regenerated snapshot file, and deleted the throwaway migration's
  two files (the real `AddTax` migration already covers that same table creation on its own).
  `has-pending-model-changes` confirmed the result was correct.
- Caught a mistake of my own right after: the first merge commit had staged the snapshot *before*
  running that regeneration step, so the commit that was supposed to close out the merge actually
  shipped the stale, pre-Tax snapshot. `git status` showing an unexpected 160-line diff against a
  commit that was supposed to be clean is what surfaced it. Fixed with a small follow-up commit and
  re-verified `has-pending-model-changes` clean before moving on -- worth remembering: after any
  "regenerate a file via a side-channel tool" fix mid-merge, re-stage and re-diff before trusting
  the commit, don't assume the first `git add` is still valid.
- Verified Domain 996/996 and Application 1035/1035 after the full merge (both grew from main's own
  test additions), applied every newly-arrived migration to the local dev database, and reran a
  live smoke test confirming the Tax data recorded earlier in the session survived the whole
  merge/migrate/restart cycle intact.
- Took Tax Reconciliation next -- the one gap the Tax slice's own "Not part of this slice" note had
  flagged, and a natural, small, same-day follow-up once a real Tax module existed to reconcile
  against. See "Vertical slice done end-to-end: Tax Reconciliation" above for the full build.
- Verified for real: `dotnet build`/`dotnet test` clean (Application 1037/1037 -- 2 new). No
  migration needed. `nx run his-billing:build:production` clean. Live end-to-end against the
  running API: confirmed the existing live tax transactions reconciled with exactly zero
  difference, then deliberately posted a manual Journal Entry straight against VAT Payable
  (bypassing Record Tax Transaction) and confirmed the reconciliation immediately caught the exact
  10.00 discrepancy it caused -- reversed that entry afterward and confirmed a clean zero
  difference again, rather than leaving a misleading permanent-looking error in the live demo data.
  Proactively restarted both dev servers before verifying (the same new-route lesson from the
  Budget/Tax slices).
- Next: no specific slice chosen yet -- candidates remain Sales's own follow-ups, Cash/Bank's
  remaining pieces, Purchasing (still Not Started), Fixed Assets'/Budget's own flagged follow-ups,
  or Step 10 (Inventory) once ownership is resolved with the team.

### 2026-08-28 (continued)
- Took Bank Statement Import next -- picked over Cash/Bank's other two open gaps (one-to-many bank
  matching, Treasury/Forecasting) because it reuses existing domain validation directly rather than
  needing new matching or forecasting logic of its own, and spec §35 explicitly calls for "a parser
  designed to be extensible," giving a clear, well-scoped interface to build.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Bank Statement
  Import" above): `IBankStatementParser`/`CsvBankStatementParser`, `ImportBankStatementLinesCommand`
  (reusing `BankReconciliation.AddStatementLine` per row, all-or-nothing), a new controller
  endpoint, domain + Application test coverage, and a CSV file-upload control added to the
  existing Bank Reconciliation frontend page.
- Verified for real: `dotnet build`/`dotnet test` clean (Application 1049/1049 -- 12 new). No
  migration needed. `nx run his-billing:build:production` clean. Live end-to-end against the
  running API: started a real reconciliation session, imported a real 3-row CSV and confirmed
  every line landed with the exact right signed amounts, then confirmed a second import containing
  one malformed row was rejected with a precise row-numbered error and left the line count
  completely unchanged -- proving the all-or-nothing behavior for real. Browser click-through
  attempted but blocked by an unrelated Browser-pane compositing failure in the tool itself
  (screenshots timed out consistently, including in a fresh tab); confirmed the page's real
  content was still reachable and error-free via direct DOM text extraction instead.
- Next: no specific slice chosen yet -- candidates remain Sales's own follow-ups, Cash/Bank's
  remaining two gaps (one-to-many bank matching, Treasury/Cash Forecasting), Purchasing (still Not
  Started), Fixed Assets'/Budget's own flagged follow-ups, or Step 10 (Inventory) once ownership is
  resolved with the team.

### 2026-08-28 (continued further)
- Took Sales Targets next -- one of Sales Representatives' own three flagged follow-ups (Team/
  Territory, Commission Rules, Sales Targets), picked because it reuses
  `GetSalespersonPerformanceQueryHandler`'s exact revenue-exclusion rules almost verbatim rather
  than needing new dimension modeling.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Sales Targets"
  above): `SalesTarget` domain entity (same single-period grain as Performance, deliberately),
  EF configuration (a unique index backstopping one-target-per-salesperson-per-period),
  CreateSalesTarget command, ListSalesTargets/GetTargetAchievement queries, two new endpoints on
  the existing `SalespeopleController`, domain + Application test coverage, the `AddSalesTargets`
  migration, and a Set Sales Target / Sales Targets / Target Achievement UI added to the existing
  Salespeople frontend page.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 1001/1001 -- 5 new; Application
  1054/1054 -- 5 new, including a full lifecycle test reusing the same realistic invoice mix
  `GetSalespersonPerformanceQueryHandlerTests` already proved, confirming Target Achievement
  excludes exactly the right invoices too). Migration applied to the live database, confirmed
  clean via `has-pending-model-changes`. `nx run his-billing:build:production` clean. Live
  end-to-end against the running API: set a real target, confirmed 0% achievement against genuine
  zero revenue, posted a real invoice and confirmed achievement recalculated to exactly 130%,
  confirmed a duplicate target was correctly rejected, and the Trial Balance stayed balanced
  throughout -- then confirmed the same figures rendering correctly in a real browser session,
  with full interactive click-through working again (the Browser-pane compositing issue from the
  previous slice had resolved itself).
- Next: no specific slice chosen yet -- candidates remain Sales's own remaining two follow-ups
  (Sales Team/Territory, Commission Rules), Cash/Bank's remaining two gaps (one-to-many bank
  matching, Treasury/Cash Forecasting), Purchasing (still Not Started), Fixed Assets'/Budget's/
  Tax's own flagged follow-ups, or Step 10 (Inventory) once ownership is resolved with the team.

### 2026-08-28 (continued once more)
- Took Commission Rules next -- the last of Sales Representatives' own three flagged follow-ups,
  after Sales Targets earlier this same session. Reuses `GetItemPriceQueryHandler`'s own
  "highest qualifying tier wins" resolution (already established for Price Lists) for revenue-based
  commission tiers instead of a new rule, and is purely additive: a salesperson with no rules keeps
  their existing flat-rate behavior completely unchanged.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Commission Rules"
  above): `CommissionRule` domain entity, EF configuration (a unique index on
  `(SalespersonId, MinimumRevenue)`), `CreateCommissionRule` command, `ListCommissionRules` query,
  extended `GetSalespersonPerformanceQueryHandler` to resolve the highest-qualifying tier (falling
  back to the flat rate), two new endpoints on the existing `SalespeopleController`, domain +
  Application test coverage, the `AddCommissionRules` migration, and an Add/List Commission Rules
  UI added to the existing Salespeople frontend page.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 1007/1007 -- 6 new; Application
  1058/1058 -- 4 new), plus re-ran the pre-existing `GetSalespersonPerformanceQueryHandlerTests`
  suite unmodified to prove zero regressions in the no-rules case. Migration applied to the live
  database, confirmed clean via `has-pending-model-changes`. `nx run his-billing:build:production`
  clean. Live end-to-end against the running API: confirmed a real salesperson's flat-rate
  commission (650 revenue @ flat 10% = 65), added two real tiers (8% from 0, 15% from 500), and
  confirmed Performance immediately recalculated to 97.50 (the 15% tier on the whole 650 revenue,
  not a blended split) -- also confirmed a duplicate-threshold rule was correctly rejected. No GL
  posting involved in this slice at all, so no Trial Balance check was needed. Confirmed the same
  figures rendering correctly in a real browser session.
- Next: no specific slice chosen yet -- candidates remain Sales Team/Territory (the one remaining
  Sales Representatives follow-up), Cash/Bank's remaining two gaps (one-to-many bank matching,
  Treasury/Cash Forecasting), Purchasing (still Not Started), Fixed Assets'/Budget's/Tax's own
  flagged follow-ups, or Step 10 (Inventory) once ownership is resolved with the team.

### 2026-08-28 (continued yet again)
- Took Sales Territory next -- the last of Sales Representatives' own three flagged follow-ups
  (Sales Targets and Commission Rules already done earlier this same session), deliberately scoping
  out Sales Team (§19's other listed dimension) as its own separate, documented follow-up rather
  than bundling both into one turn.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Sales Territory"
  above): `SalesTerritory` domain entity, `Salesperson.SalesTerritoryId` nullable FK +
  `AssignTerritory`, EF configuration (a unique index on `SalesTerritories.Code`),
  `CreateSalesTerritory`/`SetSalesTerritoryActive`/`AssignSalespersonToTerritory` commands,
  `ListSalesTerritories`/`GetTerritoryPerformance` queries (the latter summing the same
  Posted/PartiallyPaid/Paid revenue rule `GetSalespersonPerformanceQueryHandler` already uses,
  across every salesperson in the territory), a new `SalesTerritoriesController` plus an
  `AssignTerritory` endpoint on the existing `SalespeopleController`, domain + Application test
  coverage, the `AddSalesTerritories` migration, and a new Sales Territories page (new top-level
  route) plus a Territory column/assignment dropdown added to the existing Salespeople page.
- Verified for real: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain
  1015/1015 (9 new), Application 1063/1063 (5 new, including a lifecycle test with a third
  salesperson deliberately left outside the territory to prove the rollup excludes them). Migration
  applied to the live database, confirmed clean via `has-pending-model-changes`.
  `nx run his-billing:build:production` clean; restarted both the backend and the
  `his-billing:serve` dev server (new top-level route -- the established lesson from the Sales
  Targets slice). Live end-to-end against the running API: created a real territory, two real
  salespeople assigned to it, posted two real invoices (600 + 400), confirmed the rollup returned
  exactly `salespersonCount: 2, invoiceCount: 2, revenue: 1000`; voided both invoices and confirmed
  the rollup recalculated to zero revenue/invoices while the salesperson count correctly stayed at
  2; then deactivated both test salespeople and the test territory as cleanup. Confirmed the same
  end state -- the deactivated territory with "Activate" available, and the Territory
  column/assignment card on the Salespeople page -- rendering correctly in a real browser session
  through the shell's `/billing` proxy at `localhost:8090`.
- This closes out every flagged Sales Representatives follow-up except Sales Team (still open) and
  Gross Profit by Salesperson (blocked on Inventory Valuation).
- Next: no specific slice chosen yet -- candidates remain Sales Team (the one remaining Sales
  Representatives follow-up), Cash/Bank's remaining two gaps (one-to-many bank matching,
  Treasury/Cash Forecasting), Purchasing (still Not Started), Fixed Assets'/Budget's/Tax's own
  flagged follow-ups, or Step 10 (Inventory) once ownership is resolved with the team.

### 2026-08-28 (continued a further time)
- Took Sales Team next -- the very last item Sales Representatives' own roadmap note had open
  besides Gross Profit by Salesperson (blocked on Inventory Valuation). Checked the spec text
  directly first (§19 is a flat, unelaborated bullet list -- "Sales Team" and "Sales Territory" are
  two bare line items with no sub-detail distinguishing them, no hierarchy language anywhere), so
  this slice is a deliberate structural clone of the Sales Territory slice built earlier this same
  session: same flat entity shape, same after-the-fact assignment, same rollup query -- a second,
  independent grouping dimension, not a replacement for or a child of Territory.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Sales Team" above):
  `SalesTeam` domain entity, `Salesperson.SalesTeamId` nullable FK + `AssignTeam` (alongside the
  existing `SalesTerritoryId`/`AssignTerritory`, both independent), EF configuration (a unique index
  on `SalesTeams.Code`), `CreateSalesTeam`/`SetSalesTeamActive`/`AssignSalespersonToTeam` commands,
  `ListSalesTeams`/`GetTeamPerformance` queries (the latter identical in shape to
  `GetTerritoryPerformanceQueryHandler`, just keyed on the team FK instead), a new
  `SalesTeamsController` plus an `AssignTeam` endpoint on the existing `SalespeopleController`,
  domain + Application test coverage, the `AddSalesTeams` migration, and a new Sales Teams page (new
  top-level route) plus a Team column/assignment dropdown added to the existing Salespeople page
  alongside the existing Territory one.
- Verified for real: `dotnet build` clean (0 new warnings). `dotnet test` clean -- Domain 1023/1023
  (8 new), Application 1068/1068 (5 new, including a lifecycle test with a third salesperson
  deliberately left outside the team to prove the rollup excludes them). Migration applied to the
  live database, confirmed clean via `has-pending-model-changes`.
  `nx run his-billing:build:production` clean; restarted both the backend and the
  `his-billing:serve` dev server (new top-level route). Live end-to-end against the running API:
  created a real team, two real salespeople assigned to it (confirmed their territory fields stayed
  null while the team fields populated -- proving the two dimensions really are independent), posted
  two real invoices (700 + 300), confirmed the rollup returned exactly `salespersonCount: 2,
  invoiceCount: 2, revenue: 1000`; voided both invoices and confirmed the rollup recalculated to
  zero; then deactivated both test salespeople and the test team as cleanup. Confirmed the same end
  state -- the deactivated team with "Activate" available, and both the Territory and Team
  columns/assignment cards rendering side by side on the Salespeople page -- in a real browser
  session through the shell's `/billing` proxy at `localhost:8090`.
- This closes every item spec §19 lists except Gross Profit by Salesperson, which stays blocked on
  Inventory Valuation (spec §235.Q) -- Sales Representatives has no other open follow-up left.
- Next: no specific slice chosen yet -- candidates now shift away from Sales entirely: Cash/Bank's
  remaining two gaps (one-to-many bank matching, Treasury/Cash Forecasting), Purchasing (still Not
  Started), Fixed Assets'/Budget's/Tax's own flagged follow-ups, or Step 10 (Inventory) once
  ownership is resolved with the team.

### 2026-08-28 (continued a further time still)
- Weighed the three real remaining candidates before picking: Cash/Bank's one-to-many bank matching
  (extends existing 1:1 matching, real design risk to already-tested behavior), Purchasing (checked
  spec §20-21 directly -- a full Requisition -> RFQ -> Quotation -> PO -> 3-Way-Match pipeline whose
  Goods Receipt step needs Inventory's stock-on-hand write path, the exact thing this session keeps
  deferring), and Fixed Assets' own Sale/Revaluation/Impairment/Transfer/Split/Merge disposal types
  (self-contained, GL-posting on one existing aggregate, no Inventory). Took Fixed Asset Sale --
  smallest blast radius of the three, and the natural first pick among Fixed Assets' own six
  remaining disposal types since it's the next most-used one after Write-Off in practice.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Fixed Assets
  (Sale)" above): a new `SellFixedAssetCommand`/Handler/Validator sitting alongside the untouched
  existing `DisposeFixedAssetCommand`, a Dr/Cr gain-or-loss plug against net book value (one account
  serves both a gain and a loss depending on the sign), a new `/fixed-assets/{id}/sell` endpoint,
  Application test coverage proving every branch (gain/loss/exact-match) still balances, and a new
  Sell Asset form plus Proceeds/Gain-or-Loss account selectors added to the existing Fixed Assets
  page. No new domain method, no migration -- reuses `FixedAsset.MarkDisposed()` and the existing
  `billing:fixed-assets:write` permission.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain unchanged 1023/1023, Application
  1073/1073 -- 5 new). `has-pending-model-changes` confirmed clean (no schema change).
  `nx run his-billing:build:production` clean; only the backend needed restarting (existing route,
  no new page). Live end-to-end against the running API: registered a real asset, depreciated it
  once (NBV 11000), sold it for 13000, confirmed the exact JE (Dr Cash 13000, Dr Accumulated
  Depreciation 1000, Cr Equipment 12000, Cr Gain/Loss 2000, balanced 14000/14000) and the asset
  flipping to Disposed, then reversed the JE as cleanup and confirmed the gain/loss account net back
  to zero on the Trial Balance. Confirmed the new toolbar selectors and page copy rendering
  correctly in a real browser session.
- Next: no specific slice chosen yet -- candidates remain Fixed Assets' own further disposal types
  (Revaluation/Impairment/Transfer/Split/Merge), Cash/Bank's remaining two gaps (one-to-many bank
  matching, Treasury/Cash Forecasting), Purchasing (still Not Started, blocked on Inventory for its
  Goods Receipt step), Budget's/Tax's own flagged follow-ups, or Step 10 (Inventory) once ownership
  is resolved with the team.

### 2026-08-28 (continued a further time yet again)
- Took Fixed Asset Impairment next -- the next of Fixed Assets' own remaining §37 items after Sale.
  A one-off write-down distinct from both the systematic depreciation charge and a disposal (the
  asset stays Active); shares the asset's existing Accumulated Depreciation account rather than
  adding a second contra-asset FK, keeping `FixedAsset` itself unchanged.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Fixed Assets
  (Impairment)" above): a new `AssetImpairment` entity mirroring `DepreciationEntry`'s own shape,
  `RecordAssetImpairment` command + `ListAssetImpairments` query, and updates to three existing
  handlers (`RunDepreciation`'s own remaining-depreciable clamp, and `Dispose`/`Sell`'s combined
  write-off amount) so impairment is honored everywhere net book value is computed rather than
  living in its own silo. New endpoints on the existing `FixedAssetsController`, domain + Application
  test coverage, the `AddAssetImpairments` migration, and an Impairment Loss account selector plus
  Impairment Ledger/Record Impairment cards added to the existing Fixed Assets page.
- Found and fixed a real bug live while building this: the impairment command's return value was
  mislabeled the same way `RunDepreciationCommandHandler` already was -- returning the ledger row's
  own id under a response field named `journalEntryId`, so looking the entry up by that id 404'd.
  Fixed it here and locked it in with a test; flagged the identical pre-existing `RunDepreciation`
  bug as a separate follow-up task rather than expanding this slice's scope to fix it too (confirmed
  live that it has the exact same symptom).
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 1028/1028 -- 5 new; Application
  1079/1079 -- 6 new), plus the pre-existing Dispose/Sale lifecycle tests re-ran unmodified to
  confirm zero regressions with impairment defaulting to zero. Migration applied to the live
  database, confirmed clean via `has-pending-model-changes`. `nx run his-billing:build:production`
  clean; only the backend needed restarting. Live end-to-end against the running API: registered a
  real asset, depreciated it once (NBV 11000), recorded two real impairments (4000 then 500,
  NBV stepping down to 7000 then 6500 exactly), confirmed the fixed bug by resolving the second
  impairment's own `journalEntryId` response, disposed the asset and confirmed the combined write-off
  (Dr Accumulated Depreciation 5500 = depreciation + impairment combined, Dr Loss on Disposal 6500,
  Cr Equipment 12000, balanced) -- then reversed all four journal entries as cleanup. Confirmed the
  Impairment Ledger rendering the asset's real history correctly in a real browser session.
- Next: no specific slice chosen yet -- candidates remain Fixed Assets' own remaining §37 items
  (Revaluation/Transfer/Split/Merge), Cash/Bank's remaining two gaps (one-to-many bank matching,
  Treasury/Cash Forecasting), Purchasing (still Not Started, blocked on Inventory for its Goods
  Receipt step), Budget's/Tax's own flagged follow-ups, the flagged `RunDepreciation` journalEntryId
  bug fix (already spun off as its own task), or Step 10 (Inventory) once ownership is resolved with
  the team.

### 2026-08-28 (continued once more still)
- Pivoted back to Cash/Bank after three Fixed Assets slices in a row, choosing between its two
  standing gaps by checking each one's real cost first: one-to-many bank matching means replacing
  `BankStatementLine`'s single-FK matching model with a join entity, touching the already-tested
  Match/Unmatch handlers and adjusted-balance formula; Treasury/Cash Forecasting (spec §32, nine bare
  bullets with no data-model hints) is purely additive queries over data already modeled. Took Cash
  Forecast for the zero regression risk.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Cash Forecast
  (Treasury)" above): a single `GetCashForecastQuery`/Handler covering all nine §32 bullets --
  current cash position summed from every active bank account's own GL-derived book balance (reusing
  `GetBankReconciliationQueryHandler`'s own balance-derivation logic), open Sales/Purchase Invoice
  balances bucketed by days until due (a structural mirror of `GetArAgingReportQueryHandler`'s own
  backward-looking buckets, just facing forward), and a 30/60/90-day running projected position. New
  endpoint on the existing `ReportsController`, Application test coverage, and a new Cash Forecast
  page (new top-level route) with a cash-position summary, a per-bank-account table, and a scheduled
  receipts/payments/net-cash-flow bucket table.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain unchanged 1028/1028; Application
  1081/1081 -- 2 new). No migration needed (pure read-side query, no new entities); confirmed clean
  via `has-pending-model-changes` anyway. `nx run his-billing:build:production` clean; restarted both
  the backend and the `his-billing:serve` dev server (new top-level route). Live end-to-end against
  the running API: the real dev database's current cash position (7510 across three bank accounts)
  cross-checked exactly against those same accounts' own Trial Balance figures, and the 30/60/90-day
  projection (9640) confirmed against the raw open-invoice data. A pure read-only report, so no test
  data needed cleanup. Confirmed the same figures rendering correctly in a real browser session.
- Next: no specific slice chosen yet -- candidates remain Fixed Assets' own remaining §37 items
  (Revaluation/Transfer/Split/Merge), one-to-many bank matching (Cash/Bank's own last standing gap,
  deliberately deferred again this slice), Purchasing (still Not Started, blocked on Inventory for
  its Goods Receipt step), Budget's/Tax's own flagged follow-ups, the flagged `RunDepreciation`
  journalEntryId bug fix (already spun off as its own task), or Step 10 (Inventory) once ownership is
  resolved with the team.

### 2026-08-28 (continued a further time once more)
- Took Fixed Asset Transfer next -- the next of Fixed Assets' own remaining §37 items after Sale and
  Impairment. Deliberately kept it to the simplest version that's still real: just the asset's
  current cost center, assigned after the fact via a one-line domain mutator, no separate transfer-
  history ledger -- since unlike depreciation/impairment, a location change isn't a GL event and has
  no arithmetic needing proof. Structurally the same after-the-fact-dimension pattern
  `Salesperson.SalesTerritoryId`/`SalesTeamId` already established, just applied to `FixedAsset` and
  `CostCenter`.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Fixed Assets
  (Transfer)" above): a new nullable `FixedAsset.CostCenterId` FK (not a new ledger entity), a new
  `TransferFixedAssetCommand`/Handler -- the only Fixed Assets command that never touches
  `JournalEntry` -- a new `/fixed-assets/{id}/cost-center` endpoint, domain + Application test
  coverage, the `AddFixedAssetCostCenter` migration, and a Cost Center column plus a Transfer card
  with a searchable cost-center dropdown added to the existing Fixed Assets page.
- Verified for real: `dotnet build`/`dotnet test` clean (Domain 1031/1031 -- 3 new; Application
  1084/1084 -- 3 new). Migration applied to the live database, confirmed clean via `has-pending-
  model-changes`. `nx run his-billing:build:production` clean; only the backend needed restarting
  (existing route). Live end-to-end against the running API: registered a real asset, assigned it to
  a real cost center, reassigned it to a different one, cleared it back to unassigned, and confirmed
  a nonexistent cost center was correctly rejected -- since Transfer posts nothing to the GL, no
  journal entry needed reversing as cleanup. Confirmed the Cost Center column, the Transfer card, and
  its dropdown (populated with the same real cost centers the API returned) rendering correctly in a
  real browser session.
- Next: no specific slice chosen yet -- candidates remain Fixed Assets' last two §37 items
  (Revaluation, Split/Merge), one-to-many bank matching, Purchasing (still Not Started, blocked on
  Inventory), Budget's/Tax's own flagged follow-ups, the flagged `RunDepreciation` journalEntryId bug
  fix (already spun off as its own task), or Step 10 (Inventory) once ownership is resolved with the
  team.

### 2026-08-28 (continued yet another time)
- Investigated Purchasing (spec §20-21) as the next candidate, having ruled out Fixed Assets'
  remaining §37 items (Revaluation/Split/Merge -- both meaningfully more complex than anything built
  so far, real risk of a half-finished implementation) and reconfirmed one-to-many bank matching's
  regression risk. Research concluded the front half of the pipeline (Requisition through PO
  Approval) needed only a read-only Inventory `Item` reference, the same precedent `PriceListLine`
  already established, and posts nothing to the GL -- so started building a Billing-namespaced
  `PurchaseRequisition` aggregate mirroring `JournalEntry`'s own header+lines+state-machine shape.
- **Discovered mid-build, via a compile-time ambiguous-reference error, that
  `GreenLand.Domain.Entities.Inventory` already has a real, working `PurchaseRequisition`/
  `PurchaseOrder` pipeline** (lines, approval workflow, full CRUD + Submit/Approve/Cancel commands
  under `Features/Inventory/PurchaseOrders`) -- built by a concurrent Inventory-side effort (commit
  `3ce29ee2`, "Add purchase requisitions with a workflow approval boundary", 2026-08-27, the day
  before). The research pass that scoped this slice checked Item/Supplier reference precedent but
  never checked whether Purchasing itself already existed under Inventory -- a real gap.
- Immediately reverted all new Billing.PurchaseRequisition files (domain entities, EF config, DTOs,
  commands, queries, controller, tests) and the three shared files they'd touched
  (`IApplicationDbContext.cs`, `ApplicationDbContext.cs`, `IdentitySeeder.cs`) via `git checkout --`,
  confirmed a clean `git status` and a clean `dotnet build` afterward. Documented the discovery in
  the Purchasing roadmap row above so no future session repeats the same collision.
- Pivoted to the small, well-scoped `RunDepreciation` journalEntryId bug fix flagged two slices ago
  (see "Bug fix: RunDepreciation's own mislabeled journalEntryId response" above) -- confirmed nobody
  else had picked it up yet (`git log` still showed the bug present), fixed it, strengthened the
  existing lifecycle test to lock it in, and verified live against the running API.
- Next: no specific slice chosen yet -- candidates remain Fixed Assets' last two §37 items
  (Revaluation, Split/Merge -- both flagged as meaningfully more complex, may need their own careful
  scoping rather than a quick pick), one-to-many bank matching, Budget's/Tax's own flagged follow-
  ups, or Step 10 (Inventory) once ownership is resolved with the team. Purchasing is now understood
  to already have real work underway on the Inventory side -- any further Billing-side Purchasing
  work should start by reading what Inventory's `PurchaseOrder`/`PurchaseRequisition` pipeline
  already covers, not by assuming Billing needs its own parallel entities.

### 2026-08-28 (continued once again)
- Took Fixed Asset Revaluation next -- the last of Fixed Assets' own remaining §37 items short of
  Split/Merge, despite being flagged as "meaningfully more complex" two slices ago; scoped it down
  to the simplest version that's still real (one shared Revaluation Adjustment account, a direct
  `AcquisitionCost` mutation, no equity-vs-P&L split) rather than the fuller IFRS treatment, which
  brought it back in line with the rest of this session's Fixed Assets slices.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Fixed Assets
  (Revaluation)" above): `FixedAsset.Revalue`, the new `RevaluationEntry` ledger entity,
  `RevalueFixedAssetCommand`/Handler/Validator, `ListRevaluationEntriesQuery`, controller endpoints,
  migration `AddRevaluationEntries`, and a Revaluation Account selector/Revalue action/Revaluation
  Ledger card/Revalue Asset form added to the existing Fixed Assets page. Proved the "zero
  coordination needed" design claim with two dedicated integration tests rather than just asserting
  it in a doc comment.
- Verified live end-to-end against the running API and in a real browser session: created a real
  Revaluation Adjustment GL account, posted a real upward and a real downward revaluation via both
  curl and the actual UI form, confirmed the JE math, the live-recalculated
  `MonthlyDepreciationAmount`/`NetBookValue`, and the Trial Balance cross-check, then reversed all
  test journal entries as cleanup. Full test suite confirmed clean: Domain 1042/1042, Application
  1091/1091.
- Next: no specific slice chosen yet -- candidates remain Fixed Assets' last §37 item (Split/Merge --
  still flagged as meaningfully more complex, may need its own careful scoping), one-to-many bank
  matching, Budget's/Tax's own flagged follow-ups, or Step 10 (Inventory) once ownership is resolved
  with the team, now further informed that real concurrent Purchasing work already exists on the
  Inventory side.

### 2026-08-28 (continued once again further)
- Took Fixed Asset Split next -- properly re-examined rather than deferred a third time. Weighed
  Split/Merge against the other standing candidates (one-to-many bank matching's real regression
  risk to already-tested Match/Unmatch handlers; Budget Control's blast radius across every posting
  handler with no shared posting abstraction to hook it into just once, confirmed by grepping for
  one and finding none; Tax's remaining gaps genuinely blocked on line-item tax on invoices;
  Inventory blocked on team ownership) and concluded Split was worth scoping properly rather than
  deferring again on a now-three-slices-old "meaningfully more complex" label.
- Found the design that makes it both simple and correct: restrict Split to assets with no
  depreciation/impairment/revaluation history yet posted, sidestepping the real hard problem
  (reattributing existing ledger rows, or a new stored field breaking "derive, don't store") rather
  than working around it with a shortcut. With that precondition, Split needed zero new Domain
  methods -- just `FixedAsset.Create` called per part plus the existing `MarkDisposed()`.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Fixed Assets
  (Split)" above): `FixedAsset.SplitFromFixedAssetId` (a one-way lineage FK mirroring
  `JournalEntry.ReversalOfJournalEntryId`), `SplitFixedAssetCommand`/Handler/Validator, migration
  `AddFixedAssetSplitOrigin`, controller endpoint, and a Split row action plus a two-part Split
  Asset form added to the existing Fixed Assets page.
- Verified live end-to-end against the running API and in a real browser session: rejected a
  mismatched-parts split, split a real asset for real (7000 + 5000 against a 12000 original),
  confirmed both children's inherited accounts and lineage FK and the original's Disposed status,
  confirmed a further split was correctly rejected once one child had real depreciation history,
  then reversed that one test journal entry as cleanup. Drove the Split Asset form through a second
  real browser-session split end-to-end. Full test suite confirmed clean: Domain 1044/1044,
  Application 1100/1100.
- This closes every item spec §37 lists except Merge, which the spec itself marks optional ("إذا
  لزم") -- Fixed Assets has no further open §37 item.
- Next: no specific slice chosen yet -- candidates now shift away from Fixed Assets' own disposal
  types entirely: Fixed Asset Merge (optional per spec, low priority), one-to-many bank matching,
  Budget's/Tax's own flagged follow-ups, or Step 10 (Inventory) once ownership is resolved with the
  team.

### 2026-08-28 (continued once again further still)
- Weighed the standing candidates fresh rather than defaulting to the first one listed: one-to-many
  bank matching's regression risk to already-tested Match/Unmatch handlers, Budget Control's blast
  radius (confirmed again by grepping for a shared posting abstraction and finding none), Tax's
  gaps needing line-item tax on invoices first, and Inventory needing team ownership resolved were
  all still genuinely blocked. Fixed Asset Merge -- despite being optional per spec and previously
  deprioritized as "low priority" -- was the only candidate with no real blocker left, precisely
  because Split had already proven the design pattern (a no-history precondition) that makes it
  safe. Took it, choosing a real, cleanly-scoped, low-regression-risk slice over a nominally
  higher-priority one still blocked on real architectural friction.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Fixed Assets
  (Merge)" above): `FixedAsset.MarkMergedInto`/`MergedIntoFixedAssetId` (Split's lineage FK
  mirrored in reverse), `MergeFixedAssetsCommand`/Handler/Validator, migration
  `AddFixedAssetMergeTarget`, a `POST /billing/fixed-assets/merge` endpoint, and a standalone Merge
  Assets card (source-asset dropdowns plus the merged asset's own fields) added to the existing
  Fixed Assets page.
- Verified live end-to-end against the running API and in a real browser session: rejected a
  single-source merge, merged two real assets (7000 + 5000) for real and confirmed the merged
  asset's cost/accounts and both sources' Disposed status and lineage FK, confirmed the
  account-mismatch and history-precondition rejections, then reversed the one test journal entry
  needed as cleanup (Merge itself posts none). Drove the Merge Assets form through a second real
  browser-session merge end-to-end. Full test suite confirmed clean: Domain 1046/1046, Application
  1112/1112.
- This closes every item spec §37 lists, including the optional Merge -- Fixed Assets has no
  further open disposal/adjustment operation of any kind. Only the depreciation-method and
  category/class gaps the very first Fixed Assets slice deliberately excluded remain.
- Next: no specific slice chosen yet -- candidates shift entirely away from Fixed Assets: one-to-many
  bank matching, Budget's/Tax's own flagged follow-ups, or Step 10 (Inventory) once ownership is
  resolved with the team.

### 2026-08-29
- Re-examined one-to-many bank matching fresh rather than deferring on the same old label: confirmed
  it genuinely needs `BankStatementLine.MatchedBankTransactionId`'s single-FK model replaced by a
  join entity, touching the already-tested Match/Unmatch handlers and the adjusted-balance formula's
  outstanding-item detection -- a real, inherent blast radius (unlike Split's, which turned out to
  be avoidable with a precondition), so left it deferred. Budget Control and Tax's gaps were
  reconfirmed genuinely blocked too. Instead of picking from that list, scanned the rest of the
  roadmap table for a self-contained, non-team-blocked gap and found one already flagged in plain
  sight: Reporting's own note that Balance Sheet won't balance until Period-End Closing exists, and
  `CloseFiscalYearCommandHandler` -- already wired end-to-end with a permission, controller route,
  and frontend button -- turned out to be a bare status flip with no test file, never having posted
  spec §117's Revenue/Expense Closing or Retained Earnings Transfer.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Year-End Closing +
  Balance Sheet Current Year Earnings" above): extended `CloseFiscalYearCommand` to post one real
  Closing Journal Entry when needed, and added a computed "Current Year Earnings" line to
  `GetBalanceSheetQueryHandler`'s Equity section that reads correctly whether the year is still Open
  or already Closed with no branching required -- the same live-computed-figure reasoning behind
  Revaluation's own "zero coordination needed" design earlier this session, applied to a report
  instead of a domain entity.
- Verified live end-to-end against the running API and in a real browser session, deliberately using
  an isolated test fiscal year rather than the shared FY2026 every other slice's test data lives in:
  proved the Balance Sheet balanced both before and after a real year-end close, confirmed the exact
  Closing Journal Entry math and the Retained Earnings transfer, confirmed a double-close was
  rejected, and confirmed the real FY2026 (months of real accumulated activity) still rendered a
  correct, balanced Balance Sheet afterward with zero errors. Full test suite confirmed clean:
  Domain 1046/1046 (unchanged), Application 1123/1123.
- Next: no specific slice chosen yet -- candidates remain one-to-many bank matching (still
  regression-risky), Budget's/Tax's own flagged follow-ups (still blocked on prerequisites), Cash
  Flow's own `BeginningCash` gap (flagged this slice, no computed-line fix found for it the way
  Balance Sheet had one), or Step 10 (Inventory) once ownership is resolved with the team.

### 2026-08-29 (continued)
- Looked again at Cash Flow's own `BeginningCash` gap rather than leaving it deferred on last
  slice's own "no clean fix found" note. Re-reading `GetCashFlowStatementQueryHandler` found the
  real issue: its own `endingCash` local was actually "net change in cash within the current fiscal
  year," not a true cumulative balance, because it reused `PeriodToDateActivity`'s deliberately
  within-one-fiscal-year scope -- correct for Revenue/Expense-based reports, wrong for a permanent
  cash balance that must carry forward across fiscal-year boundaries.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Cash Flow's real
  Beginning Cash" above): `ComputeCashBalanceBeforeFiscalYearAsync` sums cash-account activity across
  every fiscal period (any fiscal year) ending before the current one starts; `EndingCash` is now
  `BeginningCash + NetChangeInCash` instead of just the current year's own activity. No stored field,
  no migration.
- Verified live end-to-end using two real fiscal years already present from this session's own
  accumulated work (FY2026 and the earlier Fixed-Asset-slices' "Closing Verification Year"): confirmed
  FY2026's own `EndingCash` (7510.00, genuine accumulated activity from dozens of prior slices)
  exactly matches the later year's `BeginningCash` -- an exact match against real data, not a
  synthetic fixture. Confirmed the same figures in a real browser session. Full test suite confirmed
  clean: Domain 1046/1046 (unchanged), Application 1124/1124.
- Next: no specific slice chosen yet -- candidates remain one-to-many bank matching (still
  regression-risky), Budget's/Tax's own flagged follow-ups (still blocked on prerequisites), widening
  Balance Sheet's own Asset/Liability/Equity accumulation window to since-inception rather than
  since-this-fiscal-year (flagged as a deliberately-deferred follow-up this slice, more invasive than
  today's fix since it touches an already-shipped report's existing lines rather than adding one new
  figure), or Step 10 (Inventory) once ownership is resolved with the team.

### 2026-08-29 (continued further)
- Looked again at the exact gap Cash Flow's own slice had just deferred: widening Balance Sheet's
  Asset/Liability/Equity lines to accumulate since inception rather than resetting at each
  fiscal-year boundary. Added `PeriodToDateActivity.ComputeSinceInceptionAsync` alongside the
  existing (untouched) `ComputeAsync`, so every other report sharing that calculator keeps its
  current, correct fiscal-year-scoped behavior.
- Mid-build, switching Assets/Liabilities/Equity to the new scope surfaced a real, live-caught bug
  before it shipped: the "Current Year Earnings" computed line (added two slices ago) was still
  fiscal-year-scoped, so an *earlier* fiscal year's own unclosed income became invisible to a *later*
  year's Balance Sheet -- confirmed live against this session's own real "Closing Verification Year"
  fiscal year, which genuinely did not balance (7660 vs. 5605) until that line was switched to the
  same since-inception scope too. Built the full vertical slice end-to-end (see "Vertical slice done
  end-to-end: Balance Sheet since-inception" above) with that fix included from the start rather than
  shipped separately.
- Verified live end-to-end: the same "Closing Verification Year" period now balances correctly
  (7660 = 1805 + 5855, Current Year Earnings correctly showing FY2026's own 2055 of unclosed income),
  and confirmed FY2026's own standalone Balance Sheet stayed completely unaffected and self-consistent
  with the later year's view. Full test suite confirmed clean: Domain 1046/1046 (unchanged),
  Application 1126/1126 (2 new).
- Next: no specific slice chosen yet -- candidates remain one-to-many bank matching (still
  regression-risky), Budget's/Tax's own flagged follow-ups (still blocked on prerequisites), the same
  since-inception gap for Trial Balance's/Statement of Changes in Equity's own permanent-account
  lines (flagged this slice, not yet scoped), or Step 10 (Inventory) once ownership is resolved with
  the team.

### 2026-08-29 (continued once more)
- Closed the last two since-inception gaps flagged after Balance Sheet's own fix: Trial Balance
  (switched to `ComputeSinceInceptionAsync` uniformly, since its own debit-equals-credit check needs
  one consistent scope across every account, not a permanent/temporary split) and Statement of
  Changes in Equity (added `PeriodToDateActivity.ComputeTotalsBeforeDateAsync`, a new shared "before a
  date" building block generalizing what Cash Flow Statement's own private helper already did just
  for cash accounts -- Cash Flow was refactored to reuse it, removing the duplication with zero
  behavior change). Statement of Changes in Equity's own `PeriodActivity` deliberately stayed
  fiscal-year-scoped, since that is the entire point of a "changes during the year" statement.
- Verified live using the same two real fiscal years as the Balance Sheet slice: Trial Balance's own
  totals for the later year matched exactly (122706.6666 debit = credit) across this session's entire
  posting history, and Statement of Changes in Equity's `TotalEndingEquity` (3800.00) matched Balance
  Sheet's own `TotalEquity` for the identical period exactly -- cross-validated between two
  independently-computed reports.
- Discovered mid-verification that the local frontend dev-server stack (his-shell, his-billing, the
  dev-proxy unifying them on :8090) had gone down at some point earlier in this long session
  alongside Redis -- both restarted, but `tools/dev-proxy.mjs` itself turned out to have a
  pre-existing, unrelated asset-routing bug (confirmed via curl: it forwards `/billing/*.js` to the
  billing dev server with the prefix still attached, which its flat-root static serving can't
  resolve, silently falling back to `index.html`). Flagged as its own separate follow-up task rather
  than fixed here, since it's a local-dev-tooling issue affecting every module app, not something
  introduced by this slice, and out of scope for a backend reporting fix.
- Full test suite confirmed clean: Domain 1046/1046 (unchanged), Application 1128/1128 (2 new).
- Next: no specific slice chosen yet -- candidates remain one-to-many bank matching (still
  regression-risky), Budget's/Tax's own flagged follow-ups (still blocked on prerequisites), or Step
  10 (Inventory) once ownership is resolved with the team. Every since-inception reporting gap
  flagged this session is now closed.

### 2026-08-30
- With every other remaining Billing candidate reconfirmed genuinely blocked (Budget Control's
  cross-cutting `Result<T>` translation cost, Tax's line-item-tax prerequisite, Inventory's
  team-ownership block), asked how to proceed; explicitly directed to take on one-to-many bank
  matching and accept its regression risk to the already-tested Match/Unmatch handlers and the
  adjusted-balance formula.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: One-to-Many Bank
  Matching" above): `BankStatementLineMatch` join entity replacing `MatchedBankTransactionId`,
  `Cascade` delete deliberately used for that one relationship (safe because
  `AuditableEntitySaveChangesInterceptor` already turns every delete into a soft delete regardless),
  a filtered unique index scoped to `IsDeleted = false` so unmatching correctly frees a transaction
  back up, and a migration that copies the two real existing matches into the new table before
  dropping the old column.
- Caught two real bugs before shipping, both documented in the slice section above: a backend one
  (`DbSet.Update()`'s graph-walk misclassifying the new child rows as `Modified` instead of `Added`,
  fixed with the same explicit-`Add()` workaround `AddBankStatementLineCommandHandler` already used)
  and a frontend one (an unstable `?? []` array reference in a template-bound getter genuinely
  hanging the page's own change detection under OnPush + PrimeNG's multiselect, reproduced live in a
  real browser tab before being fixed with a single stable empty-array constant).
- Also found and fixed the actual cause behind this whole session's long run of "browser
  click-through not attempted" / "blocked by an unrelated dev-tooling issue" notes: the dev-proxy
  (`tools/dev-proxy.mjs`) forwards `/api/*` to port 5185 (the API project's own `launchSettings.json`
  "http" profile), but this session had been starting the backend on 5080 instead. Starting it on the
  correct port fixed the proxy's 502s immediately -- the dev-proxy itself was never broken.
- Full test suite confirmed clean: Domain 1048/1048 (2 new), Application 1129/1129 (1 new, plus every
  existing Bank Reconciliation test updated to the new list-based API). Live end-to-end verified both
  via direct API calls and, for the first time in many slices, through a real browser session end to
  end -- login, bank account selection, multi-select matching, and unmatching all confirmed working
  against the live API and Postgres database.
- Next: no specific slice chosen yet. Remaining candidates: Budget Control (§54, still needs a
  cross-cutting `Result<T>`-translation mechanism), Tax's line-item-tax prerequisite, or Step 10
  (Inventory) once ownership is resolved with the team. Every standing Cash/Bank gap this session's
  roadmap ever flagged is now closed.

### 2026-08-30 (continued)
- Re-examined the three remaining candidates fresh rather than trusting the old blocked notes:
  Tax's line-item prerequisite and Inventory's team-ownership block both confirmed still genuinely
  blocked, but Budget Control's own blocker turned out to be stale -- `ResultFactory.CreateFailure`
  (the exact reflection-based generic-`Result<T>` mechanism the old note assumed didn't exist) was
  already built and already proven by `AuthorizationBehavior`/`ValidationBehavior`, and a real,
  shippable version only needs one entry point (`PostJournalEntryCommand`), not the ~30 handlers the
  old assessment feared.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Budget Control"
  above): one new marker interface (`IBudgetControlledCommand`) and one new pipeline behavior
  (`BudgetControlBehavior`), registered between `AuthorizationBehavior` and `TransactionBehavior`,
  blocking a Journal Entry Post when it would push a budgeted account/cost-center combination past
  its fiscal-year-to-date budgeted amount.
- Verified live against this session's own real, already-accumulated budget data (not manufactured
  fixtures): an account already over budget from earlier testing correctly blocked a new posting to
  it; an account with real headroom accepted one posting and correctly blocked a second that would
  have pushed the *cumulative* total over budget, proving the check tracks real history rather than
  comparing each entry in isolation; an unbudgeted account posted a deliberately huge amount without
  issue.
- Live browser verification surfaced a second, unrelated, genuinely pre-existing bug: the Journal
  Entries page's own error handlers were reading the error the way it looked *before*
  `error.interceptor.ts`'s global normalization, so every specific backend error message on that page
  had been silently replaced by a generic fallback for some unknown span of this session. Fixed the
  three call sites in that one file; flagged the same bug in 18 other files across three module apps
  as its own separate follow-up task, since sweeping every occurrence is a large mechanical change
  with nothing to do with Budget Control itself.
- Full test suite confirmed clean: Domain 1048/1048 (unchanged), Application 1137/1137 (8 new).
- Next: no specific slice chosen yet. Remaining candidates: Tax's line-item-tax prerequisite (still
  blocked, needs a real invoice-line-item model first) or Step 10 (Inventory) once ownership is
  resolved with the team -- every Billing candidate this session's roadmap can currently reach
  without one of those two prerequisites is now built.

### 2026-08-30 (continued)
- Investigated "Gross Profit by Salesperson" (repeatedly flagged since the Sales Representatives
  slice) fresh before picking it: confirmed it's a false lead, not a narrow read-only report --
  `SalesInvoice` still has no line items at all (header-only, a single revenue amount) and `Item` has
  no cost/valuation field anywhere, so there is no path from "this invoice earned revenue" to "these
  specific items, costing this much, were sold." Building it for real needs invoice line items *and*
  Inventory cost valuation, neither of which exist -- strictly more blocked than Tax's own gap, not a
  narrower variant of it. Picked Accruals/Prepayments (§118-120, Fiscal Periods' own last standing
  gap) instead, confirmed to have no such hidden prerequisite.
- Built the full vertical slice end-to-end (see "Vertical slice done end-to-end: Accruals &
  Prepayments" above): `Accrual` (posts immediately, the same shape `RunDepreciation` already
  established, reversed later via `JournalEntry.CreateReversal` directly) and
  `PrepaidSchedule`/`PrepaidScheduleLine` (created whole with every line up front, each line
  recognized -- posted -- independently, mirroring `FixedAsset`/`DepreciationEntry`'s own split
  between "the thing being scheduled" and "one posted period against it").
- Caught and corrected a design mistake before it shipped, not after: initially wrote the same
  explicit `dbContext.<ChildSet>.AddRange(...)` workaround this session's Bank Reconciliation and
  Budget Control slices both needed, then realized it doesn't apply here since
  `CreatePrepaidScheduleCommandHandler`'s parent is new too -- `AddAsync()` on a brand-new aggregate
  root already cascades `Added` state to the whole graph correctly, no separate call needed. That
  workaround is specifically for a *pre-existing* tracked parent gaining new children after the fact.
- Verified live end-to-end against real accounts already in this session's own database (not
  manufactured fixtures): a real Expense accrual posted, reversed, and confirmed both the accrual and
  its original entry flipped to Reversed with a correctly swapped-lines reversal entry; a real
  two-line Prepaid Expense schedule created and its January line recognized, confirmed the exact
  posted Dr Expense/Cr Prepaid Asset lines, confirmed re-recognizing the same line correctly 409s.
  Also verified in a real browser session end to end on both new pages: recorded and reversed an
  accrual through the Accruals page's own create form and confirm-and-post flow; selected a schedule
  on the Prepaid Schedules page and recognized its remaining line, watching the recognized-count
  update live.
- Full test suite confirmed clean: Domain 1065/1065 (17 new), Application 1150/1150 (13 new).
- Next: no specific slice chosen yet. Remaining candidates: Tax's line-item-tax prerequisite (still
  blocked, needs a real invoice-line-item model first) or Step 10 (Inventory) once ownership is
  resolved with the team -- the same two standing prerequisites as before this slice.

### 2026-08-30 (continued once more)
- Re-examined Tax's line-item-tax blocker with the same skeptical, fresh-eyes lens Budget Control's
  own stale blocker got -- this time it held, and more decisively than before. Confirmed directly
  that `SalesInvoice`/`PurchaseInvoice` are still genuinely header-only (no `ItemId`, no line
  collection, `PriceListLine` is a standalone price-quote calculator never wired into either invoice)
  and, critically, re-read spec §39's own text: *"لا أريد TaxPercent Field فقط. أريد Tax Engine حقيقي"*
  ("I don't want just a TaxPercent field. I want a real Tax Engine") -- the spec itself explicitly
  rules out the narrower "single tax code + computed amount on the existing header" shortcut that was
  evaluated as a possible narrow path. §40's own per-Item tax-rule configurability requirement is also
  structurally impossible without knowing what items are actually on the invoice. Real per-line tax
  needs a genuine invoice-line-item model first -- a materially bigger feature, not a small one, with
  a wide blast radius (new line entities, rewriting both invoice aggregates' Create/handlers/
  validators, migrations, touching every already-tested command/query that constructs or reads these
  invoices). The blocker stands, now confirmed rather than assumed.
- Rescanned the full master roadmap table end to end for any candidate not yet considered: every step
  is already **In Progress** except Step 10 Inventory (ownership-blocked) and Step 12 Purchasing
  (**Not Started from Billing's side**, but itself Inventory-adjacent and blocked on the same
  ownership question -- see that row's own note about the 2026-08-28 namespace collision). The one
  genuinely untouched, independent candidate is **Step 19 Integrations (§95-101, §208-210)** --
  API-First Architecture, an Integration Layer, Webhooks, API Keys/OAuth, and a Notification Engine.
  Unlike every slice this session has built, it isn't a Billing domain vertical (no GL posting, no
  accounting entity) -- it's cross-cutting platform infrastructure, and API Keys/OAuth specifically
  touch credential-adjacent surface. Flagged for the user to weigh in on rather than started
  autonomously, since it's a genuine change in kind (not just status) from every prior slice's own
  "pick the next accounting feature" pattern.

### 2026-09-14
- This branch's own history had fully merged into `main` (PR #51) since the last entry above, and
  `main` had moved another 205 commits further with unrelated work; fast-forwarded this branch to
  match and confirmed zero unique commits remained, then asked the user how to proceed given the
  branch's purpose was genuinely ambiguous at that point. Answer: start a new Billing slice.
- Investigated the roadmap fresh rather than resuming the previous session's own "flagged for the
  user" Step 19 Integrations note (a genuine change in kind, not this session's call to make
  unilaterally) and found something more concretely actionable: a concurrent Inventory-side effort
  had landed `InventoryPostingAccountMap` + `InventoryCostToJournalHandler` (commit `3deb3a19`)
  during that same 205-commit gap -- the other half of a Billing↔Inventory GL bridge that GRNI
  accrual needs a clearing mechanism for, which nothing had built.
- Built GRNI Clearing on Purchase Invoice end-to-end (see "Vertical slice" above): `PurchaseInvoice.LinkToGoodsReceipt`
  repoints the existing `ExpenseAccountId` to the resolved GRNI account rather than adding a new field;
  links against Inventory's own `PurchaseInvoiceReference` three-way-match record rather than a new
  entity; new `unlinked-goods-receipts` list + `link-goods-receipt` endpoints, plus a frontend picker
  column on the Purchase Invoices page.
- While verifying this slice live -- the GL bridge itself had never actually posted a single journal
  entry in this environment before, since no `InventoryPostingAccountMap` row had ever existed until
  this session created one -- found and fixed two real, previously-latent defects in that
  already-shipped bridge (full detail in the "Vertical slice" section above): a nested-transaction
  crash in `UnitOfWork.ExecuteInTransactionAsync` that would have silently wiped out every goods
  receipt the moment finance configured a GRNI account map, and a currency mismatch between
  Inventory's hardcoded `"JOD"` movement-currency assumption and Billing's actually-seeded
  USD/EUR/GBP currencies. Both fixes are small and targeted (an ambient-transaction check, and a
  base-currency lookup instead of a second hardcoded literal), not redesigns.
- Along the way, found this session's own dev environment could no longer log in at all --
  `LoginCommand` now throws `RedisConnectionException`, a new requirement introduced by the 205
  commits of parallel work merged in (HR/notifications now depend on Redis). No Redis was installed
  anywhere on the machine; installed it via `winget install --id Redis.Redis` (official "Redis on
  Windows" package), which registered and started it as a Windows Service automatically -- a
  low-risk, reversible, purely-local fix, the same category as this session's earlier dev-proxy
  port-mismatch fix.
- Fixed a self-inflicted false alarm along the way: ran `dotnet test`, `dotnet build`, and
  `dotnet ef database update` concurrently against the same solution, producing 27 apparent test
  failures and one genuine build failure (`MSB3027`, a locked DLL from the still-running `dotnet ef`
  process). Inspecting the one fully-visible failure showed it was a `PostgresFixture.DisposeAsync()`
  Npgsql teardown timeout, not a real assertion failure; a subsequent clean, solo, uncontended
  `dotnet test` run confirmed only 8 of the same teardown-flake class remained (down from 27), none
  in this slice's own tests, and a solo `dotnet build` was clean.
- Verified for real end to end: `dotnet build`/`dotnet test` clean (new `Domain`/`Application` tests
  passing, including a dedicated GRNI-nets-to-zero proof); migration applied to the live database;
  live against the real running API from a cold start with zero GRNI infrastructure configured --
  created the GRNI/Inventory-Asset accounts and account-map rows, a September fiscal period (none had
  existed past February), a real PO → Receipt → Inspection (a second real user, since
  segregation-of-duties correctly blocks the same user receiving and inspecting), confirmed the
  receipt's own Dr Asset/Cr GRNI entry posted for the first time ever in this environment, then
  captured a real three-way-match invoice reference, created/linked/posted a real `PurchaseInvoice`
  against it, and confirmed the resulting Dr GRNI/Cr Payable entry -- net balance on the GRNI account
  across both entries: exactly $0.00. Also confirmed live: double-linking the same reference 409s,
  and a claimed reference drops off the unlinked-list endpoint.
- Verified in a real browser session end to end (`his-shell` + `his-billing` + `tools/dev-proxy.mjs`
  all started fresh for this): found and fixed two more small gaps surfaced only by driving the actual
  UI. First, `ListPurchaseInvoicesQueryHandler`'s own `PurchaseInvoiceDto` projection had never been
  updated to include the new `PurchaseInvoiceReferenceId` field this slice added to the entity --
  confirmed via the API's own JSON response, which never carried it -- so the frontend's "Linked" tag
  could never render for any invoice; added the field to the DTO and the handler's projection. Second,
  the seeded admin account's own JWT (~19KB, from its broad module/permission set) exceeds
  `dev-proxy.mjs`'s Node HTTP server's default 16KB header-size limit, 431-ing every authenticated
  request through the proxy; added an explicit `maxHeaderSize` to its `http.createServer` call
  (dev-only tooling, no production code path). After both fixes: logged in through the real login
  page, opened Purchase Invoices, confirmed the already-linked invoice's row renders "Linked" instead
  of "—"; for a fresh Draft invoice, used the actual goods-receipt picker and "Link" button, watched
  the row flip to "Linked", clicked "Post", watched status flip straight to Posted, and confirmed via
  the database that this second real UI-driven cycle also posted the correct Dr GRNI/Cr Payable entry
  and left the GRNI account's net balance at exactly $0.00 across all entries.
  **Correction (2026-09-21): that "$0.00" was measured wrongly.** It summed every line on the account
  regardless of journal-entry status. The inventory bridge's receipt entries were Draft at the time and
  reports count Posted only, so in the real ledger GRNI held only the invoices' debits and no accrual
  credits. See the 2026-09-21 entry; the mechanism is fixed and re-verified there.
- Next: no specific slice chosen yet. Step 19 Integrations remains flagged for the user (see prior
  entry); Step 10 Inventory's accounting integration now has real GRNI clearing but still no
  Inventory Valuation (§129-131 FIFO/Weighted-Average selection, Landed Cost, Cycle Count variance
  posting) or Write-Off/Adjustment-Variance postings wired up on Billing's side (the account-map
  purposes exist; `InventoryCostToJournalHandler` consumes Received and Issued movements only --
  an earlier version of this note wrongly said Received only).

### 2026-09-21
- Added regression tests for both GL-bridge fixes from 2026-09-14 (`UnitOfWorkTransactionTests`,
  two `InventoryCostToJournalHandlerTests` cases) and confirmed they bite: with both source fixes
  temporarily reverted, three of them fail. Corrected two stale statements in this file (Step 18's
  "seven real screens" -> 37 routed pages; the bridge consumes Received *and* Issued movements).
- **Defect found and fixed (with sign-off to change Inventory's cost pipeline): the GL bridge booked
  every outbound movement as consumption.** `Inventory.Cost.Posted.v1` carried only `direction`, so
  anything leaving stock became Dr Consumption Expense / Cr Inventory Asset. Reproduced live: receive
  10 units at 7.00 (Dr Asset 70 / Cr GRNI 70), then void the receipt -- the bridge booked Dr Office
  Supplies Expense 39.4456 / Cr Asset 39.4456 (wrong account, weighted-average cost rather than the
  receipt's own 7.00, and the 70 GRNI credit never reversed). Reading the pipeline showed it was wider:
  every inter-warehouse transfer-out, disposal, count loss and supplier return booked the same way.
  Fix, additive in Inventory: `InventoryCostPostedDomainEvent` and `ItemCostState` now carry the source
  `InventoryTransactionType` and `ReasonCode` (payload keys `transactionType`, `reasonCode`; absent on
  older events, which behave exactly as before), `InventoryCostProjector` passes them through, and a
  voided receipt is now valued at the receipt line's own unit cost (`ApplyAsync(..., costOverride)`) so
  the reversal equals what was accrued. In Billing, `InventoryCostToJournalHandler` routes by kind:
  receipt void or supplier return -> Dr GRNI / Cr Asset; disposal -> WriteOffExpense; count loss ->
  AdjustmentVariance; count gain -> Dr Asset / Cr AdjustmentVariance; internal-transfer outbound legs
  -> nothing; everything else still consumption. Verified live: receive 10 at 9.00 then void posts
  Dr Asset 90 / Cr GRNI 90 then Dr GRNI 90 / Cr Asset 90, both accounts net to zero. Tests added for each
  route, the event fields, and void cost basis; Domain 1705/1705; full Application suite 2207/2208 -- the one failure, `ClinicalReferenceTests.VisitReasonSeed_CoversEveryDepartment`, checks EMR seed catalogs and is unrelated to this change.
  Journal entry descriptions now say what the movement was ("receipt reversed", "written off", "count
  loss", ...) instead of "issued" for everything.
  **Still not covered:** `ReverseInventoryTransaction` reversals post as count gains and a
  returned-to-store (`ReturnIn`) leg posts nothing, so reversing or returning consumption does not yet
  credit Consumption Expense; a supplier return is valued at average cost, not the original receipt
  cost. While ConsumptionExpense was unmapped, Issued movements were skipped and, the outbox row being
  already Published, are never retried once mapped. Dev database keeps a ConsumptionExpense map row
  (-> account 5000) and two mis-booked entries from the reproduction.
- **Second defect found in the same bridge, fixed: its entries were never posted, and would have been
  refused for real users.** Checking the ledger the way the reports read it (Posted/Reversed only)
  showed all 14 bridge entries as **Draft**: `InventoryCostToJournalHandler` sent
  `CreateJournalEntryCommand`, which by design creates a Draft for a person to submit/approve/post,
  whereas every other business-event posting (invoices, payments, credit notes, tax) drives straight
  through Submit/Approve/Post. So the accruals never reached the ledger -- Inventory Asset read 0 and
  GRNI showed a net *debit* of 3,100 (the invoices' clearing entries, with no receipt credits). Worse,
  that command requires `billing:journal-entries:write` of the *current user*, and the current user is
  the storekeeper whose receipt triggered it; every earlier live test ran as admin, which holds every
  permission, so this could not show. Fix: the entry-building rules (FX conversion, account/currency/
  dimension validation) moved unchanged into a shared `JournalEntryBuilder` that
  `CreateJournalEntryCommand` still uses; a new `PostSystemJournalEntryCommand` (no `IRequirePermission`,
  in-process only, never behind a controller) builds through it, checks the period accepts postings, and
  posts, recording `SourceType = "InventoryCostEvent"` and `SourceId = event id` for traceability
  (spec §87); the bridge now sends that. Verified live as a real `Storekeeper` user with no billing
  rights: hand-keying a valid journal entry is refused (403 `billing:journal-entries:write`), yet the
  same user's goods receipt produced a **Posted** Dr Asset 110 / Cr GRNI 110 entry with the source set.
  Tests: `PostSystemJournalEntryCommandHandlerTests` (posted, traceable, closed period refused, shared
  validation, a no-billing-rights caller blocked on the hand-keyed command but not this one).
  Dev-database repair: the 5 stranded Draft receipts were posted through the API, 2 Draft "issued"
  entries from the reproductions were cancelled, and one correcting entry (Dr GRNI 230 / Cr Inventory
  Asset 230) reverses the accruals of three voided test receipts, one of whose correct reversals I
  cancelled by mistake during the repair. Ledger now: GRNI net credit 110 (the storekeeper's uninvoiced
  receipt), Inventory Asset net debit 3,210.
  **Replay of skipped events (built and verified live).** Events skipped while accounts, currency, rate or
  period were unconfigured were never re-delivered: their outbox row is already Published, so the dispatcher
  never sweeps them again (earlier code comments wrongly said it would; corrected). The set still owed to
  finance is exactly "a Published `Inventory.Cost.Posted.v1` row with no inbox record". New
  `GET /billing/inventory-posting/unposted` lists them with a replayable flag, and
  `POST /billing/inventory-posting/replay` runs each through the same `InventoryCostToJournalHandler`
  that would have booked it live (same rules, same source tracing), so the inbox record it writes makes a
  replay safe to repeat. Events that predate the transaction type being carried and are not receipts are
  left alone and counted as not replayable rather than guessed at (a guess of "consumption" would misstate
  the ledger). New permissions `billing:inventory-posting:read|write`. Live against the dev backlog: 5
  unposted, 4 replayed (Posted, dated to the original events, traced), 1 untyped legacy void left alone; a
  second replay booked nothing. Tests: `ReplayInventoryCostEventsTests` (8) -- booked once accounts are
  mapped, never twice, live-booked events not revisited, unclassifiable outbound left alone, receipts
  replay without a type, Pending/Failed rows untouched, out-of-period stays skipped.
  Full Application suite 2217/2221: the four failures are the unrelated EMR seed-catalog test plus three
  Inventory tests that pass on re-run (transient Postgres fixture timeouts).
  **Still open:** no UI for either endpoint yet; replay loads all Published cost events each run (fine at
  current volume, worth an indexed query later); two replays racing each other could double-book -- run one
  at a time.
- **Sign-off received to start the two unstarted roadmap steps (12 Purchasing, 19 Integrations)**, which also
  settles the two questions previously held back (Inventory ownership; the credential-adjacent scope of
  Integrations). Step 12 built and verified first -- see "Purchasing Controls" above. Step 19 is next: webhooks
  for Billing events, client applications / API keys, and Billing notifications through the existing in-app
  notification service (nothing for API keys or webhooks exists in the codebase yet).
- **Incident, recovered: a migration command destroyed a committed migration and dropped a live column.** While
  generating `AddPurchasingControls` I used `dotnet ef migrations remove --force --no-build` to discard a
  throwaway probe. With `--no-build` EF reads the *old* compiled assembly, which did not contain the probe, so it
  removed the last migration that assembly knew of -- the committed `AddPurchaseInvoiceGoodsReceiptLink` --
  deleted its files, reverted the snapshot, and (`--force`) ran its `Down` against the dev database, dropping
  `PurchaseInvoiceReferenceId` and its data. Restored the files and snapshot from git, regenerated the new
  migration with a proper build, re-applied both, and re-set the two invoice links (their IDs were recorded in
  this log's earlier steps). No committed work was lost. Rule adopted: never `--no-build` with EF migration
  commands; treat `migrations remove --force` as a destructive database operation.
- **Step 19 started with §99 (client applications / API keys), built and verified before webhooks** -- see
  "Integrations -- Client Applications & API Keys" above. While writing its tests, the list query turned out to
  ORDER BY a `DateTimeOffset` column, which the SQLite fixture cannot translate (the audit query already ordered
  client-side for that reason); fixed the same way. The key-checking rules were moved out of the ASP.NET handler
  into an Application-layer `ApiKeyAuthenticator` so they could be tested against a real database, and the live
  checks were re-run against the rebuilt API to confirm the refactor changed no behaviour.
- **Step 19 continued with §98 webhooks** -- see "Integrations -- Webhooks" above. Two design calls worth recording: (1) signing
  secrets are derived from a server key rather than stored, because Billing had nowhere to keep a reversible secret (no
  encryption facility exists in the codebase) and a stored one would be a database-backup liability; the price is a deployment
  requirement (`Webhooks:SigningKey`) and that changing the key invalidates every secret, so the feature stays off without it.
  (2) Billing raised no domain events, so they were added to the entities (Inventory's pattern) instead of publishing from each
  command handler, which kept every existing handler and its tests untouched.
- **Step 19 §100 in-app alerts built** -- see "Integrations -- Billing Alerts" above. Deliberately derived rather than stored:
  a stored notification needs a lifecycle (dismissed, resolved, expired) and can disagree with the data it describes, whereas an
  alert computed from the invoices, cheques and entries themselves cannot. Step 19 now has everything that does not need an external
  provider's credentials; what remains is the email/SMS/WhatsApp/push channels, OAuth, and the §208-210 list.
- **Step 12 gap closed: duplicate supplier invoice detection (§102)** -- see "Duplicate Supplier Invoice" above.
- **Step 12 gap closed: budget validation when posting a purchase invoice (§54)** -- see "Budget Control on Purchase Invoice Posting" above.
- **Step 12 gap closed: supplier purchase limit (§122)** -- see "Supplier Purchase Limit" above. Approval limits (per-person) are deliberately left for a decision on where they live.
- **Step 19 notification engine built** -- see "Notification Engine" above. What remains of §101 is the provider hop for SMS, WhatsApp and push, which needs accounts.
- **Step 19: API key IP allow-lists and per-application rate limits built** -- see "API Key Access Limits" above.
- **Step 15: declining balance, double declining balance and units-of-production depreciation built** -- see "Depreciation Methods" above.
- **Step 16: budget versions -- Original, Revised, Forecast -- built** -- see "Budget Versions" above.
- **Step 12/19-adjacent fraud control: duplicate payment detection (§102)** -- see "Duplicate Payment" above. The remaining §102 controls (unusual refund/discount, high-value, repeated cancellations, backdated) each need a threshold or policy decision, so they are left rather than guessed at.

### 2026-09-22
- **Step 19 gap closed: webhook delivery-history cleanup (§98)** -- see "Webhook Delivery-History Cleanup" above,
  the retention/cleanup item this same step's webhooks slice had explicitly deferred. No migration was needed
  (no schema change); confirmed with `dotnet ef migrations has-pending-model-changes`.
- With this, everything in Step 19 (Integrations) that does not need an external account/credential, a provider
  contract, or a policy decision is built. What remains there is unchanged from before: the SMS/WhatsApp/push
  provider hop, OAuth, and the §208-210 list.
- **Step 13 gap closed: Excel bank statement import (§35)** -- see "Excel Bank Statement Import" above, the
  exact follow-up the original Bank Statement Import slice's own doc comment predicted. In passing, a full
  Application test run surfaced one pre-existing, unrelated failure (`ClinicalReferenceTests
  .VisitReasonSeed_CoversEveryDepartment`, missing seed coverage for INT-MED/GEN-SURG) -- confirmed
  pre-existing (reproduces with none of this session's changes applied) and out of scope for Billing, so it
  was flagged separately rather than fixed here.
- **Step 6 completed: the remaining ten Financial Dimensions (§7)** -- see "The remaining Financial
  Dimensions" above. User confirmed the design call (dedicated entity per dimension, matching Cost/Profit
  Center, over a generic Type-discriminated table) before the ~90-file backend build-out, since it changed
  the shape of the work by roughly 10x. This is the first of a larger backlog the user asked to work through
  step by step; Budget's Department/Branch/Project scopes (Step 16) are the immediate next item, now that
  the dimensions they depend on exist.
- **Step 16 completed: Budget's Department/Branch/Project scopes (§51)** -- see "Budget Department/Branch/
  Project Scopes" above. Two real bugs caught and fixed on the way: a filtered-unique-index pair on
  `BudgetLines` that only ever discriminated on Cost Center (caught by the first new test, before it ever
  reached the API), and `BudgetsController.AddLine`'s own request DTO silently dropping the three new fields
  (caught by live curl testing against the real API, not by any unit test, since every test used the
  command/handler directly). Both fixed before this shipped. Next in the user's step-by-step list: Step 4
  (configurable Accounting Rules Engine / Posting Profiles).
- **Step 4 completed: Accounting Rules Engine (§83)** -- see "Accounting Rules Engine" above, wired into
  Sales and Purchase Invoice creation as the two proof-of-concept events. §84 Posting Profiles (the further
  per-transaction-attribute mapping) and wiring the rest of the auto-posting commands into the same engine
  are deliberately left for when a concrete need for either shows up, not guessed at. Continuing down the
  user's step-by-step list next.
- **Step 15 gap closed: Asset Categories and Asset Classes (§36)** -- see "Asset Categories and Asset
  Classes" above, the last named field gap in spec §36's own Fixed Asset list. Continuing down the user's
  step-by-step list.
- **Step 5 documentation corrected, not code -- no work needed.** Investigating the user's step-by-step
  list's Financial Events/Outbox item found it already built: `InventoryCostToJournalHandler` (shipped
  earlier this session under Step 10) is a real §165-167 Outbox/Inbox/Event-Versioning consumer that lets
  Inventory trigger a real Billing posting, which the roadmap row's own text had not been updated to
  reflect -- the same kind of drift Step 18's UI row was caught and fixed for earlier. Corrected the row
  rather than rebuilding something that already exists; the one genuinely open piece (only Inventory uses
  this pathway; no generic per-module self-service mechanism) is now stated accurately instead of the row
  claiming nothing exists at all.
- **Step 14 gap closed: Tax Groups (§39 Multiple/Compound Taxes)** -- see "Tax Groups" above. The user
  delegated picking the next target ("you pick the next target so we finish all steps"); this was chosen
  over Sales Invoice "Overpaid"/"Refunded" statuses (§79) because that gap turned out to require reversing
  an existing, deliberate, already-tested design decision (`SalesInvoice.ApplyPayment` rejects any payment
  over the remaining balance outright, making overpayment structurally impossible today) rather than a pure
  addition -- flagged as a genuine scope decision, not guessed at, and left for the user to decide later.
  Extracted `TaxLegRecorder` out of the existing single-tax-code handler so both paths share one real
  posting implementation. Deliberately kept one Journal Entry per group member rather than one combined
  entry, because Tax Reconciliation's existing two-lines-per-entry assumption would otherwise silently
  corrupt every member's balance but the first -- proven correct with a dedicated regression test using two
  different tax accounts. In passing, a full Application test run surfaced one more pre-existing, unrelated
  flaky failure (`WebhookCommandTests.Deliveries_AreNewestFirst_ScopedToOneWebhook_AndCarryNoPayload`,
  orders by a UUIDv7 `Id` that can tie under parallel test load) -- confirmed it passes in isolation and is
  unrelated to this change, and flagged it separately rather than fixed here.
- **Cross-cutting gap closed: Period-End Currency Revaluation (§46 FX Gain/Loss)** -- see "Period-End
  Currency Revaluation" above, picked as the next target (again the user's "you pick the next target"
  delegation) because it had been flagged as the standing next-session candidate across roughly a dozen
  prior session-log entries, ever since the original Exchange Rates slice built real multi-currency Journal
  Entry posting but deliberately left revaluation itself for later. Scoped to Unrealized Gain/Loss only --
  Realized FX Gain/Loss was investigated and found to need Sales/Purchase Invoice and Customer/Supplier
  Payment to carry a currency field at all, which none of them do today; extending every one of those
  subledgers to be multi-currency-aware is a real architecture decision (it touches invoice creation,
  payment matching, Budget Control, Aging, and three-way-match all at once), not a pure addition, so it was
  flagged rather than guessed at, the same discipline applied to Tax Groups' own Overpaid/Refunded decision
  two slices ago. The one subtle correctness property -- a second revaluation must net against the first
  run's own adjustment, not the original booking, or it silently double-counts -- was proven with a
  dedicated three-run regression test before touching the live API. Full Application regression suite:
  2672/2673 passing (the one pre-existing EMR failure; the previously-flagged flaky Webhook ordering test
  did not recur this run).
- **Step 7 gap closed: Period-End Closing Checklist (§116)** -- see "Period-End Closing Checklist" above,
  picked as the next target (continuing the "you pick the next target" delegation) because every one of the
  eleven underlying procedures it references was already built by this point in the session, most recently
  FX Revaluation moments earlier -- this was purely the tying-together layer, not new subledger work.
  Deliberately named the feature folder `PeriodClosing`, not `PeriodClosingChecklist`, up front to avoid the
  exact class of namespace/type-name collision this session's own `PurchaseOrder` incident (2026-08-28)
  caused, rather than hitting and fixing it after the fact. The one real piece of logic -- Period Close
  gated behind every other task, and reopening an earlier task gated behind Period Close being reopened
  first -- was proven with a dedicated regression test covering both directions before touching the live
  API. Full Application regression suite: 2678/2679 passing (the one pre-existing EMR failure, unrelated).
- **Step 8 bug fixed: Journal Entry maker-checker was never actually enforced (§58)** -- investigating Step
  8's Approval Workflow Engine (§55) as the next target, discovered the existing generic Workflow module
  (`WorkflowDefinition`/`WorkflowInstance`, HR's own workflow migrated onto it 2026-08-28) makes full
  Billing integration a real but separate, larger undertaking better suited to its own dedicated slice.
  Along the way, found `ApproveJournalEntryCommand`'s own doc comment already claimed "the person approving
  isn't necessarily the same one who drafted the entry" -- but nothing had ever checked it, the same kind
  of drift this session keeps finding and fixing. Added the same segregation-of-duties check
  `OverridePurchaseInvoiceMatchCommandHandler` already enforces for its own maker-checker pair. Zero
  existing tests touched `ApproveJournalEntryCommandHandler` directly, so this was a safe, isolated fix --
  confirmed by the full regression suite passing unchanged (2681/2682, the one pre-existing EMR failure)
  and live end-to-end against the running API with a real second user (the creator's own approval attempt
  rejected with `JournalEntry.ApprovedBySameUser`; a different person's approval succeeding normally).
- **Cross-cutting gap closed: Reconciliation Center (§115)** -- see "Reconciliation Center" above, picked
  as the next target since AR/AP/Tax reconciliation already existed as separate pages and the two missing
  pieces (Fixed Asset reconciliation, global Bank unreconciled) were both tractable, self-contained
  additions rather than a new architecture. A real sign bug in the new Fixed Asset reconciliation --
  treating the Accumulated Depreciation side as a positive register total against its own negative
  (credited) GL balance, doubling the apparent difference instead of reporting zero -- was caught by its
  own dedicated regression test before this ever reached the API, the same "write the test that proves the
  arithmetic, not just that it runs" discipline this session has applied all along. Full Application
  regression suite: 2687/2688 passing (the one pre-existing EMR failure, unrelated).
- **Cross-cutting gap closed (partly): Document Numbering Engine (§65-67)** -- see "Document Numbering
  Engine" above. Investigating spec §65's "don't use an id-suffix as a document number" rule found it
  violated in all 44 document-creating handlers across this entire module, not just one or two --
  deliberately scoped this slice to just the two invoice types an external party actually sees the number
  of (Sales/Purchase Invoice), rather than attempting one large sweep across every internal document type
  in a single pass. Caught a real SQLite-test-fixture-only table name collision with HR's own, structurally
  different `NumberingSequence` entity before it ever reached a real migration -- every new test failed
  immediately with `table "NumberingSequences" already exists`, fixed the same way `BillingCostCenters`
  already avoids the identical problem with HR's own `CostCenter`. Full Application regression suite:
  2692/2694 passing (the one pre-existing EMR failure, plus the previously-flagged flaky Webhook ordering
  test recurring once more -- confirmed unrelated, already tracked separately as its own follow-up).

### 2026-09-26 (reconciling a parallel session)

- The user ran a separate session on another device from 2026-09-24 through 2026-09-26 (17 commits,
  `1183047b..908c2ba7`), working from its own fresh ground-up code audit against the 237-section spec
  rather than continuing this file -- that audit landed as a new top-level `progress.md` at the repo
  root, a second, parallel tracker this file had no knowledge of. Asked to fetch that branch and update
  this file to match current reality, then estimate remaining work.
- Reconciled by reading every one of those 17 commits' own messages (not just the other session's
  self-audit) and folding the real content into this file's existing structure: updated the roadmap
  rows this affected (Steps 5, 8, 9, 10, 11, 14, 17), updated the cross-cutting concerns list (Discount
  Engine and Rounding both move from "not done" to "done"), and added one consolidated
  "Vertical slices synced from a parallel session" section covering all ten shipped pieces (multi-line
  invoices with per-line tax, Discount Engine, Order-to-Cash, Landed Cost, Credit Management Engine,
  Rounding Engine, sensitive financial permissions + export gating, recurring journals, the CEO/CFO
  dashboard, and proportional credit/debit note tax reversal + zero-rated tax reporting). Did not
  re-verify any of it live in this session -- these entries cite what each commit's own message
  documents, not a fresh "Verified for real" pass, and say so explicitly.
- Left the other session's own `progress.md` in place at the repo root rather than deleting it (a
  destructive, hard-to-reverse action nobody asked for); it remains available as raw source material
  if a future session wants more of its own scorecard/estimate framing than this sync carried over.
- Real gaps this reconciliation surfaced as still open, none newly discovered by this pass but now
  centralized in one place instead of split across two files: multi-currency invoices (the single
  largest remaining document-side gap), multi-tenancy/SaaS isolation (§141-142, an architecture
  decision flagged as needing to be made now rather than later), Intercompany/Consolidation (§49-50),
  and RBAC data-scope permissions (§60).


### 2026-09-27 (multi-currency documents, spec §44-46)

- **Largest document-side gap closed: multi-currency Sales/Purchase invoices, payments and notes.** Picked as the
  largest remaining gap from the reconciled tracker; multi-tenancy (§141-142) was left alone because it is an
  architecture decision for the user, not something to start unasked.
- What shipped: `Customer`/`Supplier.CurrencyCode` (default invoicing currency, `PUT .../currency`); invoices store
  transaction currency, rate, rate date and rate source (`DocumentCurrency`), resolved by `DocumentCurrencies` from the
  requested currency → the party's → base, at a hand-entered rate (Manual) or the recorded rate as of the invoice date.
  Posting books every line in the invoice currency with base equivalents that balance exactly
  (`InvoicePostingAmounts`: receivable/payable = converted total, tax = base-currency tax from the tax transactions,
  revenue/expense share the rest). Tax transactions are recorded in the base currency (taxable converted, tax
  recomputed). Invoices keep `BaseAmount`/`BaseAmountSettled`; payments clear each invoice at its own booked rate and
  post the difference against the payment-date rate as **realized FX gain/loss** to the new
  `ExchangeDifferenceRealized` posting rule (Debit = loss, Credit = gain); the last settlement clears exactly the open
  base balance. Credit/debit notes convert at the invoice rate (`NoteAmounts`). Allocations and notes remember their
  base amount so cancellations restore it exactly. Aging, AR/AP reconciliation, credit exposure, supplier purchase
  limit, cash forecast, alerts, dashboard top parties and sales performance now sum base amounts. 3-way match flags a
  supplier invoice captured in a different currency. Frontend: currency pickers on customers/suppliers, currency +
  rate on invoice forms, currency and base-balance columns, rate + realized FX on payments.
- **Real bug found by the new tests:** tax reconciliation summed journal lines' *transaction-currency* amounts, so any
  foreign-currency tax line would have shown a false difference. It now compares base-currency amounts. Also widened
  `JournalEntryLines.ExchangeRate` from 6 to 8 decimals to match the rates table (`RoundingRules.MaxRateDecimals`).
- Migration `AddMultiCurrencyDocuments` stamps every existing document with the base currency code, books posted
  invoices at their own amount and counts already-settled amounts at rate 1. Drafting still works with no base
  currency configured (the draft carries none, as before); posting needs one, as before.
- Verified: 13 new Application tests (`MultiCurrencyInvoiceTests`) + 5 domain tests. Full suite: Domain 1997/1997,
  API 55/55, Application 2780/2781 (the one failure is the pre-existing EMR `VisitReasonSeed_CoversEveryDepartment`).
  Frontend `nx build his-billing` clean. Live against the local API + Postgres (the local DB was also 9 migrations
  behind and took them all cleanly): a EUR customer's invoice of 1,150 EUR posted at 1.08 = 1,242.00 base; a 575 EUR
  payment at a hand-entered 1.10 realized an 11.50 gain; a 115 EUR credit note left a 496.80 base balance equal to
  what the receivable account carries for it; output tax on the ledger (145.80) equals the tax transactions;
  cancelling the payment restored 1,117.80. Pages checked in the browser (invoices, payments, customers, posting
  rules), all API calls 200. Test data deleted afterwards (audit events and login sessions left in place). The local
  AR reconciliation's pre-existing -1.00 and tax reconciliation difference come from older dev data, unchanged.
- Remaining for multi-currency: advances (payments on account) are base-currency only and cannot be applied to a
  foreign invoice; quotations/sales orders are base-currency, so order-sourced invoices are too; fixed discount
  values and invoice-amount tiers are read in the invoice currency; no Reporting Currency or Buy/Sell/Average rate
  types; bank accounts carry no currency.

### 2026-09-27 (intercompany and consolidation, spec §49-50)

- **Gap closed (mostly): Intercompany transactions, reconciliation and consolidation.** Chosen by the user over
  multi-tenancy, which stays an open architecture decision.
- What shipped: `JournalEntryLine.IntercompanyPartnerId` (trading partner; requires the line's own company, never the
  same one), accepted on manual journal entries too. `IntercompanyTransaction` (Sale, Service, Cost recharge, Loan,
  Settlement; Draft→Posted→Voided/Cancelled) posts one entry balanced for each company, Due From/Due To from the new
  `IntercompanyTransactionPosted` posting rule. Due lines always carry the partner; revenue/expense lines of trading
  kinds do too; the cash of loans/settlements never does. `GetIntercompanyReconciliationQuery` pairs companies'
  balance-sheet (since inception) and trading (year to date) sides. `GetConsolidationQuery` gives the trial balance by
  company plus Unassigned, computed eliminations, consolidated column and headline figures. Controller
  `/billing/intercompany`, page `/intercompany`, permissions `billing:intercompany:read/write/post`.
- **Design flaw caught by the tests before it shipped:** the first cut tagged every leg with the partner, so a
  settlement's or loan's *cash* lines would have been eliminated on consolidation, and the settlement made the
  reconciliation read 1,000 instead of 600. Fixed by tagging only due balances and trading P&L, and holding trading
  kinds to revenue/expense accounts and loans/settlements to balance-sheet accounts, which also keeps every elimination
  balanced.
- **Pre-existing bug fixed:** `JournalEntry.CreateReversal` copied only cost/profit centre, dropping company, branch,
  department, project and the other dimensions -- every void or cancellation of a tagged entry left the tagged figures
  standing. It now copies all of them plus the partner; the migration backfills existing reversal lines that exactly
  mirror a tagged original (0 rows in the local dev data; dry-run verified in a rolled-back transaction).
- Verified: 9 new Application tests (`IntercompanyTests`) + 3 domain tests. Full suite: Domain 2000/2000, API 55/55,
  Application 2787/2790 -- the pre-existing EMR `VisitReasonSeed` failure plus two timing-sensitive tests
  (`WebhookCommandTests.Deliveries_AreNewestFirst...`, already tracked as flaky, and
  `GetStockValuationQueryHandlerTests...UsesMostRecentByReceivedDate`) that each pass 3/3 in isolation and touch
  nothing changed here. Frontend build clean. Live against the local API: a 1,000 service charge and a 400
  settlement between two test companies reconciled to 600 / -600 (difference 0), the worksheet eliminated the due
  balances and the 1,000 of intercompany revenue/expense but not the cash, eliminations netted to 0, and voiding the
  charge reversed both sides with their tags. Page checked in the browser. Test data deleted afterwards.
- Remaining: invoices, payments and other business documents carry no company (their postings show as Unassigned);
  no unrealized-profit elimination for intercompany stock; single base currency across the group (no translation);
  no minority interest; eliminations computed rather than posted.

### 2026-09-27 (company on receivables/payables documents, spec §47)

- **Gap closed for the AR/AP cycle:** business documents carried no company, so everything they posted showed as
  Unassigned on the new consolidation worksheet and no company's own books included its sales, purchases or cash.
  `SalesInvoice`, `PurchaseInvoice`, `CustomerPayment` and `SupplierPayment` now have an optional `CompanyId`
  (create commands take `CompanyId`; inactive companies refused). Every line posted by invoices, credit/debit notes,
  payments (including realized FX lines), advances, credit applications and refunds is tagged with it. A payment takes
  its invoices' company and refuses invoices of different companies (`MixedCompanies`); an advance names its company
  and can only settle that company's invoices (`CompanyMismatch`). AR/AP aging take an optional company filter (API
  `companyId`, a picker on both pages, carried into CSV export). Frontend: company picker on invoice and advance forms,
  company column on invoice and payment lists; the intercompany page now uses the shared `CompanyService`.
- Verified: 5 new Application tests (`CompanyOnDocumentsTests`). Full suite: Domain 2000/2000, API 55/55,
  Application 2794/2795 (only the pre-existing EMR `VisitReasonSeed` failure). Frontend build clean. Live against the
  local API: invoices of 700 (company A) and 300 (company B) posted to their companies; a payment across both was
  refused; paying A's invoice tagged the receipt with A; a B advance applied to B's invoice and was refused on an open
  A invoice; B's aging showed 200; the worksheet showed revenue -700/-300 and receivables 0/200 under A/B. Company
  picker, company column and aging filter checked in the browser. Test data (3 invoices, 3 payments, 7 entries, the
  customer, both companies and the numbering sequence the test created) deleted afterwards.
- Remaining: treasury (bank transactions, cheques, petty cash), fixed assets/depreciation, accruals, prepaid
  schedules, recurring journals, landed costs, the inventory bridge and order-to-cash documents still post without a
  company; branch is not carried on business documents; financial statements have no company filter of their own.

### 2026-09-27 (company on treasury, assets, accruals, landed costs; per-company year-end close)

- **Extended company ownership beyond AR/AP.** `BankAccount`, `PettyCashFund` and `FixedAsset` have a `CompanyId`
  (optional on their create commands, changeable via `PUT /billing/{bank-accounts|petty-cash-funds|fixed-assets}/{id}/company`,
  `AssignCompanyFeature`); `Accrual`, `PrepaidSchedule` and `LandedCostAllocation` take one at creation; recurring
  template lines carry one like their other dimensions. Every line posted by bank deposits/withdrawals/transfers,
  cheques, petty cash, depreciation/impairment/revaluation/sale/disposal, accruals (and their reversals), prepaid
  recognition and landed costs is tagged. A bank transfer between banks of different companies is refused
  (`BankTransfer.DifferentCompanies` -- that is an intercompany loan/settlement); split assets keep their parent's
  company and assets of different companies cannot be merged.
- **Year-end close fixed for multiple companies:** it netted every company's revenue and expense per account into one
  untagged retained-earnings line, so after closing no company's own P&L was actually closed and consolidation would
  have kept intercompany trading in retained earnings. It now closes per account, company and trading partner, each
  company's result going to its own retained earnings with the partner kept. With no companies it posts exactly the
  same lines as before.
- Frontend: inline company pickers on the bank account, petty cash fund and fixed asset lists; company picker on the
  accrual, prepaid schedule and landed cost forms. Recurring-journal line company has API support but no UI yet.
- Verified: 4 new Application tests (`CompanyOnTreasuryAndAssetsTests`, incl. the per-company close with an
  intercompany charge: hospital retained earnings 1,300, lab -50, consolidated -1,250, eliminations net 0). Full
  suite: Domain 2000/2000, API 55/55, Application 2797/2799 (pre-existing EMR `VisitReasonSeed` and the tracked flaky
  webhook-ordering test). Frontend build clean. Live against the local API: bank A created with company A, bank B
  assigned to company B afterwards; a deposit into bank A posted to A; the A→B transfer was refused; B's accrual posted
  to B; the worksheet split them accordingly; pickers checked in the browser. No live year-end close (it would
  permanently close a dev fiscal year) -- covered by the test. Test data deleted afterwards.
- Remaining: inventory bridge (needs a warehouse → company link), order-to-cash documents, standalone tax
  transactions and currency revaluation still post without a company; recurring-line company UI.

### 2026-09-27 (sales controls, sales returns, quotation approval, and the smaller leftovers)

- **Sales controls (spec §124-125).** `SalesControlPolicy` (one admin row: minimum margin %, maximum line discount %,
  manual-discount approval threshold %, flag loss-making sales, and a Warn/Block/Require-Approval action) plus
  `ItemSalesControl` (per-item minimum price in base currency, or restricted). `SalesControlEngine` checks an order or
  invoice line by line (restricted item, below minimum price, discount over the maximum, a large *manual* discount --
  rule-driven discounts don't count) and as a whole (loss, margin below minimum, costed from `ItemCostState`). Enforced
  at order submit/confirm and invoice posting, after the credit check; an override needs `billing:sales-control:override`
  and is recorded, Require-Approval goes through the `billing-sales-control-approval` workflow (`SalesControlApproval`,
  keyed by a hash of the breaches so an approval only covers what was approved). Page `/sales-controls`; order/invoice
  pages offer override or approval request on a breach.
- **Sales returns and voided deliveries (spec §184-185).** A delivery not yet invoiced can be voided: goods go back to
  Available stock at the cost they left at (`SALES_DELIVERY_VOID`), the order's delivered quantity is handed back.
  After invoicing, a `SalesReturn` (numbered `SR`) puts the returned quantity back on the shelf (`SALES_RETURN`,
  delivered cost) and a customer credit note takes exactly those lines' net and *their own* tax transactions off the
  invoice (refused beyond the open balance or the returnable quantity). The inventory bridge now books a sale's
  issue to a new `CostOfGoodsSold` mapping (falling back to consumption) and customer returns/voids back out of it.
  Delivery Notes page: Void, per-line Return quantities, reason.
- **Quotation approval (spec §16, §55).** With a published `billing-quotation-approval` workflow a sent quotation is
  held in `PendingApproval` until approved (released as Sent) or rejected (cancelled). **Order approval re-check:** a
  workflow-approved order is checked for credit and sales controls again before it is confirmed; if either no longer
  passes it goes back to Submitted for a person to confirm or override.
- **Price-list lookup on order/quotation lines:** choosing a price list fills each line's unit price as the item is
  picked (still editable).
- **Delivery credit check:** creating a delivery checks the customer's credit again (an approval or override already on
  the order covers it); over-limit deliveries can be overridden or sent for approval from the Sales Orders page.
- **Per-line three-way match (spec §21):** a linked purchase invoice is now also matched line by line against its goods
  receipt -- each item's invoiced quantity against what was received, each line's net unit price against the received
  unit cost, items the receipt never took in -- so errors in opposite directions can't cancel out in the totals.
  Enforced at posting and in the override check.
- **Separate sales-discount account (spec §11):** a new `SalesDiscountGranted` posting rule; when its debit account is
  set, invoices credit revenue at the undiscounted price and debit the discount apart, and credit notes/returns take back
  the same share of it. Without it nothing changes.
- **Cash rounding (spec §94):** `RoundingPolicy.CashRoundingIncrement` (smallest coin) and a `CashRoundingDifference`
  posting rule. A customer payment recorded with "Cash rounding" settles an invoice in full when the cash is within a
  coin of its balance; the shortfall/excess is booked and kept on the payment (`CashRoundingDifference`).
- **Recurring journals are editable** (name, lines incl. company per line, schedule; `PUT /billing/recurring-journals/{id}`),
  and the page has an Edit mode and a company picker per line (closes the "recurring-line company UI" gap).
  `RecurrenceCalendar` now holds the shared occurrence arithmetic.
- **Recurring sales invoices (spec §82):** `RecurringSalesInvoice` (customer, lines, schedule, auto-post, currency,
  company). A nightly Hangfire job (`billing-recurring-invoices`, 02:30) raises each due occurrence through the ordinary
  create (and, when auto-posting, post) handlers in one transaction with its `RecurringSalesInvoiceRun`, unique per
  occurrence (spec §164); a failing occurrence (closed period, credit block) is reported and retried. Page
  `/recurring-invoices`; permissions `billing:recurring-invoices:read/write/run`.
- **Landed cost reversal and third-party invoice link (spec §131-132):** a posted landed cost can be reversed -- each
  batch's landed unit cost comes off its receipt line and FIFO layer, the stock value loses what is still on the shelf,
  the part that left with issued goods is credited back to consumption, and accruals/expenses are reversed. A Draft
  purchase invoice from a freight forwarder/broker can be linked (`PUT .../link-landed-cost`, found automatically by
  supplier and pre-tax total) so its lines clear the landed-cost accrual; cancelling/voiding it releases the link, and a
  landed cost with a linked invoice can't be reversed.
- One migration: `AddSalesControlsReturnsRecurringInvoices`.
- Verified: new tests for sales controls (7), returns/voids/delivery credit (6), bridge COGS/returns (4), quotation hold
  (2 domain), per-line match (4), cash rounding (4), sales discount account (3), recurring invoices (5), recurring
  journal edit (1 app + 2 domain), landed cost reversal/link (4). Full suite: Domain 2004/2004, API 55/55,
  Application 2836/2837 (pre-existing EMR `VisitReasonSeed`). Frontend build clean. Live against the local API:
  new posting-rule events listed; recurring invoice created, "raise due" drafted exactly one September invoice and a
  second run none; edited to two lines; recurring journal created and edited through the API and the page (edit
  populates, save round-trips); cash rounding increment saved and shown on the rounding page. Found and fixed live: the
  recurring-invoice validator used a delegate FluentValidation cannot name (500 on create), and the recurring-journal
  form rebound stale line controls on edit. Test data, the temporary posting rule, rounding row and numbering sequence
  deleted afterwards.
- Still open from the list: company/branch leftovers (warehouse→company for the inventory bridge, company on
  quotations/orders/deliveries, tax transactions and revaluation, branch on invoices/payments, statement company
  filter), multi-currency leftovers, consolidation extras, data-scope permissions/view-price/salaries/bank-balance
  masking, dashboard drill-down/KPIs/caching.

### 2026-09-27 (company and branch leftovers, spec §47 / §7)

- **Warehouse → company.** Inventory owns warehouses and knows nothing of companies, so the link is Billing's
  (`WarehouseCompany`, one per warehouse; `GET/PUT /billing/companies/warehouses[/{id}]`, "Warehouse Companies" card on
  the Intercompany page). The inventory-to-ledger bridge now tags every receipt/issue/adjustment it posts with the
  warehouse's company -- the last untagged source of stock postings.
- **Company on quotations and sales orders** (`PricedSalesDocument.CompanyId`). An order with no company takes its
  warehouse's; one for a company shipping from another company's warehouse is refused
  (`SalesOrder.WarehouseOfAnotherCompany`). Quotation revisions and quote→order carry it; invoices raised from an order or
  delivery book to it. Company picker on the order and quotation forms.
- **Branch on invoices and payments.** Sales/purchase invoices and customer/supplier payments (incl. advances) take an
  optional `BranchId` (validated active); every line they post -- revenue, tax, receivable, cash, exchange differences,
  credit notes, returns, debit notes, credit applications and refunds -- carries it. Branch pickers on the invoice and
  payment forms.
- **Tax transactions have a company**: set from the invoice at posting (and on reversals), or given on a standalone/group
  tax transaction; the tax summary takes `companyId` (each legal entity files its own return).
- **Currency revaluation per company**: an optional `CompanyId` revalues only that company's exposure on the account
  (its lines, its own prior adjustments) and books the adjustment to it; the whole-account run still works.
- **Financial statements per company**: trial balance, balance sheet, income statement, cash flow and changes in equity
  take `companyId` (Company filter on each report page; trial balance export too).
- One migration: `AddCompanyBranchOnDocuments`.
- Verified: new tests -- branch on invoice + payment lines, unknown branch refused, statements per company, tax
  transactions/summary per company, bridge posts to the warehouse's company, order takes the warehouse's company and its
  invoice books there, conflicting warehouse refused, revaluation for one company (11 total). Full suite: Domain 2004/2004, API 55/55, Application
  2844/2845 (pre-existing EMR `VisitReasonSeed`). Frontend build clean.
  Live against the local API: company and branch created, MAIN warehouse assigned (listed) and unassigned, an invoice
  with company+branch posted with both on every line (checked in the DB), trial balance / income statement / tax summary
  for that company returned just its figures; the Warehouse Companies card, invoice Branch picker and trial-balance
  Company filter checked in the browser. Test data deleted afterwards.
- Remaining: multi-currency leftovers, consolidation extras, data-scope permissions / view-price / salaries /
  bank-balance masking, dashboard drill-down / KPIs / caching.

### 2026-09-27 (multi-currency leftovers, spec §44-46)

- **Buying/selling rates (spec §45).** `ExchangeRate` now carries a `RateType` (Average/Buying/Selling); receivables and
  receipts price at the buying rate, payables and payments at the selling rate, and valuations still at average -- each
  falling back to the average when its own type isn't recorded for the day (`DocumentCurrencies.LatestRateAsync`).
- **Fixed discounts and minimum amounts convert to the document's currency (spec §44).** A fixed-amount discount rule and
  an invoice's minimum-amount threshold are configured in the base currency; `DiscountRule.DiscountOn`/`MatchesInvoice`
  now take the document's exchange rate so a 7.09 JOD fixed discount is 10 USD on a dollar invoice booked at 0.709, not
  7.09 dollars, and a base-currency minimum is compared after converting the foreign invoice's own total into base.
- **Quotations and sales orders price in a currency** (`PricedSalesDocument.CurrencyCode`/`ExchangeRate`, shared by both
  document types). A quotation revision carries its currency and rate forward; credit exposure values an open order in
  base currency at the rate it was priced at, not the base currency's own units.
- **Advances and refunds can be held in a currency** (the base-currency-only restriction on `CustomerPayment`/
  `SupplierPayment`'s unapplied amount is gone -- `ApplyCustomerCredit`/`ApplySupplierCredit` and
  `RefundCustomerCredit`/`RefundSupplierCredit` now realize their own exchange gain/loss). An advance in dollars settles
  a dollar invoice at each side's own booked rate, the gap between the advance's rate and the invoice's posted to the
  configured `ExchangeDifferenceRealized` accounts (spec §46) the same way a payment already did; a later refund at a
  different day's rate books its own difference; an advance in one currency is refused against an invoice in another.
- **Bank accounts can be held in a currency** (`BankAccount.CurrencyCode`). A deposit or withdrawal in that account's
  currency posts to its GL account in that currency, converted to base at the day's rate; a transfer between accounts of
  different currencies now requires what arrived on the other side (`ToAmount`) since the two legs' rates never agree
  exactly.
- One migration: `AddMultiCurrencyLeftovers`.
- Verified: 6 new tests (`MultiCurrencyLeftoversTests` -- buying/selling rate fallback, fixed-discount currency
  conversion, order currency and credit exposure, advance settlement and refund with the exchange difference booked,
  bank account currency and a cross-currency transfer). Full suite: Domain 2004/2004, API 55/55, Application 2850/2851
  (pre-existing EMR `VisitReasonSeed`). Live against the local API: a Buying-rate JOD exchange rate and a JOD-currency
  bank account created and round-tripped through their list endpoints. Found and fixed live: the new test's two GL
  accounts weren't flagged `isCashAccount`, so creating either leg of the cross-currency-transfer test's bank accounts
  failed the existing cash-account check -- every other bank-account test in the suite already sets the flag, this one
  had simply been left out (the session that wrote it was interrupted before a full run caught it). Test data
  deactivated afterwards (bank accounts and GL accounts are never hard-deleted in this codebase).
- Remaining: consolidation extras, data-scope permissions / view-price / salaries / bank-balance masking, dashboard
  drill-down / KPIs / caching.

### 2026-09-28 (Reporting Currency, spec §44; closes the multi-currency backlog)

- **Business decision recorded**: multi-tenancy (§141-142) is out of scope -- this system is built for one deploying
  business with its own internal Company/Branch multi-org, not sold as multi-tenant SaaS. `Company`/`Branch` and
  Intercompany/Consolidation stay in scope and in the backlog; only the `Tenant` layer itself is dropped.
- **Reporting Currency (spec §44's last unbuilt bullet).** `Company.ReportingCurrencyCode` (optional, validated against
  an active `Currency`; `PUT /billing/companies/{id}/reporting-currency`) names a second currency a company's financial
  statements are also shown translated into, alongside the group's one shared base currency. `DocumentCurrencies.
  TranslateFromBaseAsync`/`TranslateManyFromBaseAsync` convert a base-currency total at the latest recorded *average*
  rate on or before the report's period-end date (identity when the reporting currency is the base currency);
  `ResolveReportingCurrencyCodeAsync` picks the currency explicitly asked for, else the filtered company's own
  configured one, else none -- unchanged from base-currency-only. Wired into all five Financial Statements (Trial
  Balance, Balance Sheet, Income Statement, Cash Flow, Statement of Changes in Equity): each takes an optional
  `reportingCurrencyCode` query parameter and returns its own handful of headline totals translated alongside the base
  figures, which remain the ledger of record (never posted, purely presentational). Income Statement's translated Net
  Income is withheld the same way the base figure already is for a viewer without View Net Profit (spec §61).
- One migration: `AddCompanyReportingCurrency`.
- UI: a "Companies" card on the Intercompany page lets an admin pick each company's reporting currency; the five
  report pages show a second line ("Also in {code}: ...") under their totals when the filtered company has one
  configured.
- Verified: 9 new tests (`ReportingCurrencyTests` -- explicit currency, company-default currency, explicit override of
  a company's default, base-currency identity, no-rate failure, Balance Sheet translation, invalid/clearing the
  company setting). Full suite: Application 2859/2860 (same pre-existing EMR `VisitReasonSeed`), frontend build clean.
- This closes every item the multi-currency backlog listed as remaining as of the 2026-09-27 entry above. Remaining
  work is now: consolidation extras (unrealized profit, currency translation, minority interest), data-scope
  permissions / view-price / salaries / bank-balance masking, dashboard drill-down / KPIs / caching -- exactly the
  scope of the two sessions that follow this one.

### 2026-09-28 (bank-balance masking, §60 Data Scope Permissions; re-scopes the consolidation extras)

- **Bank-balance masking (spec §61's last unmasked figure).** `GetBankReconciliationQueryHandler`,
  `ListBankReconciliationsQueryHandler` and `GetBankUnreconciledSummaryQueryHandler` now withhold their balance
  figures (`StatementEndingBalance`, `BookBalance`, `AdjustedBankBalance`, `Difference`, `UnmatchedAmount`,
  `TotalUnmatchedAmount`) from a caller without `billing:bank-balance:view`, the same way the dashboard and cash
  forecast already do -- a reconciliation's own shape (which transaction matched which statement line) is not
  itself a balance, so that stays visible. `GetReconciliationCenterQueryHandler`'s existing call site updated
  for the new constructor parameter.
- **Data Scope Permissions (spec §60 -- "User can view invoices BUT only for Hebron Branch").** New
  `BillingDataScope` (one row per user, optional `BranchId`/`CompanyId`) plus the same generic pipeline-behavior
  shape this codebase's HR/Inventory `FacilityScopeBehavior` already established: `IBranchScopedQuery`/
  `ICompanyScopedQuery` marker interfaces, `BillingDataScopeBehavior` (registered as an open MediatR behavior)
  overrides a scoped query's `BranchId`/`CompanyId` to the caller's own assignment whenever one exists and they
  lack `billing:data-scope:cross-branch:read`/`cross-company:read` -- a client can ask for a different value,
  never get it. Wired into five representative document lists (Sales Invoices, Purchase Invoices, Customer
  Payments, Supplier Payments, Journal Entries -- the last filtered by `Lines.Any(...)` since journal entries
  carry these dimensions per line, not on the header); each controller also takes optional `branchId`/`companyId`
  query parameters so an unrestricted caller can filter voluntarily. Admin CRUD: `GET/PUT /billing/data-scopes[/{userId}]`
  (`billing:data-scope:manage`), page `/data-scopes` (user/branch/company pickers, assignments table).
  One migration: `AddBillingDataScopes`. **Not yet extended** to the remaining ~46 billing list/report queries --
  this closes the spec's own literal example and proves the mechanism, the same incremental-rollout shape
  Inventory's own FacilityScope took (sixteen queries at a time, not the whole module at once, per `CHANGELOG.md`
  HIS-040).
- **Consolidation extras re-scoped, not built hollow.** Investigated unrealized-profit elimination, currency
  translation and minority interest (this session's original third target) and confirmed each is blocked on
  infrastructure that doesn't exist, not on effort: `IntercompanyTransaction` is a pure GL/monetary construct
  (`FromCompanyId`, `ToCompanyId`, `Amount`, the four GL accounts) with no `ItemId`/`Quantity`/`WarehouseId` --
  there is no link from an intercompany sale to the physical stock Inventory tracks, so there is no way to know
  which units of on-hand inventory came from an intercompany transfer to eliminate profit on. Currency
  translation needs a group spanning more than one *base* currency, and this architecture's own `Company` doc
  comment is explicit that "the companies share one chart of accounts and one base currency." Minority interest
  needs an ownership-percentage concept between companies that doesn't exist. Spec §50 itself frames all three
  as forward-looking ("يجب التفكير مستقبلاً بدعم" -- "should think about supporting in future") and minority
  interest explicitly "when needed" -- building any of them now would mean inventing a disconnected, unusable
  feature (an elimination with nothing real to eliminate) rather than closing a real gap. Correctly deferred
  until an actual intercompany goods-transfer feature and/or a multi-base-currency group exists to hang them off.
- Verified: 16 new tests (bank-balance masking x2, `BillingDataScopeBehaviorTests` x4, `BillingDataScopeTests`
  x13 across resolver/admin-CRUD/list, journal-entry branch/company filter x1 -- some counted in both groups).
  Full suite: Application 2875/2876 (same pre-existing EMR `VisitReasonSeed`), Domain and API test projects and
  the frontend build clean.
- Remaining: the incremental data-scope rollout to more lists, View Selling Price / View Salaries permissions
  (not modelled), consolidation extras (blocked as above), dashboard drill-down / KPIs / caching.

### 2026-09-28 (dashboard drill-down, branch/department cuts, top products, inventory KPIs; closes the 3-session plan)

- **Account -> journal -> source document drill-down (spec §75, §151).** New `GET /billing/reports/account-activity`
  (`billing:journal-entries:read`): every Posted/Reversed Journal Entry line for one account within a date range,
  optionally filtered to a company/branch, each carrying the entry's own `SourceType`/`SourceId` (spec §87) --
  the document that posted it (a Sales Invoice, a Customer Payment, ...), or null for a hand-keyed entry. No new
  read model: a straight join over `JournalEntryLines`/`JournalEntries`, the same "derive, don't store" precedent
  every other reporting handler here follows. Page `/account-activity` (reached by query params, not a nav item --
  it's a drill-down destination) shows the lines, expands a row to that entry's own full line detail (reusing the
  existing `GET .../journal-entries/{id}`, previously wired in the service but never called from any page), and
  links each source type to the screen that manages it, from a table of 30-odd spec `SourceType` strings to a
  human label and route. Trial Balance and Income Statement now link each account row into it (since-inception and
  fiscal-year-scoped date ranges respectively, matching each statement's own scope); Balance Sheet/Cash Flow/Changes
  in Equity not yet wired -- the same incremental-rollout shape the data-scope permissions took last session.
- **Branch/department revenue cuts and Top Products (spec §74).** The dashboard's existing ledger read now also
  selects each line's `BranchId`/`DepartmentId`; year-to-date revenue lines are grouped by each (in memory --
  branches/departments are small master data, and the reference tables can't be joined to the ledger's `Movement`
  in one shared query) into `RevenueByBranch`/`RevenueByDepartment`, pooling untagged lines under a null id/code/name
  rather than dropping them. **Top Products** mirrors the existing Top Customers/Suppliers pattern exactly: posted
  Sales Invoice lines with an `ItemId`, grouped and summed by item, top 5 by net amount.
- **Inventory KPIs on the Billing dashboard (spec §203).** Composes Inventory's own `GetInventoryKpisQuery` directly
  (the same "call the handler, skip the outer pipeline" composition `GetReconciliationCenterQueryHandler` already
  uses for cross-subledger sections) when the caller holds `inventory:analytics:read` -- a separate module's grant,
  not a billing one; null (the section doesn't render) without it. Verified against real Postgres (see below):
  `GetInventoryKpisQueryHandler`'s own `DateTimeOffset` range query does not translate under this codebase's
  lightweight SQLite test fixture, a known, already-documented limitation (`PostgresFixture`'s own doc comment,
  "twenty-two inventory handlers materialise a whole table to work around it" -- this one doesn't), not something
  this session introduced or needed to fix to compose it correctly against the real database.
- One new query, no migration.
- **Reporting-table caching (§151) deliberately not built.** Every report and the dashboard already compute live,
  specifically so a figure "can never disagree with the statements it drills down to" (this file's own words from
  when the dashboard was first built, 2026-09-26). A cache table trades that correctness-by-construction guarantee
  for a performance optimization against a load problem nobody has measured on this system -- the same
  "when needed" reasoning Session 2 applied to minority interest. Revisit if a real deployment's data volume
  actually makes the dashboard slow.
- Verified: 12 new tests (`GetAccountActivityQueryHandlerTests` x3, `FinancialDashboardTests` +3 for cuts/top
  products/permission-gating, `FinancialDashboardInventoryKpiTests` x2 against real Postgres). Full suite:
  Application 2882/2884 (the pre-existing EMR `VisitReasonSeed` failure, plus one confirmed-flaky, unrelated
  webhook-delivery-ordering test that passes in isolation -- not a regression), frontend build clean.
- **This closes the 3-session closing plan** (§44-46 multi-currency, §49-50/§60/§61 data-scope and masking, §74-77
  dashboard) agreed 2026-09-27. Remaining, all correctly out of scope or deferred with a stated reason rather than
  simply undone: multi-tenancy (business decision, single deploying company), consolidation's unrealized-profit/
  currency-translation/minority-interest (blocked on infrastructure -- item-level intercompany stock linkage, a
  second base currency -- that doesn't exist, spec §50 itself frames them as forward-looking), the data-scope
  rollout to more lists, View Selling Price/Salaries permissions, and reporting-table caching (no measured need).

### 2026-10-11 (profitability by dimension, spec §76; data-scope rollout continued, spec §60)

- **Profitability by dimension (§76)**: `GET /api/v1/billing/profitability?dimension=&from=&to=` cuts posted
  activity by Branch, Department, Project, Cost Center, Profit Center, Business Unit or Sales Channel. Revenue, cost
  of sales (the Inventory posting map's consumption accounts), other expenses, gross profit, margin % and net profit
  per dimension value, with untagged postings pooled as their own row. Definitions match the dashboard's. Cost,
  margin and net profit are withheld without their §61 grants; the new permission `billing:profitability:read` is
  seeded. **Not built, deliberately:** Customer, Product, Item Category, Supplier and Salesperson cuts -- none of them
  is on the journal line, so each needs cost attributed back to its source document first (a design decision on how
  delivered stock is costed per customer/product), not just a query. No frontend page yet.
- **Data-scope rollout (§60)**: accruals, tax transactions, bank accounts, petty cash funds, currency revaluation
  history, fixed assets, sales orders, quotations, landed-cost allocations and recurring sales invoices now honour
  `BillingDataScope`'s company restriction (commits `abbc83ba`, `35d66276`). Still open: the remaining list queries
  and the report queries, which need a decision on whether statements filter by company.
- Verified: `dotnet build` clean; Application Billing tests 871/871 (after the rollout) and 13/13 profitability and
  dashboard tests; API tests 116/116. The profitability tests cover the per-dimension cut, the untagged pool, grant
  masking, date range exclusion and inverted-range rejection.
- **Landed cost in foreign currency (spec §44-45)**: a landed-cost charge can be billed in a currency. `Amount` stays the
  base-currency figure the allocation spreads and posts; `CurrencyCode`, `DocumentAmount`, `ExchangeRate`,
  `ExchangeRateDate` and `ExchangeRateSource` record what was billed and at what rate. Conversion uses the same
  `DocumentCurrencies` resolution as purchase invoices (typed rate, else latest selling rate on the allocation date).
  Migration `AddLandedCostChargeCurrency` adds the columns and backfills `DocumentAmount` for existing charges.
  A third-party invoice links to a charge only when both are in the same currency **and** at the same rate: the accrual
  is credited at the charge's rate, so an invoice at another rate would leave a residual with no booked home. That is a
  deliberate refusal, not a gap in the match -- the fix for a real rate difference is a decision on FX on accrual
  clearance, which is not made here. **Not done:** the landed-cost page has no currency/rate inputs yet (API only).
- **Open issue found while generating the migration:** the EF model has changes to `SalesReturns` /
  `SalesReturnLines` (renamed/dropped columns, indexes, foreign keys) that have no migration in the committed
  history. This migration was therefore written by hand, containing only the landed-cost columns, rather than from
  `migrations add`. Those SalesReturn changes still need their own reviewed migration before the next deploy.
- Verified: build clean; Application Billing 878/878 (incl. 2 new landed-cost tests and 5 profitability tests);
  API 116/116. Migration SQL checked with `dotnet ef migrations script` between the last migration and this one --
  it contains only the five `LandedCostCharges` changes and the backfill.
- **Drill-down on Balance Sheet, Cash Flow and Changes in Equity (spec §75)**: every account row now links to
  `/account-activity`, the same drill-down Trial Balance and Income Statement already had. Balance Sheet and Changes in
  Equity balances are since inception, so their links run from the earliest fiscal year's start; Cash Flow lines are
  period activity, so their links run from the selected fiscal year's start, matching the Income Statement. Verified by
  building `his-billing` (only pre-existing warning: `delivery-note-list.page.ts`); not browser-tested.
- **Profitability page (spec §76)**: `/profitability` in the Financial Statements group. Pick a dimension (Branch,
  Department, Project, Cost Center, Profit Center, Business Unit, Sales Channel) and a date range; the page shows each
  value's revenue, cost of sales, gross profit, margin %, other expenses and net profit, with totals. Restricted figures
  show as "Restricted" and are withheld from the totals too. Guarded by `billing:profitability:read`. Verified by
  building `his-billing`; not browser-tested.
- **Rounding carry-over and landed-cost shares (spec §94)**: a part-quantity carried onto a later document (a part
  invoice from a sales order, a part delivery, a revised quotation) now rounds its share of a fixed line discount by
  the Line rule, and its share of a fixed header discount by the Invoice rule, instead of always 4 dp half-even. Landed
  cost shares round by the Line rule and third-party tax by the Tax rule. With the default rounding policy every figure
  is unchanged. Posting re-reads the policy, so a shares rounding change between draft and post moves a line by at most
  one rounding step and the charge still adds back exactly. Verified: domain 50/50 (2 new), Application Billing 878/878.
- **Data-scope rollout, final company-owned lists (spec §60)**: recurring journal templates and prepaid schedules now
  honour the caller's company restriction. A prepaid schedule carries its own company; a recurring journal template
  has no company of its own (it is set per line), so it is listed when any of its lines belongs to the caller's company.
  Budget lines are not company-owned (they are scoped by department/branch/project), so they are not restricted here.
  Verified: Application Billing 878/878.
- **Credit "Warn" kept on file (spec §13, §124-125)**: a document that goes through under a Warn policy now leaves a
  `CreditLimitApproval` record with the new status `Warned`, carrying the exposure and limit at the time, the same as an
  override does -- previously the breach existed only in the preview. A record is written each time the document passes
  a credit check over the limit (submission, confirmation, delivery), since each is a separate event. The status is
  stored as text, so no migration. Verified: credit/sales order/quotation tests 96/96, full Application Billing 878/878.

### 2026-10-12 (money precision check, spec §92-93)

- Checked rather than presumed: no `float` or `double` type, cast or `Math.Pow`/`Math.Sqrt` in the Billing domain or
  application code (the only matches are the words "float" and "double-entry" in comments). Of the 563 `decimal`
  properties in the EF model, 560 have an explicit column precision; the three unbounded `numeric` columns are
  pharmacy/EMR dose fields (`DoseValue`, `DoseConversionFactor`, `PrecipitationFactorPerUnit`), not billing money.
  Every billing money column holds at least 4 decimals (`numeric(18,4)`, rates `numeric(18,8)`, tax rates
  `numeric(9,4)`); the only billing columns below 4 decimals are commission percentages (`numeric(5,2)`) and an FTE
  figure, which are not money. Not checked: every division in domain arithmetic is rounded (that needs a code review,
  not a scan), and the Angular pages add amounts as JavaScript numbers, so totals computed in the browser are binary
  floating point (the profitability page's totals row is one) -- display only, the ledger figures come from the API.

### 2026-10-12 (SalesReturn migration history repaired)

- Resolves the "open issue" noted under the 2026-10-11 landed-cost entry. The drift was not a missing migration: two
  migrations on this branch both created `SalesReturns` / `SalesReturnLines` in different shapes --
  `20260927152929_AddSalesControlsReturnsRecurringInvoices` (delivery-note based, matching the domain model) and
  `20260930111324_AddSalesReturnsDeliveryVoidCogsQuotationApproval` (invoice based, from a parallel branch). Applied in
  order, the second `CREATE TABLE` would have failed on any database built from the full history, and the model
  snapshot had been left in the invoice-based shape.
- Neither migration had reached `main`, so nothing deployed had applied them. The fix edits history instead of adding a
  corrective migration (which would have had to rename `TaxAmount` to `CreditAmount` and an invoice-line id to a
  delivery-note-line id, nonsense over real rows): the later migration now only adds `DeliveryNotes.VoidedAt`, and the
  model snapshot was regenerated to the delivery-note-based shape. Migration ids are unchanged.
- Verified: the full migration script (`dotnet ef migrations script`) creates each SalesReturn table exactly once, with
  the columns the model has; solution builds; sales return/delivery/order tests 25/25; API tests 116/116.
  **Caveat:** if either migration was ever applied to a database outside `main` (a developer or staging database), that
  database's `SalesReturns` shape is whichever ran first and needs to be dropped and re-migrated, not patched.

### 2026-10-12 (Pharmacy -> Billing patient charge bridge, spec §41; branch `billing-patient-charge-bridge`)

- **Gap closed:** Pharmacy has always published `Pharmacy.DispenseLine.Charged.v1` / `...ChargeReversed.v1` ("Billing
  consumes", "Billing decides" on price) but nothing in Billing subscribed, so a dispensed medication never became a
  patient charge.
- **Capture:** `PharmacyChargeCaptureHandler` subscribes to both events (inbox guard, then the charge's own unique
  `(SourceType, SourceId)` as the second line) and records a `PatientCharge` -- patient, encounter, item, quantity, no
  price. A reversal takes quantity off an open charge (withdrawing it at zero); after invoicing it is recorded as
  `CreditDueQuantity` rather than altering an issued invoice. A reversal for a line never captured is logged and dropped.
- **Invoicing:** `POST billing/patient-charges/invoice` (`InvoicePatientChargesCommand`) bills an encounter's or a
  patient's open charges on one draft sales invoice to a chosen customer, one line per item, priced from a chosen price
  list as of the invoice date at the combined quantity. An item the list does not price stops the whole invoice; the
  invoice and every charge it bills are saved together. Cancelling or voiding that invoice reopens its charges.
  `GET billing/patient-charges` lists them. New permissions `billing:patient-charges:read` / `:invoice`.
- **Deliberately not decided here:** which customer pays is chosen at invoicing (patient account, insurer, employer) --
  there is still no patient-to-customer link; there is no default price list or tax code; the trigger is dispense, not
  administration; treatment and procedure prices have no source (still keyed as free lines); credit due after
  invoicing is only flagged, not turned into a credit note automatically; no frontend page yet.
- Migration `AddPatientCharges` is a single `CREATE TABLE` (checked with `dotnet ef migrations script`).
- Verified: build clean; Billing 884/884 (6 new bridge tests), domain 5 new tests, API 116/116. The list query orders
  by a `DateTimeOffset`, which the SQLite test fixture cannot translate, so it is not covered by a test.
- **Patient-to-customer link and default price list (follow-up on the same branch):**
  - `Customer.PatientId` (nullable, unique among customers that have one) marks an account as one EMR patient's own;
    `PUT billing/customers/{id}/patient` links or clears it and refuses a patient who already has an account. Held as a
    plain id, so billing still has no foreign key into clinical tables.
  - Invoicing with no customer named bills the patient's own account: the one linked to them, else one created from the
    patient record (`PAT-<MRN>`, name from the patient, no credit limit, immediate terms). Pricing is checked first, so
    an invoice that cannot be priced never creates an account. Charges of several patients need a customer named.
    Naming a customer still bills an insurer or employer.
  - `PatientChargePolicy` (one row) holds the default price list; `GET/PUT billing/patient-charges/policy`, permission
    `billing:patient-charges:manage`. Invoicing uses the named price list, else the default, else refuses with
    `PatientCharges.NoPriceList`.
  - Migration `AddPatientAccountLinkAndChargePolicy`: one column, one table, two indexes (reviewed from the generated
    file). `InvoicePatientChargesCommand` changed shape: customer and price list are now optional and the fiscal
    period and date come first.
  - Still open: no default tax code (lines are untaxed unless a tax code is named), an auto-created account has no
    contact data beyond the patient email, and there is still no frontend page.
  - Verified: build clean; Billing 892/892 (14 bridge tests), domain 2058/2058, API 116/116.
- **Patient Charges page:** `/patient-charges` under Sales in the billing app (guarded by
  `billing:patient-charges:read`). Lists charges filtered by status, encounter id and patient id, shows credit due, and
  links an invoiced charge to its invoice; the default price list is set on the page for holders of
  `billing:patient-charges:manage`, and holders of `billing:patient-charges:invoice` can invoice the filtered
  encounter's or patient's open charges (customer and price list optional, fiscal period and date required). Verified
  by building `his-billing` only (pre-existing warning in `delivery-note-list.page.ts`); not browser-tested. Patient and
  encounter are filtered by id because the billing app has no patient lookup.
- **Default tax code and credit note on return (same branch):**
  - `PatientChargePolicy.DefaultTaxCodeId` (set with the price list on `PUT billing/patient-charges/policy`, validated
    active): invoicing uses the tax code it names, else the default, else bills untaxed. Limitation: with a default set
    there is no per-invoice "untaxed" -- clear the default for that.
  - **Credit on return.** A return after invoicing no longer only flags the charge. When the invoice is posted and a
    fiscal period is open on the return date, the consumer raises one customer credit note against the invoice for the
    returned quantity at the invoice line's gross value per unit (tax included, so the credit note's ordinary posting
    takes back revenue and output tax proportionally), and records it on the charge (`CreditedQuantity`,
    `CreditNoteId`). The charge change, the inbox row and the credit note commit in one save; if the note is refused
    the quantity goes back to credit due and the return is still recorded. A return on a draft invoice, with no open
    period, or past what is still owed stays credit due; `POST billing/patient-charges/credit-returns`
    (`billing:patient-charges:credit`) credits what is waiting once that is resolved.
  - Migration `AddPatientChargeCreditsAndTaxDefault`: three columns, two indexes, two foreign keys (reviewed).
  - Page: tax-code default beside the price list, a Credited column and a Credit action per charge (uses the fiscal
    period and date from the invoice card).
  - Still open: a return on an invoice that was already paid past the credit is flagged, not refunded; the credit
    note's own description is generic; the page is build-verified, not browser-tested.
  - Verified: build clean; Billing 898/898 (20 bridge tests), domain 2063/2063, API 116/116.
