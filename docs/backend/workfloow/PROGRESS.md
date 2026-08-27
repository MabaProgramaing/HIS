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

## 2026-08-27 — Phase 5 (pulled ahead of P4): `his-workflow` frontend app

Reordered deliberately: the unified inbox is the platform's visible value, while the email channel
(P4) is dark until SMTP is configured in production — so the app ships first.

- **New Nx app `frontend/his-workflow`** served at `/workflow/` (dev port 4207), guarded by
  `module:workflow`. Pages: **My Inbox** (filterable task table, overdue highlighting), **Task
  detail** (meta + SLA, approve/reject [comment mandatory]/complete/claim, comment thread),
  **Instances** list + **Instance detail** (tasks, human-readable timeline from the audit trail,
  admin cancel gated by `workflow:instances:cancel`), **Definitions** admin (create draft with a
  starter graph, JSON steps editor, validate, publish — buttons gated per permission),
  **Delegations** (create/revoke with a user picker), **Notifications** center (unread filter,
  mark-read on open, deep links to task/instance).
- **Registration**: Dockerfile COPY, nginx `/workflow/` location, dev-proxy route, `dev:serve`
  script, shell moduleUrls + launcher tile, `ModuleCode` union + workflow icon in his-shared.
- **New backend endpoints for the app**: `GET workflow/tasks/{id}` (assignee-only task view) and
  `GET workflow/delegations/assignable-users` (minimal id+username directory so non-admins can
  pick delegates — full user admin stays behind `admin:users:*`).
- Build, lint and tests green across his-workflow / his-shared / his-shell / his-emr; backend
  suite still green (601 + 622).

## 2026-08-27 — Phase 6: HR leave onboarding (first real cross-module workflow)

- **Employee ↔ AppUser link**: `Employee.AppUserId` (nullable, unique when set) + HR API
  `PUT hr/employees/{id}/app-user` + a "System Account" picker on the HR employee-detail page.
  This is the org-data bridge the DirectManager resolver needed.
- **DirectManager resolver**: context `employeeId` → Employee.CurrentManagerId → manager's linked
  active AppUser, read-only (spec §17). Typed failures for missing manager/link.
- **Seeded definition**: `hr-leave-approval` v1 published on startup (WorkflowDefinitionSeeder,
  idempotent) — direct-manager approval, SoD self-approval guard, 48h SLA with 50% reminder.
- **Start seam (spec J.1)**: `LeaveRequestSubmittedDomainEvent` raised on submission →
  `StartLeaveApprovalWorkflowHandler` starts the instance inside the same transaction (in-process
  outbox equivalence). Deliberately best-effort: no published definition or unlinked manager chain
  logs and degrades to HR's own approval screens — enabling the platform can never block a leave.
- **Outcome seam (spec §44/§45)**: `WorkflowInstanceCompleted/RejectedDomainEvent` raised on
  terminal transitions → `ApplyLeaveWorkflowOutcomeHandler` revalidates the request is still
  Pending and applies HR's own Approve/Reject handlers directly (balance consumption, attendance
  recalc, approval history stay HR-owned; the deciding user's linked employee is the recorded
  approver). A stale/technical failure is logged for reconciliation instead of rolling back the
  manager's recorded decision.
- **Migration**: `AddEmployeeAppUserLink`. **Tests**: +5 integration (start with rendered title to
  the manager's user, unlinked chain skips quietly, approve→leave Approved with approval row,
  reject→leave Rejected, stale outcome not applied). Full suite green (601 + 627).

## 2026-08-27 — Phase 4: Notification templates, preferences & email channel

- **Templates (NTF-TPL)**: `WorkflowNotificationTemplate` (code+channel+locale identity) +
  immutable published `WorkflowNotificationTemplateVersion` with a declared-variable whitelist —
  rendering substitutes ONLY declared variables. Admin API (list/get/create/update-draft/publish,
  permission `workflow:templates:manage`). Notification steps accept `templateCode` as an
  alternative to inline text (mutually exclusive, validated).
- **Notifier**: all notification intents now flow through one `WorkflowNotifier` — in-app row
  always persists; an email `WorkflowNotificationDelivery` (address snapshotted) queues when the
  user has an email and their per-category preference allows it. Escalations override preferences
  (spec §35 critical-notification rule).
- **Preferences**: per-category email opt-out (`GET/PUT workflow/notifications/preferences`),
  escalation locked on server-side, toggles on the notifications page.
- **Email channel (NTF-DEL)**: `WorkflowEmailDispatcher` claims Pending/Failed-and-due deliveries,
  sends via the existing `IEmailService` (SMTP adapter) with HTML escaping, exponential backoff
  and dead-lettering after 5 attempts; `WorkflowEmailHostedService` polls every 30s, isolated from
  the timer service so a provider outage never delays SLA work.
- **Migration**: `AddWorkflowNotificationPlatform`. **Tests**: +6 (delivery queued with snapshot,
  preference suppression, escalation override, dispatch sends + escapes HTML, failure backoff to
  dead-letter, published template immutable). Full suite green (601 + 633).

**All planned phases (P1–P6) are complete.** Remaining spec areas deliberately deferred (documented
for future work): quorum committees UI, business calendars for SLA math, template designer UI,
SMS/push channels, BPMN import, process analytics dashboards.

## 2026-08-27 — Production incident found during final verification (fixed)

Seeding the workflow permissions pushed the catalog to 246 codes; the Administrator access token
carries every code as a JWT claim (~8.5KB), which crossed nginx's default 8k request-header buffer
— every authenticated admin API call returned **400 Request Header Or Cookie Too Large**. Hotfix
`9768b7d1` raised `large_client_header_buffers` to 32k in `frontend/nginx.conf`.

**Structural debt to schedule**: permissions do not belong in the JWT at this scale. The real fix
is a server-side permission lookup (cached) plus an `/auth/me`-style endpoint for the frontend's
permission gating, keeping the token small no matter how the catalog grows.

## 2026-08-27 — Authoring UX rework (user feedback on /workflow/definitions)

- **Entity-type catalog**: new `WorkflowEntityType` table (module + code + display name, unique,
  seeded with hr/inventory/emr starters). Definition creation validates against it server-side —
  module and entity type are never free text again. List/create API under
  `workflow/definitions/entity-types`; a small catalog-admin section on the definitions page lets
  authorized users add new entries (module itself picked from the fixed module list).
- **Module + entity autocomplete**: the create form's Module select derives from the catalog and
  filters the Entity type select (display names, PrimeNG filter).
- **Visual steps builder** (`steps-builder.component`): clients author an ordered chain of steps —
  Approval / Task / Notification / Wait cards with plain-language fields (who approves via
  friendly resolver labels + user picker, approval rule Any/All/Quorum, self-approval guard, due
  hours, message text) — no JSON anywhere. The chain compiles to the step graph (auto keys,
  auto-next, terminal Completed appended; rejection uses the engine default). Existing linear
  graphs (incl. the seeded hr-leave-approval) round-trip into the builder; branching/conditional
  graphs auto-fall back to the **Advanced (JSON)** editor, which stays available behind a toggle
  on both the create form and the draft editor.
- Migration `AddWorkflowEntityTypeCatalog`; +2 catalog tests. Full suite green (601 + 643);
  his-workflow build/lint/test green.
- NOTE: deploy of this work is queued behind the GitHub Actions billing blocker.

## 2026-08-27 — Production verification (final)

- `/workflow/` app serves 200; Workflow tile appears for admins (module:workflow in moduleAccess).
- Admin login → all platform endpoints 200: definitions (returns the seeded published
  `hr-leave-approval` v1), tasks/mine, instances, notifications/mine, preferences (escalation
  locked), delegations/mine, assignable-users, templates.
- Cross-module regression check: emr/patients and hr/employees 200 again (the 400 incident healed).
