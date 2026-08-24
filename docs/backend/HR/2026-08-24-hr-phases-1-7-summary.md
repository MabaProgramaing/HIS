# Hospital HRMS — Phases 1–7 Summary

Date: 2026-08-24
Companion to the full progress log at `docs/backend/HR/2026-08-24-hr-roadmap.md` (which has entity-level
detail, exact verification steps, and every bug found/fixed per phase). This file is the quick-scan
overview: what each phase built, in one page instead of several thousand lines.

All 7 phases below are backend (.NET Clean Architecture: Domain → Application → Persistence → API) +
frontend (`his-hr` Angular app) + real HTTP and browser verification + committed and pushed to `Arikat`.

---

## Phase 1 — Foundation

**Organization Management**: Organization, Facility, OrgUnit (self-referencing hierarchy — Campus/
Building/Floor/Department/Ward/... via one `OrgUnitType` enum), CostCenter.

**Job Architecture & Workforce Planning**: JobFamily, JobGrade, Job, WorkforceEstablishment (approved
headcount plan), Position (one budgeted seat, enforces the approved-headcount cap).

**Employee Core**: Employee (master profile), EmploymentAssignment (append-only position/manager/FTE
history ledger — every hire/transfer/terminate is a closed-and-reopened period, never a destructive
overwrite).

Frontend: Organizations/Facilities/Org Units/Cost Centers, Job Master Data, Jobs, Workforce Plan,
Positions, Employees — full hire/transfer/terminate flow.

---

## Phase 2 — Employment Lifecycle Setup

**Contract Management**: EmploymentContract (Draft→Active→Suspended/Terminated/Expired, plus Superseded
on renewal/amendment — version/supersede pattern reused in every later phase).

**Onboarding**: OnboardingTemplate (scoped by Job/Employee Type/Org Unit/Facility) + OnboardingInstance/
OnboardingTaskInstance (tasks snapshotted at start, immune to later template edits).

**Probation**: ProbationRecord + ProbationReview (checkpoint reviews, optional outcome: Confirm/Extend/
Improvement Plan/Terminate).

**Document Management**: EmployeeDocument — versioned, SHA-256 integrity hash, generic
`RelatedEntityType`/`RelatedEntityId` link reused by every later phase's attachments (this build's first
file-storage capability).

**HR Letter Generation**: LetterTemplate + GeneratedLetter (`{{Placeholder}}` merge against real employee/
position/contract data, merged output frozen at generation time).

Frontend: Contracts, Onboarding (templates + checklists), Probation, Employee Documents, Letters.

---

## Phase 3 — Recruitment/ATS

RecruitmentRequisition (4-stage approval chain: Department Manager→HR→Finance→Executive) → Candidate →
JobApplication (17-stage pipeline, append-only stage-history ledger) → Interview (panel + scorecards) →
Offer (version/supersede) → PreEmploymentCheck (11 mandatory checks) → **Hire** closes the loop into a
real Employee built from the candidate + accepted offer.

Frontend: Requisitions, Candidates, Pipeline (applications + recruitment analytics), a tabbed
application-detail page covering the whole pipeline for one candidate, candidate comparison.

---

## Phase 4 — Credentialing & Clinical Privileging

Credential (License/Certification/BLS-ACLS/etc. unified via one category enum) + CredentialVerification
(primary-source-verification workflow) + version/supersede renewal. ClinicalPrivilege catalog +
PrivilegeRequest (5-stage approval chain: Credential Review→Dept Head→Medical Director→Credentials
Committee→MEC) → PrivilegeHistory grant (suspend/reinstate/revoke). OppeEvaluation/FppeEvaluation
(ongoing/focused practice evaluation). JobDescription (version/supersede + signed acknowledgement).
Competency/PositionCompetency/EmployeeCompetency/CompetencyAssessment (current-state + append-only
assessment ledger). Credential Expiry is a real callable query, not a fake alert.

Frontend: Credentials, Privileging (catalog + requests + 5-stage approval), OPPE, FPPE, Job Descriptions,
Competencies.

---

## Phase 5 — Attendance & Time

RawAttendanceTransaction (strictly append-only, no Update/Delete ever) feeds the **Attendance Engine** — a
pure `AttendanceCalculator.Calculate` (no I/O) fed by an Application-layer runner that resolves the
employee's shift, timezone, and holiday status, then classifies working/late/early-leave/overtime/night/
weekend/holiday minutes into one `AttendanceRecord` per employee/day. Shift (templates with weekend/
night-window/grace-period rules as fixed fields) + EmployeeShiftAssignment (effective-dated). PublicHoliday
(facility-scoped or global). BiometricDevice (vendor-agnostic catalog, one normalized ingestion endpoint).
AttendanceAdjustmentRequest (2-stage Manager→HR approval, overlays corrected times without ever touching
raw punches).

Frontend: Shifts, Public Holidays, Biometric Devices, Attendance (records + raw punches + on-demand
recalculate), Attendance Adjustments.

Two real bugs found and fixed via HTTP verification: the engine reading its own just-ingested punches
before they were saved (save-before-reread), and a night-shift-with-overtime punch landing on the wrong
calendar day.

---

## Phase 6 — Rostering

RosterRequirement (min headcount per Org Unit/Shift/Job/day) drives the **Roster Rule Engine**
(`RosterConflictDetector`): understaffing, double-booking, rest-period/consecutive-day violations, expired
credentials/competencies (reusing Phase 4 data) — all `Blocking`/`Critical`/`Warning` severities.
RosterPeriod runs a 7-state lifecycle (Draft→Review→Approval→Published→Modified→Locked→Closed); Publish is
refused while any unresolved Blocking conflict exists. RosterEntry (per-date/shift assignment, nullable
employee = open shift) + RosterEntryChangeLog (only logged once a period is Published — normal drafting
isn't tracked). ShiftSwapRequest (Swap/Offer/Pickup, always needs a named target employee).
OnCallAssignment/OnCallActivation (real call/response/arrival timestamps). CallBackEvent (worked
hours/compensation captured as real data for a future Payroll module). OvertimeRequest (validates against
Phase 5's real `AttendanceRecord.OvertimeMinutes`).

Frontend: Roster Requirements, Roster Periods (+ full lifecycle detail page), Shift Marketplace, On-Call,
Call-Back, Overtime.

Real bugs found: two pages pointed at stylesheets missing classes their templates needed (rows/tables
rendered completely unstyled) — caught only by actually looking at the rendered page, not by build/lint.

---

## Phase 7 — Leave & Absence

LeaveType (HR-editable catalog, not a fixed enum — spec explicitly wants "unlimited leave types").
LeavePolicy — every field spec §47 lists (eligibility, entitlement, accrual, carry-forward, min/max
request days, attachment requirement, approval workflow, encashment, negative-balance policy) as fixed
columns, scoped the same way OnboardingTemplate is (most-specific-match wins). **LeaveBalance +
append-only LeaveLedgerEntry**: `RemainingBalance` is never edited directly — every movement goes through
`LeaveLedgerPoster`, the one code path allowed to touch both, so the ledger and the balance can never
drift apart. LeaveRequest (create→submit→approve/reject/cancel, one call to Pending like Phase 5's
adjustment requests; days and approval-chain length both snapshotted at submission). AbsenceRecord — a
real classifier (`AbsenceReconciliationRunner`) that auto-assigns ApprovedLeave/NoShow/PartialAbsence/
RosterAbsence from real attendance+leave+roster data, and deliberately leaves
Unauthorized/SickUnconfirmed to an HR judgment call (`Reclassify`). The Attendance Engine (Phase 5) was
taught about approved leave so an approved day no longer shows as a false absence.

Frontend: Leave Configuration (types + policies), Leave Requests (+ detail/approval page), Leave Balances
(filterable, expandable ledger drill-down, manual adjustment, on-demand accrual run), Absences
(reconciliation + reclassify/escalate).

Real bugs found and fixed via HTTP verification: the same "AddAsync then Update on an untracked instance"
shape recurring for a brand-new LeaveBalance, and the same "read your own unsaved write" shape recurring
for the leave-approval → attendance-recalculation touchpoint — both previously-seen bug patterns, both
caught only because every phase gets a real, not assumed, verification pass.

---

## Running totals (approximate)

- **~90 new backend entities/enums** across the 7 phases, all under `GreenLand.Domain/Entities/Hr`.
- **~70 new Angular pages/components** under `frontend/his-hr/src/app/`.
- **7 EF Core migrations**, each verified applied to the local Postgres and its tables confirmed via
  `psql`.
- **Every phase** verified with: `dotnet build` + `dotnet test` (154 tests, still 0 failures), a real HTTP
  walkthrough with hand-computed expected values (not just "it returned 200"), a real headless-Chromium
  Playwright walkthrough through the actual UI (not just page loads), and test data cleaned back to zero
  rows afterward — never assumed correct from code alone.
- **Recurring, deliberately reused patterns**: guard-then-fail (never try/catch around a domain mutator),
  version/supersede for anything with history, current-state + append-only ledger for anything financial
  or time-tracked, a fixed sequential-approval-chain shape reused 5+ times, "real callable engine, never a
  fake background job" reused 4 times, and zero generic rule/workflow engines anywhere — every "engine" in
  this build is fixed fields/enums on the entity itself, by deliberate, repeated choice.

---

## What's next

Phase 8 — Payroll Engine (§50–58): Earnings/Deductions catalog, a Formula Engine (same "fixed fields, no
generic DSL" discipline as everything above), the Payroll processing lifecycle, Payslips, Bank Payment,
Accounting Integration. This is the first phase where §128 (Business Record Immutability) is a hard
requirement — locked payroll results get Cancel/Void/Reverse/Supersede actions instead of edit/delete, not
just a nice-to-have. See the roadmap's "Next up" note for the full section breakdown.
