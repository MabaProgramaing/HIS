# HR Requirements Spec — Gap Analysis & Execution Plan

**Source spec:** `docs/Hospital_HR_Management_System_Requirements_EN_Shared_Platform_Ready.docx` (55 sections, full hospital HR functional+technical spec).

**Method:** 13 parallel research passes, each reading the exact spec text and cross-referencing it against the real frontend (`frontend/his-hr`) and backend (`backend/src/**/Hr`, plus the sibling `Workflow` module) code — not assumptions. Full evidence trails (file/line citations) live in `docs/backend/HR/gap-analysis-reports/` for anyone who needs to verify a specific finding.

**Headline finding:** the existing HR module already implements the large majority of this 55-section spec, often to a high standard (append-only ledgers, effective-dated history, real KPI formulas, no mock data). The system is not being built from scratch — it's being audited and hardened. The one genuinely severe, structural problem is the workflow/approval architecture (below); everything else is a punch list of specific, scoped gaps.

---

## 1. The critical architecture conflict — Workflow/Approval/BusinessRules

The spec's Section 3 is an explicit **MANDATORY** rule: HR must never build its own generic Workflow/Approval/Delegation/Escalation/Notification engine — only domain states + events + integration ports, ready to plug into a future centralized shared platform.

**What we found:**

1. A **real, well-built shared Workflow platform already exists**, separate from HR: `Entities/Workflow/`, `Controllers/Workflow/`, and a dedicated `his-workflow` frontend app. It supports named versioned definitions, sequential/parallel/quorum approval, delegation, SLA/escalation timers, a generic task inbox, and templated multi-channel notifications with retry — 601+ passing tests, genuinely production-grade in scope. It is **not vaporware**; the "future platform" the spec describes already exists today.
2. **One day before that platform's HR integration was wired up**, HR built its **own separate, near-identical generic engine** inside `Entities/Hr/`: `WorkflowDefinition`, `WorkflowInstance`, `WorkflowStepDefinition/Instance`, `WorkflowDelegation`, `WorkflowEscalationEvent`, plus a `BusinessRuleDefinition` rule engine and its own `Notification` system — exposed at `/hr/workflow-definitions` and `/hr/workflows/*`, and actively used by HR's own `my-approvals` and `workflow-definitions` frontend pages. This is exactly the forbidden pattern.
3. Today, **three different approval mechanisms coexist** in HR:
   - `CompensationChangeRequest` → routed through HR's own local generic engine.
   - `LeaveRequest` → has a **shadow** integration to the *real* shared platform (best-effort, silently skipped if unconfigured) **plus** its own fully hardcoded 2-stage approval machine, which is what the UI actually uses today.
   - `PayrollRun`, `PrivilegeRequest`, `RecruitmentRequisition`, `ExpenseClaim`, `AttendanceAdjustmentRequest` → each hardcodes its own fixed-stage approval directly in command handlers, bypassing both engines.

**Blast radius:** ≈65 files are the core violation (HR-local generic engine + its consumers + `my-approvals`/`workflow-definitions` frontend). A further ≈27 files (`BusinessRuleDefinition`) are lower-confidence — it's a credential-requirement rules table, not approval routing, and may not need removal. ≈16 files are a legitimate, narrow "notify user X" utility worth keeping. The 6 per-feature approval entities (`LeaveRequestApproval`, `PayrollRunApproval`, etc. — 12 files) are already the *correct* target shape (domain-owned status + audit trail) — their only problem is that routing logic is hardcoded inline instead of delegated via domain events.

### Recommended restructuring plan

The codebase already contains the reference pattern to copy: `Features/Workflow/Integration/HrLeave/*` (a domain-event listener that starts a platform `WorkflowInstance`, and an outcome-applier that calls HR's own approve/reject command — no duplicated logic, no direct cross-module writes).

1. **Cut Leave over fully.** Make the shared-platform integration the *only* path (remove the "always available, shadow" fallback framing) and retire `LeaveRequestApprovalStage`'s role as the UI's source of truth — or, if a published workflow definition isn't guaranteed to exist in every environment yet, keep the current hardcoded stage machine as an explicit interim state but stop advertising the shadow integration as done.
2. **Port `CompensationChangeRequest` off the HR-local engine** onto the same `HrLeave`-style integration pattern, then **delete the ≈65-file HR-local generic engine** (`Entities/Hr/Workflow*`, `Features/Hr/Workflows/**`, the two `Controllers/Hr/Workflow*Controller.cs`, and the `my-approvals`/`workflow-definitions` frontend pages), replacing them with links into the shared `his-workflow` app / `Controllers/Workflow` endpoints.
3. **Port `PayrollRun`, `PrivilegeRequest`, `RecruitmentRequisition`, `ExpenseClaim`, `AttendanceAdjustmentRequest`** onto the same pattern one at a time — each needs a `Submitted` domain event + an outcome-applier calling the existing approve/reject command. This likely requires adding a `DepartmentHead`/position-based approver resolver to the shared platform (only `DirectManager`/`Role`/`SpecificUser`/`Initiator`/`ContextUser` exist today) if any of these flows need department-head routing.
4. Leave the 6 domain-owned approval-stage entities as-is — they don't need to disappear, only their *routing* needs to move.

**This is a genuinely large, cross-cutting refactor touching live approval flows for Leave, Payroll, Privileges, Requisitions, Expenses, and Attendance.** Recommend doing it as its own dedicated, sequenced piece of work (Leave first, since the integration scaffolding already exists for it) rather than folding it into the general punch list below — and confirming with the user before starting, since it changes how real approvals behave end-to-end.

### Progress

**Step 1 (Leave) — done.** Investigation found the `hr-leave-approval` definition is already seeded/published (`WorkflowDefinitionSeeder.cs`) and the `HrLeave` integration seam (`StartLeaveApprovalWorkflowHandler` / `ApplyLeaveWorkflowOutcomeHandler`) already exists and is well-built — the platform genuinely does start and resolve leave approvals today. The actual defect was that HR's own direct `ApproveLeaveRequestCommandHandler`/`RejectLeaveRequestCommandHandler` had no awareness of this, so a manager could decide a leave request directly (via MSS or the leave-requests admin screen) while the platform still had an active, undecided task open for the same request — leaving the platform's task permanently orphaned. Fixed by:
- New `LeaveWorkflowRoutingGuard` (`Features/Workflow/Integration/HrLeave/`): both direct handlers now refuse a decision (`LeaveRequest.RoutedThroughWorkflowPlatform`) while an active platform `WorkflowInstance` owns the request — but the check still passes for `ApplyLeaveWorkflowOutcomeHandler`'s own call, since by then the instance is already terminal. Requests for which no instance was ever started (unlinked manager, etc.) are completely unaffected — HR's own screens remain the fallback exactly as designed.
- MSS's `listPendingLeaveApprovals` now excludes requests an active platform instance owns, so managers only ever see an Approve/Reject button they can actually act on; the (lower-traffic) HR admin leave-requests list was not filtered the same way yet — noted below.
- 4 new tests added to `HrLeaveWorkflowIntegrationTests.cs`; full Application test suite (1043 tests) passes.

**Still open for Leave:** filter the HR-admin leave-requests screen the same way MSS was filtered (low traffic, so lower priority — today an HR officer would get a clear conflict error rather than a silent failure, which is acceptable but not ideal).

**Step 2 (CompensationChangeRequest) — done.** This was the only real business-feature consumer of the HR-local generic engine (`IWorkflowRuntime`). Ported onto the same `HrLeave`-style pattern:
- New `CompensationChangeRequestSubmittedDomainEvent` + `Features/Workflow/Integration/HrCompensation/` (`StartCompensationApprovalWorkflowHandler`, `ApplyCompensationWorkflowOutcomeHandler`, `CompensationWorkflowRoutingGuard`, `CompensationWorkflowStepNameResolver`). A new `hr-compensation-change-approval` definition is seeded/published in `WorkflowDefinitionSeeder.cs` (single direct-manager approval step, mirroring leave).
- One real wrinkle Leave didn't have: the shared engine advances a "Returned" (send-back-for-revision) decision the exact same way as "Approved" — there's no distinct terminal instance status for it. `ApplyCompensationWorkflowOutcomeHandler` disambiguates by reading the actual last recorded `WorkflowDecision` instead of assuming `Completed` always means `Approved`, and a new `ReturnCompensationChangeRequestForModificationCommandHandler` applies that specific outcome. Covered by a dedicated test (`ManagerReturnsForModification_OutcomeReturnsRatherThanApproves`).
- `Approve`/`Reject`/`Submit`/`Cancel` handlers no longer touch `IWorkflowRuntime` at all; `Cancel` now cancels the active platform instance too (via a direct `CancelWorkflowInstanceCommandHandler` call, bypassing its admin-only permission the same way `ApplyLeaveWorkflowOutcomeHandler` bypasses `hr:leave-requests:write`).
- Three read models (`ListCompensationChangeRequestsQueryHandler`, `GetCompensationChangeRequestByIdQueryHandler`, `MssListPendingSalaryReviewsQueryHandler`) that used to derive "current stage" via a SQL join against the local engine's `WorkflowStepDefinitions` table now use `CompensationWorkflowStepNameResolver`, since the shared platform has no normalized step table (steps live in each definition version's JSON graph) — it batches the distinct graphs a page of pending requests could be on and parses each once. `ListCompensationChangeRequestApprovalsQueryHandler` was rewritten the same way against `WorkflowApprovalDecision`.
- Also fully removed: `EmployeeService.listDirectory()`/`EmployeeDirectoryEntry` (frontend) and `ListEmployeeDirectoryQuery`/Handler + the `GET /hr/employees/directory` endpoint (backend) — a picker built solely for the deleted My Approvals delegate-selector, with zero other callers.
- 10 new tests in `HrCompensationWorkflowIntegrationTests.cs`; the two old local-engine-specific test files (`CompensationWorkflowRetrofitTests`, `WorkflowMakerCheckerTests` — 5 tests) were deleted since they tested behavior (a 2-step HR/Finance role-routed chain with conditional skip, and HR-local self-approval rejection) that no longer exists by design; self-approval prevention is already covered generically by the shared engine's own `ApprovalPolicyTests`.

**Step 3 (delete the local engine) — done.** With Compensation migrated, `IWorkflowRuntime` had zero remaining business consumers. Removed in one pass (~90 files touched, including the compensation migration above):
- 13 domain entities/enums (`Entities/Hr/Workflow*.cs`), 7 EF configurations, 39 files under `Features/Hr/Workflows/**`, 2 controllers (`WorkflowDefinitionsController`, `WorkflowInstancesController` under `Controllers/Hr/`), the `IWorkflowRuntime`/`WorkflowRuntimeService` DI registration, the `WorkflowEscalationNotificationJob` recurring-job registration (the shared platform's own `WorkflowTimerHostedService` already covers SLA/escalation generically), and 7 now-dangling `IApplicationDbContext`/`ApplicationDbContext` DbSet declarations.
- A new reversible EF migration (`RemoveHrLocalWorkflowEngine`) drops the 7 orphaned `hr` schema tables. **Not yet applied to a real database in this session** — Docker wasn't running, so this was verified by successful `dotnet ef migrations add` scaffolding + full test suite against the SQLite fixture, not a live `dotnet ef database update`. Apply and verify against a real Postgres instance before deploying.
- Frontend: deleted `my-approvals/` and `workflow-definitions/` entirely, removed their routes and nav entries (`hr-nav.component.ts`), removed the now-unused `showWorkflowAccess`/`showWorkflowsManage` permission checks. `business-rules` and `notifications` were left untouched (per the gap-analysis: lower-confidence/defensible-utility pieces, not part of this violation).
- Full backend rebuild (0 errors) + 1046 Application tests pass (net: +14 new tests, -10 obsolete tests from the pre-migration count) + `nx build his-hr` succeeds.

**Step 4 (PayrollRun) — done.** `PayrollRun` never used the HR-local engine (its 2-stage HR-then-Finance chain was hardcoded directly, exactly the P0 "maker/checker" gap the security gap-analysis flagged: a client-supplied `ApproverId` never checked against the run's creator, with Create/Approve/Post sharing one permission code). Ported onto the shared platform, and this single migration fixes that P0 finding structurally rather than by patching the symptom:
- New `PayrollRunSubmittedForApprovalDomainEvent` + `Features/Workflow/Integration/HrPayroll/` (`StartPayrollApprovalWorkflowHandler`, `ApplyPayrollWorkflowOutcomeHandler`, `PayrollWorkflowRoutingGuard`). A new `hr-payroll-run-approval` definition is seeded (genuinely 2-stage: **Payroll Officer** role reviews, then **Payroll Finalizer** role authorizes) — the first real use of the platform's `Role` resolver + `disallowSelfApproval` for HR, which is what makes the maker/checker boundary real: a task is assigned to whoever holds the role, structurally excluding the run's initiator, rather than trusting a client-supplied id.
- Two new roles (**Payroll Officer**, **Payroll Finalizer** — matching the exact names from the spec's §51 role table) added to `IdentitySeeder.cs`, granted to nobody by default. This also chips away at the separate P0 finding that only 3 of 13 spec roles were seeded. An administrator must assign them to real staff before the platform can route payroll approvals — until then, HR's own Approve/Reject screens remain the fallback, same degrade-gracefully principle as Leave/Compensation.
- One real structural difference from Leave/Compensation: the platform instance only reaches `Completed` once *both* sequential steps approve (there's no per-step domain event), so `ApplyPayrollWorkflowOutcomeHandler` replays every recorded `WorkflowApprovalDecision` for the instance, in order, through the existing `ApprovePayrollRunCommandHandler` once per stage — reproducing exactly the state trajectory two separate manual approvals would have produced (Status stays `PendingApproval` after the first replay, `Finalized` after the second), with a real `PayrollRunApproval` audit row per stage.
- **A genuine production bug was found and fixed in the process, not just a test artifact**: replaying two sequential command-handler calls against the *same* entity within one method invocation threw EF's "already tracked" error, because `GenericRepository.GetByIdAsync` always reads with `AsNoTracking()` — the second replay's freshly-read instance collided with the first replay's still-tracked, already-saved one. Fixed by adding `IApplicationDbContext.DetachAllTracked()` (`ChangeTracker.Clear()`), called between replays. This is a reusable fix for any future handler that needs to invoke more than one command against the same entity in one logical operation.
- 7 new tests in `HrPayrollWorkflowIntegrationTests.cs`, including one that directly proves the maker/checker fix: `SoleOfficer_WhoIsAlsoTheInitiator_CannotBeAssignedTheirOwnRun` — if the only Payroll Officer is also who submitted the run, the workflow simply fails to start (structurally excluded) rather than letting them decide their own submission.

**Step 5 (RecruitmentRequisition) — done.** First of the remaining four hardcoded-approval entities (`PrivilegeRequest`/`RecruitmentRequisition`/`ExpenseClaim`/`AttendanceAdjustmentRequest`), done in that order per direction. `RecruitmentRequisition`'s 4-stage `RequisitionApprovalStage` chain (Department Manager → HR → Finance → Executive, spec §11) was hardcoded exactly like Payroll's had been — a client-supplied `ApproverId` never checked against who could actually decide which stage. Ported onto the shared platform, reusing the multi-stage-replay pattern just proven for Payroll but with a new resolver mix:
- New `RequisitionSubmittedForApprovalDomainEvent` + `Features/Workflow/Integration/HrRequisition/` (`StartRequisitionApprovalWorkflowHandler`, `ApplyRequisitionWorkflowOutcomeHandler`, `RequisitionWorkflowRoutingGuard`). A new `hr-requisition-approval` definition is seeded: 4 sequential steps — **Department Manager** (the platform's `DirectManager` resolver, but keyed on a `"hiringManagerId"` context entry rather than the default `"employeeId"`, since the subject of this approval is the vacancy, not an employee being acted on — it resolves to the *hiring manager's own manager*), then **HR Officer**, **Finance Approver**, and **Executive Approver** roles in turn. This is the first HR workflow to mix a `DirectManager` step with `Role` steps in the same graph.
- Three new roles (**HR Officer**, **Finance Approver**, **Executive Approver** — matching the spec's §51 role table) added to `IdentitySeeder.cs`, granted to nobody by default, same degrade-gracefully rule as Payroll's pair: until an administrator assigns them, the platform can't resolve past the department-manager stage and HR's own Approve/Reject screens remain the fallback. Chips away further at the "only 3 of 13 spec roles seeded" P0 finding — now 6 of 13.
- `ApplyRequisitionWorkflowOutcomeHandler` replays every recorded `WorkflowApprovalDecision` for the instance, in order, through the existing `ApproveRequisitionStageCommandHandler` (preserving its special Executive-stage "position still vacant" re-check unchanged), calling `dbContext.DetachAllTracked()` between replays — the exact fix proven for Payroll's "already tracked" bug, confirmed to still be needed and still sufficient for a 4-stage chain.
- Both direct handlers (`ApproveRequisitionStageCommandHandler`, `RejectRequisitionCommandHandler`) gained the same `RequisitionWorkflowRoutingGuard` check as every prior migration.
- 7 new tests in `HrRequisitionWorkflowIntegrationTests.cs`, including a maker/checker proof (`SoleDepartmentManager_WhoIsAlsoTheInitiator_CannotBeAssignedTheirOwnRequisition`) and a full 4-stage walkthrough asserting all four `RequisitionApproval` audit rows land with the correct stage/approver in order. Full Application test suite: 1060 tests pass (net +7), zero regressions.

**Step 6 (PrivilegeRequest) — done.** Second of the four, per the directed order. `PrivilegeRequest`'s governance chain is the deepest of the four: 5 sequential stages (Credential Review → Department Head → Medical Director → Credentials Committee → Medical Executive Committee, spec §11.3) plus an existing, orthogonal optional link to a real `CommitteeDecision` record (spec §207/§208) for the last two stages. Spec §11.3 itself says HR "must not itself decide clinical privilege approval logic unless formally assigned as domain owner" — reinforcing that this routing belongs on the shared platform, not hardcoded in HR. Ported using the same multi-stage-replay pattern, now proven across three entities, with the first resolver mix that puts a `Role` step *before* a `DirectManager` step in the same graph:
- New `PrivilegeRequestSubmittedForApprovalDomainEvent` + `Features/Workflow/Integration/HrPrivilege/` (`StartPrivilegeApprovalWorkflowHandler`, `ApplyPrivilegeWorkflowOutcomeHandler`, `PrivilegeWorkflowRoutingGuard`). A new `hr-privilege-approval` definition is seeded: **Credentialing Officer** role (spec §51's exact role name) → **Department Head** (`DirectManager` resolver on the default `"employeeId"` key, since the subject here genuinely is the employee under review, unlike Requisition's hiring-manager indirection) → **Medical Director** role → **Credentials Committee Chair** role → **Medical Executive Committee Chair** role.
- Four new roles added to `IdentitySeeder.cs`, granted to nobody by default, same degrade-gracefully rule as the prior two migrations — now 10 of 13 spec roles seeded. "Credentialing Officer" reuses the spec's own §51 name verbatim; the other three (Medical Director, Credentials Committee Chair, Medical Executive Committee Chair) are real hospital governance titles not explicitly named by the spec's representative role table, chosen to match the existing `PrivilegeApprovalStage` enum's own stage names.
- The two committee-linked stages replay through the platform as **bare single-approver decisions** — the platform has no notion of the `CommitteeDecision` substrate, so `ApplyPrivilegeWorkflowOutcomeHandler` never populates `ApprovePrivilegeRequestStageCommand.CommitteeDecisionId`, exactly matching how the existing code already describes a "deployment not yet using real committee tracking." Wiring an actual committee vote into the platform's task-decision model is a real gap but a separate, deeper feature, not required for this migration to be correct.
- Both direct handlers (`ApprovePrivilegeRequestStageCommandHandler`, `RejectPrivilegeRequestCommandHandler`) gained the `PrivilegeWorkflowRoutingGuard` check; `ApprovePrivilegeRequestStageCommandHandler`'s existing "cannot approve own request" self-check and its final-stage `PrivilegeHistory` grant-creation logic were preserved unchanged.
- 7 new tests in `HrPrivilegeWorkflowIntegrationTests.cs`, including a maker/checker proof and a full 5-stage walkthrough that also asserts the `PrivilegeHistory` grant record is created and every replayed `CommitteeDecisionId` stays null. Full Application test suite: 1067 tests pass (net +7), zero regressions.

**Step 7 (ExpenseClaim) — done.** Third of the four, per the directed order. `ExpenseClaim`'s 2-stage chain (Manager, then Finance) was hardcoded the same way Payroll's had been — genuinely the simplest of the four migrations, and a chance to prove **role reuse** across entities rather than minting a new role per migration:
- New `ExpenseClaimSubmittedForApprovalDomainEvent` + `Features/Workflow/Integration/HrExpenseClaim/` (`StartExpenseClaimApprovalWorkflowHandler`, `ApplyExpenseClaimWorkflowOutcomeHandler`, `ExpenseClaimWorkflowRoutingGuard`). A new `hr-expense-claim-approval` definition is seeded: **Manager Review** (`DirectManager` resolver on the claimant's own "employeeId") → **Finance Approver** role review.
- No new role was added. The **Finance Approver** role minted for Requisition's finance stage is reused unchanged as this claim's finance stage — one real-world Finance department role backing every HR entity whose chain has a finance stage, not a bespoke role per entity. Its `IdentitySeeder.cs` grant set and description were broadened to cover both (`hr:expense-claims:read/write` added alongside the existing `hr:requisitions:read/write`); nothing granted to anyone by default changes, since the role itself still starts with zero members.
- Both direct handlers (`ApproveExpenseClaimCommandHandler`, `RejectExpenseClaimCommandHandler`) gained the same `ExpenseClaimWorkflowRoutingGuard` check as every prior migration; the outcome handler reuses the proven `DetachAllTracked()`-between-replays pattern for its 2-stage chain.
- 7 new tests in `HrExpenseClaimWorkflowIntegrationTests.cs`, including a maker/checker proof and a full 2-stage walkthrough. Full Application test suite: 1074 tests pass (net +7), zero regressions.

**Not started:** porting `AttendanceAdjustmentRequest` onto the shared platform (last in the directed order; never used the HR-local generic engine either — hardcodes its own fixed-stage approval directly in command handlers).

---

## 2. Everything else: prioritized punch list

Organized by risk, not by spec section number, since "implement point by point" should mean "fix the riskiest thing next," not "follow the document's table of contents."

### P0 — Compliance / financial-integrity / patient-safety risk (fix first, after the workflow decision above)

| # | Gap | Where | Why it matters |
|---|---|---|---|
| 1 | Payroll has **no maker/checker separation**: `ApproverId` is client-supplied and never checked against the run's creator; Create/Approve/Post all share one permission code | `ApprovePayrollRunCommandHandler.cs`, `PostPayrollRunCommandHandler.cs` | One user can create, approve, and post the same payroll run alone |
| 2 | The seeded `Administrator` role gets **every permission unconditionally**, including payroll/occupational-health/disciplinary | `IdentitySeeder.cs` | Contradicts the explicit "infra admins ≠ business access" rule |
| 3 | `AuditLog` infrastructure is sound and append-only, but **zero HR commands implement `IAuditableAction`** | `AuditLoggingBehavior.cs` / all of `Features/Hr/**` | Payroll approvals, terminations, disciplinary actions, bank-info changes leave no audit trail today |
| 4 | Occupational health has **no minimized-vs-detailed access split and no audit-on-read** — one flat permission sees everything or nothing | `OccupationalHealthController.cs` | The exact two-tier pattern already exists for Disciplinary Cases — just needs to be applied here too |
| 5 | Payslip **bank account is never masked**; bank-payment detail screen renders it unmasked in the UI | `PayslipDto`, `payroll-bank-payment-detail.page.ts` | PII exposure |
| 6 | Overtime/night/weekend/holiday premiums **stack without restriction** — the same worked minutes can be paid 4 times over | `AttendanceCalculator.cs` | Real payroll overpayment risk |
| 7 | "Retroactive/off-cycle" payroll runs are a **label only** — the engine recomputes the full period against *current* data instead of calculating a delta against the original | `PayrollCalculationRunner.cs` | Silent incorrect back-pay/correction amounts |
| 8 | Shift swaps have **zero eligibility validation** (skill/credential/rest-rules) despite the entity's own doc-comment claiming it happens | `CreateShiftSwapRequestCommandHandler.cs` | A hospital could unknowingly staff an unqualified person via a "blind" swap |
| 9 | Expired/invalid mandatory credentials are **never hard-blocked** — only an informational warning on roster conflicts, hardcoded to a 90-day window in the UI | `RosterConflictDetector.cs`, `credential-list.page.ts` | An expired-license clinician can still be scheduled |
| 10 | `ConfidentialityLevel` on employee documents is **stored but never enforced** as an access gate | `Features/Hr/Documents/**` | A "Restricted" document is downloadable by anyone with ordinary document-read access |
| 11 | HR domain events **bypass the real transactional Outbox** entirely, writing to a separate, non-transactional, no-retry log instead | `IntegrationMessageLogWriter.cs` vs `OutboxDispatcher.cs` | A transient failure silently drops an event after the business change is already committed |

### P1 — Significant functional/data-model gaps

- No candidate→employee conversion — accepted offers still require full manual re-entry into `HireEmployeeCommand`.
- No mandatory-onboarding-gate before employee activation (`SetEmployeeActiveCommandHandler` is a bare toggle).
- `EmploymentStatus` enum covers 4 of the spec's 9 states (missing Pre-hire, Seconded, Notice Period, Retired, Deceased); `ContractStatus` missing `PendingSignature`; `PositionStatus` missing `PartiallyFilled`/`Future`.
- No org-structure-level effective dating (only employee-assignment level); no OrgUnit head/acting-manager concept; circular-hierarchy prevention exists for OrgUnit but not for multi-hop Position reporting chains.
- Loans/advances are a single mutable balance field, not an append-only repayment ledger (unlike leave balances, which do this correctly).
- No `AttendancePeriod` Open/Review/Closed/Exported state machine — only payroll-run locking incidentally protects some of this.
- **No Staff Directory / org-chart feature exists at all** (spec §29) — genuinely absent, not a naming difference, and there's no effective-dated manager-history table to build one on top of even if added.
- Performance review lifecycle has 4 states, not the spec's 6 (no self-review or calibration state); manager/employee comments have no role/stage-based visibility restriction at all.
- No competency "level scale" (Novice/Intermediate/Expert) — only a presence/status check, so gap analysis is binary, not level-based.
- No Request-Type registry — every HR request type (leave, overtime, transfer, bank-change, etc.) is its own hardcoded feature; several types (transfer/secondment, resignation) don't exist as distinct requests at all.
- **No policy versioning anywhere** — leave/payroll/overtime policy records are mutated in place with no effective-dating, so a rule change silently affects how *past* periods would be explained/recalculated.
- The `Money` value object (proper amount+currency) exists in the codebase but is used nowhere in HR — payroll/compensation entities are bare `decimal`, no currency field.
- No duplicate-detection for HR employees or candidates, despite the exact same pattern already existing for EMR patients in this codebase.

### P2 — Real but lower-urgency

- No cross-scenario workforce-planning comparison; no dedicated "Workforce Operations" dashboard (today's coverage/on-call/unresolved punches).
- Reports have no field/row-level permission restriction and exports are unaudited.
- KPI formulas are all real (no mock data anywhere — verified) but documented only in code comments, not in any admin-facing dictionary.
- No bulk-import/migration tooling for employees, opening leave balances, or historical contracts (everything is one-record-at-a-time today).
- No retention/archival/legal-hold concept at all.
- Health checks only cover DB/Redis — no visibility into outbox backlog, background-job health, or attendance-ingestion backlog.
- Rest-period/max-consecutive-hours roster rules are hardcoded constants, not policy-configurable.
- On-call assignments are missing priority/backup-person/location fields.
- No multi-calendar model (weekend definitions live per-shift, not per-facility); no holiday effective-dating/versioning.

---

## 3. What's already solid (verified, not just assumed)

Worth stating plainly so future work doesn't waste time "fixing" things that are fine:

- **Leave balance ledger** — a genuine 9-entry-type append-only ledger with a single enforced write path (`LeaveLedgerPoster`). Exemplary.
- **Raw attendance punches** — a truly immutable, append-only table, cleanly separated from derived/calculated results.
- **Rehire** — creates a new employee record linked to the prior one, preserving full history, with an explicit `ServiceBreak` concept.
- **Offboarding clearance** — genuine multi-department checkpoints (asset return, finance, access, loans, leave, +conditional pharmacy/lab/library) that all must clear before termination — correctly avoids building a generic workflow engine for this.
- **Transfer/promotion** — genuinely effective-dated and history-preserving, never overwrites the prior assignment.
- **Credential/contract renewal history** — versioned, superseded-not-deleted.
- **Payroll finalization immutability** — enforced in the domain layer, not just hidden UI buttons.
- **All checked dashboard/report KPIs** — real formulas against live data, several with candid doc-comments admitting their own simplifications rather than hiding them. No fake numbers found anywhere.
- **Server-side PII masking** on employee bank/national-ID/passport fields, gated by a dedicated permission tier, separate from ordinary read/write.

---

## 4. Suggested execution order

1. **Confirm and execute the Workflow/Approval restructuring** (Section 1 above) — this is architecturally foundational and several P0 items (payroll maker/checker, requisition approval) are entangled with it.
2. **P0 list** — each item is small and independent; can be done as a fast sequence of focused fixes.
3. **P1 list** — larger, some touch the data model (enum expansions, policy versioning, Money value object) and deserve individual scoping before starting.
4. **P2 list** — pick up opportunistically or when a specific need arises.

Full per-section evidence (with exact file/line citations) is preserved in `docs/backend/HR/gap-analysis-reports/` for reference during implementation.
