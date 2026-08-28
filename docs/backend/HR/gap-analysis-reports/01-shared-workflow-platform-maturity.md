# Report: Shared Workflow Platform — Maturity Assessment

## 1. API surface (`Controllers/Workflow/`)
All routes versioned `api/v1/workflow/*`, all `[Authorize]`.
- **WorkflowDefinitionsController**: list, entity-types catalog, get one, validate draft graph, create draft, update draft JSON, publish (immutable after).
- **WorkflowInstancesController**: list (filter definitionCode/status, paged), get, timeline (audit projection), start (`[Idempotent]`, business-key dedup), cancel.
- **WorkflowTasksController**: `/mine` inbox (status/type/overdue filters, paged), task detail, approve/reject (`[Idempotent]`, comment), complete (generic task), claim, reassign (audited, reason mandatory), comments.
- **WorkflowDelegationsController**: mine, assignable-users, create, revoke.
- **WorkflowNotificationsController**: mine (unread filter, paged), mark-read, preferences (per-category email opt-out).
- **WorkflowTemplatesController**: list/get/create-draft/update-draft/publish — notification template authoring with declared-variable whitelisting.

Real CQRS/MediatR-backed API, not stubs — every action → distinct command/query handler.

## 2. Domain capabilities (28 entity files)
- (a) Named definitions + versioning — **YES**. `WorkflowDefinition`+`WorkflowDefinitionVersion` (Draft/Invalid/Published/Deprecated/Retired); published immutable, instances pin their version.
- (b) Sequential AND parallel approval — **YES**. `WorkflowApprovalPolicy`: Any/All/Quorum(+count), aggregated over sibling `WorkflowTask` rows transactionally.
- (c) Dynamic approver resolution — **PARTIAL**. Resolvers exist: SpecificUser, Role, Initiator, ContextUser, DirectManager (walks `Employee.CurrentManagerId`→`AppUser`, added Phase 6). No native DepartmentHead/position-based resolver yet.
- (d) Delegation/substitute — **YES**. `WorkflowDelegation`: time-boxed, optional module scope, revocable, single-hop only, SoD-aware (skips a delegate who is the requester on a self-approval-guarded step).
- (e) Escalation/SLA timers — **YES**. `WorkflowTimer` durable rows, Scheduled→Dispatched via 30s-polling `WorkflowTimerHostedService`; step delays, SLA reminder-at-%, escalation-at-due.
- (f) Generic task/approval inbox — **YES**. `WorkflowTask` (assignee/priority/due-date/claim-complete-reassign state machine/optimistic RowVersion), denormalized source module/entity so one inbox serves all consumers.
- (g) Notification templates w/ channel+delivery+retry — **YES**. `WorkflowNotificationTemplate`(+Version, whitelisted variables, immutable published), `WorkflowNotification` (in-app/unread), `WorkflowNotificationDelivery` (channel/status: Pending/SentToProvider/Failed/DeadLettered, exponential backoff, 5-attempt cap), `WorkflowNotificationPreference` (per-category opt-out, escalations force-on).

Backed by `WorkflowAuditEvent` (append-only) + real JSON step-graph engine (`WorkflowGraph`/`WorkflowGraphValidator` — cycle detection, reachability, reference checks at publish). Per project's own progress log: 601+ passing tests across 6 completed phases, dated 2026-08-27.

## 3. Is anything consuming it today? — Mixed, important nuance
Not dead code, but not the primary path for most workflows it should serve.
- Real cross-module wiring exists: `Application/Features/Workflow/Integration/`: `HrLeave/StartLeaveApprovalWorkflowHandler` + `ApplyLeaveWorkflowOutcomeHandler`, `PurchaseRequisition/...`, `InventoryAdjustment/...` — react to domain events, apply outcomes back to Inventory/HR entities. Inventory has an integration-diagnostics page surfacing this.
- **BUT the HR-leave integration is explicitly best-effort/shadow**: `StartLeaveApprovalWorkflowHandler` doc comment: skipped silently if no published definition or manager has no linked AppUser, "so enabling the platform can never block leave submission... HR's own approval screens remain the path." Critically, `LeaveRequest.Submit()` still unconditionally sets `CurrentStage = LeaveRequestApprovalStage.ManagerReview` — **the legacy HR-local stage machine still drives the real approval UI**. Two approval mechanisms can run concurrently on the same leave record today.

## 4. Frontend + the pre-existing duplicate engine (CRITICAL FINDING)
`frontend/his-workflow` is a real Nx app (port 4207, `/workflow/`) with pages: tasks (My Inbox), instances (list+detail+timeline+admin cancel), definitions (visual steps builder + Advanced JSON editor, validate/publish), delegations, notifications center. Matches the shared platform API 1:1, wired into `his-shell` nav behind `module:workflow`.

**But one day earlier (commit `63043843`, 2026-08-26, "feat(hr): add Generic Workflow Engine and Business Rule Engine... Phase 15"), HR built its own separate, structurally near-identical generic workflow engine**: `Entities/Hr/{WorkflowDefinition, WorkflowInstance, WorkflowStepDefinition, WorkflowStepInstance, WorkflowDelegation, WorkflowEscalationEvent, WorkflowApprovalMode, WorkflowApproverSourceType}` + per-feature approval-stage entities (`LeaveRequestApproval(Stage)`, `ExpenseClaimApproval(Stage)`, `PayrollRunApproval(Stage)`, `PrivilegeApproval(Stage)`, `RequisitionApproval(Stage)`, `AttendanceAdjustmentApproval`). Exposed at `api/v1/hr/workflow-definitions` + `api/v1/hr/workflows/*`, actively consumed by HR's own `my-approvals` and `workflow-definitions` pages, both linked in HR nav. Already covers approval-mode (Any/all-count), approver-source-type (role/user/manager-hierarchy-level), SLA hours, condition JSON — exactly the local generic engine the new spec forbids, and it predates the shared platform by ONE DAY.

## 5. Docs
`docs/backend/workfloow/IMPLEMENTATION_PLAN.md` + `PROGRESS.md` (dated 2026-08-27): genuine design/build logs realizing `Shared_HIS_Workflow_Approval_Task_Notification_Platform_Requirements_EN.docx`. Describes an "in-process shared platform... module-agnostic engine, versioned immutable definitions, idempotent commands, append-only audit, extractable later without redesign." PROGRESS.md is a real changelog matching the code (includes a real production incident/hotfix: JWT permission-claim size blowing nginx's header buffer). Explicitly lists deferred scope: quorum-committee UI, business calendars, template designer UI, SMS/push, BPMN import, analytics dashboards.

## 6. Overall verdict
**(b) — reasonably complete, well-tested, real, partially integrated, but not yet the dominant path** — PLUS an unresolved architectural conflict: HR already built and actively uses its own local generic workflow engine (built the day before the shared platform), and the shared platform's only HR touchpoint (leave) is deliberately shadow/non-blocking rather than a cutover.

**For the migration decision:**
- Shared platform (engine+API+`his-workflow` UI) is production-grade in scope (versioning, Any/All/Quorum, delegation, SLA/escalation, templated multi-channel notification+retry, audit, permission-gated). Safe to build new HR approval features directly against it.
- Blocking work is NOT platform maturity — it's that HR's Leave/Expense/Payroll/Privilege/Requisition approvals were wired (2026-08-26) to HR's own duplicate engine one day before the shared platform existed. Migration means: (1) cut Leave over fully (remove shadow duplication, retire `LeaveRequestApprovalStage`), (2) port Expense/Payroll/Privilege/Requisition/Attendance off `Entities/Hr/WorkflowDefinition*` + `/hr/workflow-definitions`+`/hr/workflows/*` + `my-approvals`/`workflow-definitions` HR pages onto the shared platform's resolvers + `his-workflow` inbox — likely needs a `DepartmentHead`/position resolver if HR's manager-hierarchy-level/role rules depend on it (only DirectManager/Role/SpecificUser/Initiator/ContextUser exist today).
