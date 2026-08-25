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
| 2 | Accounting Model | §1, §2, §6, §7, §8, §9, §11, §156-158 | **In Progress** — double-entry balance rule, JE lifecycle, and reversal-based correction now run for real through the API, not just domain unit tests; §6 Financial Statements, §7-9 Dimensions/Cost/Profit Centers not started |
| 3 | Database Architecture | §93, §150, §219, §220 | **In Progress** — `billing` schema + all 7 tables (6 Step-1 + `ExchangeRates`) migrated (see below) |
| 4 | Accounting Rules | §83-84, §114, §175 | **In Progress** — posting-account-only and active-account checks enforced on every line, plus real exchange-rate-based conversion for non-base-currency lines (was a hard rejection last session); no configurable Accounting Rules Engine or Posting Profiles yet (rules are hardcoded in the command handler, not data-driven) |
| 5 | Posting Engine | §85-88, §165-167, §172-174 | **In Progress** — Create/Submit/Approve/Post/Cancel/Reverse working end-to-end against the live API, period-closed gate enforced at Post time; no Financial Events/Outbox Pattern (§165-167) — other modules can't yet trigger a posting, only manual JE creation exists |
| 6 | Financial Dimensions | §7, §8, §9 | Not Started |
| 7 | Fiscal Periods | §4, §5, §116-119 | **In Progress** — full CRUD + lifecycle (Open/SoftClosed/Closed/Locked) working end-to-end (§4 only; §5 Opening Balances and §116-119 Period-End Closing Checklist/Accruals/Prepayments not started) |
| 8 | Security / Audit | §55-64, §103, §192-195 | **In Progress** — 14 permissions exist across Accounts/Currencies/Fiscal Years/Fiscal Periods/Journal Entries, including maker-checker-style separation (`journal-entries:write` for drafting vs. `journal-entries:approve` for approve+post) and 2 distinct high-privilege Reopen permissions; Reopen actions write a real audit trail entry. No RBAC data-scoping, no configurable approval workflow engine yet |
| **Phase 2 — Sales + Purchasing + Inventory** | | | |
| 9 | AR / AP | §10-15, §78-81, §104 | Not Started |
| 10 | Inventory (accounting integration) | §22-27, §129-131, §190-191 | Not Started (Inventory module itself exists; its *accounting* integration doesn't) |
| 11 | Sales | §16-19, §124-125, §184 | Not Started |
| 12 | Purchasing | §20-21, §122-123, §185 | Not Started |
| 13 | Cash / Bank | §28-35, §180-183 | Not Started |
| **Phase 3 — Advanced Finance** | | | |
| 14 | Tax | §39-41 | Not Started |
| 15 | Assets (Fixed Assets) | §36-38 | Not Started |
| 16 | Budget | §51-54 | Not Started |
| **Phase 4 — Analytics + Automation** | | | |
| 17 | Reporting | §68-77, §196-203 | Not Started |
| **Phase 5 — Enterprise Extensions** | | | |
| 18 | UI | §138-140 | **In Progress** — five real screens (Chart of Accounts, Currencies, Exchange Rates, Fiscal Years & Periods, Journal Entries with full lifecycle actions), everything else still nothing |
| 19 | Integrations | §95-101, §208-210 | Not Started |

Cross-cutting concerns that apply across *every* step above, per spec (not a single step to
"finish" and move past): Multi-Currency (§44-46, **in progress** — real `ExchangeRate` lookup and
conversion now runs on every Journal Entry line, but no FX gain/loss (§46) or period-end
revaluation yet), Multi-Company/Consolidation (§47-50), Discount
Engine (§42-43), Document Numbering (§65-67), Idempotency/Concurrency (§89-91), Money/DB Precision
& Rounding (§92-94), Master Data Management (§105-111), Business Document State Machines (§112),
Validation Engine (§113), Reconciliation Center (§115), Reference System (§159), Change History
(§161), Background Jobs/Outbox (§162-167), API Versioning (§168), Error Handling (§169-171), CQRS
Readiness (§152), DDD (§153).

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
