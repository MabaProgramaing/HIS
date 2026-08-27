# Shared Workflow Platform — Progress Log

Plan: `IMPLEMENTATION_PLAN.md`. Spec: `Shared_HIS_Workflow_Approval_Task_Notification_Platform_Requirements_EN.docx`.

## 2026-08-27 — Phase 1: Core runtime (backend)

Shipped the module-agnostic core in one vertical slice:

- **Domain** (`GreenLand.Domain/Entities/Workflow/`): WorkflowDefinition, WorkflowDefinitionVersion
  (Draft/Invalid/Published/Deprecated/Retired; published versions immutable), WorkflowInstance
  (pins its definition version; `ActiveBusinessKey` + unique index = duplicate-trigger protection),
  WorkflowStepInstance, WorkflowTask (status-guarded completion), WorkflowApprovalDecision
  (append-only, one per task via unique index), WorkflowAuditEvent (append-only, AuditLog-style),
  WorkflowNotification (in-app), WorkflowTimer (table only; dispatcher lands in Phase 3).
- **Engine** (`Application/Features/Workflow/Engine/`): JSON step-graph parser + publish-time
  validator (references, per-type completeness, reachability, automatic-cycle detection) +
  WorkflowEngine executing Condition / Notification / Terminal automatically and stopping on
  Approval / HumanTask with task + in-app notification creation. Resolvers: SpecificUser, Role,
  Initiator. Policy: first decision closes the step (ANY); All/Quorum come in Phase 2.
- **Features**: definitions (create/update-draft/publish/validate/list/get), instances
  (start [idempotent by business key]/cancel/list/get/timeline), tasks (my inbox/approve/reject/
  complete), notifications (my list/mark read).
- **API**: 4 controllers under `api/v1/workflow/*`; start + decision POSTs are `[Idempotent]`.
- **Permissions**: `module:workflow` + 9 `workflow:*` codes in IdentitySeeder (auto-granted to
  Administrator).
- **Migration**: `AddWorkflowPlatformCore` — 9 tables in the new `workflow` schema.
- **Tests**: 15 domain (state machines) + 11 application (publish validation incl. cycle/broken
  reference; full sequential chain start→manager→HR-role→completed; duplicate start returns same
  instance; rejection terminal; stale double-decision conflict; non-assignee forbidden; condition
  routing both branches; unpublished definition fails). Full suite: 601 domain + 609 application, green.

## 2026-08-27 — Phase 2: Approval policies & task collaboration (backend)

- **Policies (spec §18)**: Approval steps now take `"policy": "Any" | "All" | "Quorum"`
  (+ `quorumCount`). Aggregation happens inside the decision transaction over all sibling tasks;
  quorum rejects as soon as it is arithmetically unreachable. Sibling tasks are cancelled only when
  the step reaches an outcome.
- **ContextUser resolver**: assignee/recipient resolved from a user id the source module supplies
  in the start context (`contextKey`) — the spec's "Entity Owner" pattern. Chosen deliberately over
  a platform-side DirectManager resolver because HR's Employee has no AppUser link; the owning
  module computes the manager identity and passes it, keeping the engine out of module org tables
  (SWF-GOV-003). Revisit if an Employee↔AppUser link ever lands.
- **SoD (SWF-SOD-001/003)**: `"disallowSelfApproval": true` excludes the requester at resolution
  time (fails safe if nobody remains), blocks them again at decision time, and reassignment to the
  requester is refused.
- **Collaboration**: task claim, supervisory reassign (permission `workflow:tasks:reassign`,
  mandatory reason, audited from→to, notifies the new assignee), and append-only task comments
  (add/list). Migration `AddWorkflowTaskCollaboration`.
- **Tests**: +8 (All approves/rejects, Quorum reaches/unreachable, ContextUser, SoD exclusion,
  reassign-to-requester blocked, reassign happy path). Full suite green (601 + 617).

## 2026-08-27 — Phase 3: Delegation, SLA/escalation & durable timers (backend)

- **Delegation (spec §20)**: `WorkflowDelegation` (time-boxed window, optional source-module
  scope, revocable, status derived). Applied as a SINGLE hop at task-creation time; the task
  stores `OnBehalfOfId` and the decision records actor + effective principal (SWF-DEL-004).
  Loop guard refuses overlapping reverse delegations; a delegate who is the requester on a
  SoD-guarded step is skipped. Create/revoke/list APIs (`workflow:delegations:manage`).
- **Timers (spec §21/§24)**: Timer step type enabled (`delayMinutes` → durable suspend/resume);
  SLA steps schedule an SlaReminder at `reminderAtPercent` (default 50) and, when `escalateTo`
  is configured, an Escalation at the due time with the resolution snapshot in the timer payload.
  Deciding a task and closing a step cancel their pending timers.
- **Dispatch**: `WorkflowTimerProcessor` (Application, testable) claims due rows
  Scheduled→Dispatched under the RowVersion token, then fires: reminder/escalation notifications
  or engine resume for step delays. `WorkflowTimerHostedService` (API) polls every 30s — the
  codebase's first hosted service; registered in Program.cs.
- **Migration**: `AddWorkflowDelegationAndTimerPayload`.
- **Tests**: +5 (delegation redirects + records effective principal, revoked delegation ignored,
  timer step suspends/resumes with a mutable clock, reminder then escalation fire at the right
  times, decided task cancels its timers). Full suite green (601 + 622).
- **Convention note**: any query comparing DateTimeOffset columns must materialize first (SQLite
  fixture cannot translate those comparisons) — engine delegation lookup and delegation-overlap
  checks do this; the inbox `overdueOnly` filter stays SQL-side deliberately (paging, PG-only path).

Next phases: P4 notification templates/channels, P5 `his-workflow` frontend app, P6 HR leave
onboarding.
