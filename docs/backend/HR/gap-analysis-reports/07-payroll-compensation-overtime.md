# Gap report: Payroll, Compensation, Overtime, Reconciliation (spec sections 16-18, 48)

## 16.3 Payroll Run Lifecycle — HIGH PRIORITY
**Actual states**: Draft→DataCollection→Calculated→Validated→ExceptionReview→PendingApproval(HR stage→Finance stage)→Finalized→Locked→BankPaymentGenerated→Posted, +terminal Rejected/Cancelled/Reversed. Richer than spec's 7-state list. ✅ Superset, no missing concept.

**✅ Finalized/Locked immutability genuinely enforced in the domain (not just UI).** `PayrollRun.cs` guard-then-throw on every transition. Once `Lock()` succeeds: `Payslip.Recalculate()` throws unless status==Calculated; `AddManualPayslipLineCommandHandler` rejects unless Calculated; `PayslipsController` has NO edit/update endpoint at all; `PayrollRunsController` has no PUT/PATCH reopening a locked run; `Cancel()` explicitly throws for Finalized/Locked/BankPaymentGenerated/Posted. Correction path = Void/Reverse on Payslip, or new PayrollRun via AdjustsPayrollRunId, or Reverse() at run level. Matches spec's "no silent rewrite."

**⚠️ Retroactive/off-cycle mechanism is a LABEL, not a delta engine — HIGHEST RISK finding in payroll.** `PayrollRunType` includes OffCycle/Retroactive/BackPay/etc, `AdjustsPayrollRunId` links correcting run to original — but `CreatePayrollRunCommandHandler.cs` only validates the referenced run exists. `PayrollCalculationRunner.CalculateForEmployeeAsync` NEVER reads `RunType`/`AdjustsPayrollRunId` — a Retroactive/OffCycle run does the exact same full-period calc against CURRENT data as a Regular run. No delta-against-original-period logic exists anywhere. `ReversePayrollRunCommandHandler`'s own doc comment admits: reversing doesn't credit loan balances back, generically negates every line without re-deriving domain-specific side effects — "an honest scoping gap." §48.3's "calculate delta, not blindly repay full prior values" is NOT implemented.

## 16.4 Payroll Validation and Exceptions — ⚠️ Thin
Only 3 of 9 spec checks wired into calculate/validate pipeline:
- ✅ Large variance vs prior period (fixed 15% threshold on gross).
- ✅ Unapproved/unvalidated overtime flagged.
- ✅ Employee without active contract → excluded + exception.
- ❌ Missing bank/payment data — exists only in a SEPARATE dashboard (`GetDataQualityDashboardQueryHandler`), not a payroll-run gate.
- ❌ Negative/abnormal net pay — no check found.
- ❌ Duplicate recurring component — no check found.
- ❌ Unresolved attendance exceptions above threshold — no gate; validate/exception-review handlers are pure status-transition stubs with zero added logic.
- ⚠️ Terminated employee after end date — handled via silent exclusion (EmploymentStatus != Active filtered out), not a flagged review item.

## 16.5 Payslip
- ✅ YTD/accumulator values shown (`Payslip.YtdGrossEarnings/YtdTotalDeductions/YtdNetPay`).
- ❌ Bank/payment reference masking — NOT implemented anywhere. `PayslipDto` doesn't even carry a bank reference. Worse: `payroll-bank-payment-detail.page.ts` renders full `bankAccountNumberSnapshot` UNMASKED. No masking helper exists anywhere in frontend/his-hr.
- ⚠️ "Generation version" — no explicit version counter, only implicit history via soft-deleted prior lines on recalc.

## 16.6 Finance Integration — ⚠️ Stops short of real integration
`PayrollJournalEntry`/`PayrollJournalLine` produce grouped debit/credit lines by account code via `PayrollAccountMapping` (supports CostCenterId) — structurally ✅. Entity's own doc comment admits: "a correct, queryable/exportable journal a human keys into a real GL... no GL/accounting system exists anywhere in this build to post into."
- ✅ Journal lines by account/cost-center mapping exist.
- ❌ No immutable posting batch ID/reconciliation checksum for the journal (only bank-payment batches have that).
- ❌ No Finance acknowledgement/integration channel — manual re-key, not a supported integration.

## 17.1 Salary Structures — ✅
`EmploymentContract.UpdateDraftTerms()` only mutates while Status==Draft. Once activated, changes require a new versioned contract (Version/SupersedesContractId/RevisionType) — no overwrite of active/historical salary.

## 17.4 Loans and Salary Advances — ❌ Single mutable balance, not a ledger
`EmployeeLoan.Balance` is one mutable decimal, decremented in-place by `ApplyInstallment()`. **No `LoanRepayment`/`LoanInstallment` entity exists anywhere** (confirmed via grep). `PayrollCalculationRunner` works around this via a synthetic PayslipLine naming convention (loan ID embedded in ComponentNameSnapshot) instead of a real ledger row — fragile substitute; repayment history only reconstructable by scanning payslip lines across all runs. Direct miss vs §17.4's "ledger of repayments."

## 18.1-18.3 Overtime — Mixed
- ✅ **18.2 actual-attendance reconciliation genuinely implemented.** `OvertimeRequest.ValidateAgainstAttendance()` requires Approved first; `PayrollCalculationRunner` only pays `OvertimeStatus.Validated` rows; Approved-but-not-validated rows surface as a payroll exception. Approved overtime does NOT go straight to payroll.
- ❌ **No double-counting prevention (explicit spec requirement).** `AttendanceCalculator.cs` computes overtimeMinutes/nightMinutes/weekendMinutes/holidayMinutes as INDEPENDENT, OVERLAPPING buckets from the same worked window — a shift worked at night+weekend+holiday produces full non-mutually-exclusive counts in ALL FOUR buckets simultaneously. If PayrollComponents are configured for all 4 rates, all 4 apply to the same physical minutes with no incompatibility/stacking rule.

## 48.1 Payroll Control Totals — ⚠️ Partial
`PayrollRunAggregator` computes gross/deductions/employer-contributions/net-pay + run-over-run variance, but only at aggregate run level — not broken out by legal entity/facility/dept-cost-center/currency as spec lists; no separate overtime/on-call/premium totals or loans-recovered/remaining as distinct control-total lines.

## 48.2 Reconciliation Gates — ❌ Largely absent
- ❌ No deterministic checksum/batch ID at finalization (only a FinalizedAt timestamp).
- ❌ No Finance-rejects-posting-batch retry/failure state machine on `PayrollJournalEntry` (no status field at all, just PostedAt).
- ✅ Payment/bank confirmation correctly isolated: `ReconcilePayrollBankBatchCommandHandler.cs` reconciles via `PayrollBankPaymentLine.Status` without mutating Payslip/PayrollRun amounts.
- ⚠️ "Unresolved exceptions exposed before finalization" — `HasExceptions`/`ExceptionSummary` recorded, `CompleteExceptionReview()` is a required distinct step, but nothing actually BLOCKS `SubmitForApproval`/`AdvanceApproval` when HasExceptions==true — informational flag, not a hard gate.

## 48.3 Retroactive and Off-Cycle Payroll — ❌ (restates 16.3)
Off-cycle runs ARE separately created/numbered/finalized (mechanically satisfies that part). But core requirement — delta calc against original period, source-period traceability, restriction to authorized reasons — NOT implemented. No code path computes "new minus original"; AdjustsPayrollRunId stored but never read by the calc engine or surfaced on payslip UI.

## Priority Summary Table
| Area | Status |
|---|---|
| Finalized-run immutability (backend-enforced) | ✅ Solid |
| Retro/off-cycle = real delta engine | ❌ Missing — label only, full recompute |
| Reversal = delta-aware correction | ❌ Blunt full-negation |
| Automated pre-finalization validation exceptions | ⚠️ 3 of 9 checks wired |
| Reconciliation checksum/control-total at finalization | ❌ Missing |
| Finance posting acknowledgement loop | ❌ Manual re-key only |
| Loan repayment ledger | ❌ Single mutable balance field |
| Overtime vs actual attendance reconciliation | ✅ Genuinely implemented |
| Overtime/night/weekend/holiday double-counting prevention | ❌ Missing |
| Payslip YTD | ✅ Implemented |
| Payslip bank reference masking | ❌ Missing (unmasked elsewhere in UI too) |
| Salary structure historical immutability | ✅ Effective-dated versioning |
