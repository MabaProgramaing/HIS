# HR Local Workflow/Approval Engine — Violation Catalog

## 1. HR-local "generic engine" entities — genuinely generic, not narrow
All under `Entities/Hr/`. Own doc-comments call this "The Generic Workflow Engine" (an internal pre-existing spec reference, distinct from the NEW anti-local-engine rule).
- **WorkflowDefinition.cs** — Key/Name/EntityType(free-form string, routes ANY entity)/IsActive/ordered Steps. Looked up by Key (e.g. "CompensationChangeRequest.Approval") — fully generic.
- **WorkflowStepDefinition.cs** — StepOrder/ApprovalMode(Sequential/Parallel)/MinApprovalsRequired/ApproverSourceType(Role/SpecificUser/ManagerHierarchy/DepartmentHead)/ApproverRoleCode/ApproverUserId/ManagerHierarchyLevel/SlaHours/ConditionJson+ConditionEffect(Skip/AutoApprove/AutoReject). Full configurable step/routing/quorum/condition/SLA definition — textbook generic engine.
- **WorkflowInstance.cs** — EntityType(string)+EntityId(Guid) polymorphic pointer to ANY owning record; ContextDataJson snapshot; status Running/Approved/Rejected/ReturnedForModification/Cancelled.
- **WorkflowStepInstance.cs** — per-step runtime state, SLA due date, OverrideApproverEmployeeId (reassignment).
- **WorkflowDelegation.cs** — generic delegation engine, unscoped by role/entity type.
- **WorkflowEscalationEvent.cs** — append-only SLA-breach log.
- **WorkflowStepDecision.cs** — one decision row per step (parallel quorum support) — "the generic replacement for every per-module XxxApproval audit-trail entity" per own comment.
- Enums: WorkflowInstanceStatus/StepStatus/ApprovalMode/ApproverSourceType/StepConditionEffect/StepDecisionType — all engine plumbing.
- **BusinessRuleDefinition.cs** — parallel declarative rule engine sharing the same ConditionJson grammar (`RuleConditionEvaluator.cs`). NARROWER blast radius (see below) — used only for credential-requirement rules, not approval routing.
- **Notification.cs/NotificationChannel/NotificationDeliveryStatus/NotificationType** — see item 5, the more defensible piece.

**Legacy hardcoded per-feature approval entities** (AttendanceAdjustmentApproval/Stage, ExpenseClaimApproval/ExpenseApprovalStage, LeaveRequestApproval/Stage, PayrollRunApproval/PayrollApprovalStage, PrivilegeApproval/Stage, RequisitionApproval/Stage) are the OPPOSITE pattern: narrow, fixed-arity (2-5 stage) enum + append-only audit-trail entity per feature, no EntityType/Key indirection. WorkflowDefinition's own doc-comment names these as what the generic engine was built to "replace." They were NOT actually replaced — both patterns coexist.

## 2. Consumers — two/three parallel approval mechanisms coexist
- **CompensationChangeRequest is the ONLY feature routed through the HR-local generic engine.** `SubmitCompensationChangeRequestCommandHandler.cs:47` calls `workflowRuntime.StartAsync(WorkflowKey, "CompensationChangeRequest", changeRequest.Id, ...)` (WorkflowKey="CompensationChangeRequest.Approval"). Approve/Reject/Cancel call `IWorkflowRuntime.DecideAsync`/`CancelAsync`.
- **LeaveRequest, PayrollRun, PrivilegeRequest, RecruitmentRequisition, ExpenseClaim, AttendanceAdjustmentRequest bypass the generic engine entirely**, hardcoding their own stage machine in command handlers — e.g. `ApproveLeaveRequestCommandHandler.cs:57`: `LeaveRequestApproval.Create(...)`. Same pattern in Privilege/Payroll/Requisition/Expense/AttendanceAdjustment approve handlers.
- `IWorkflowRuntime.ListPendingApprovalsAsync` is documented as "Every Pending step instance system-wide" — cross-entity-type inbox aggregation, currently populated only by CompensationChangeRequest but architected for any future caller.

## 3. Controllers/Hr endpoints
- **WorkflowDefinitionsController.cs** (`api/v{v}/hr/workflow-definitions`): GET {id}, POST {id}/steps, DELETE {id}/steps/{stepId}, PUT {id}/activate, PUT {id}/deactivate.
- **WorkflowInstancesController.cs** (`api/v{v}/hr/workflows`): GET my-pending-approvals, PUT instances/{id}/decide, POST delegations, DELETE delegations/{id}, PUT steps/{id}/reassign, POST evaluate-sla-breaches.
- **BusinessRuleDefinitionsController.cs** (`api/v{v}/hr/business-rules`): GET/GET{id}/POST/PUT{id}/PUT{id}/activate/PUT{id}/deactivate.
- **NotificationsController.cs** (`api/v{v}/hr/notifications`): GET my, PUT {id}/read.

## 4. Frontend usage
- `workflow-definitions.service.ts` → `/hr/workflow-definitions[...]` only.
- `business-rules.service.ts` → `/hr/business-rules[...]`.
- `notifications.service.ts` → `/hr/notifications/my`, `/hr/notifications/{id}/read`.
- **`my-approvals.service.ts`** → `/hr/workflows/my-pending-approvals`, `/hr/workflows/instances/{id}/decide`, `/hr/workflows/delegations`. Model `PendingWorkflowApproval` has explicit `entityType: string` + comment mapping decisions to `WorkflowStepDecisionType` — **this IS the forbidden generic cross-request-type inbox UI**, confirmed backend+frontend, even though only compensation requests currently populate it.

## 5. Legitimate "notify" concept exists — worth keeping
`INotificationService.NotifyAsync`/`NotificationService.cs` much thinner than "Notification Engine" label suggests: no templates, no retry/backoff queue, no delivery-attempt tracking beyond one Pending→Sent/Failed row per (recipient,channel). Just: create in-app Notification row, optionally one synchronous email send, mark Sent/Failed, never throw. 12 call sites across unrelated features (leave approve/reject, MSS leave approvals, 4 expiry-scan jobs, workflow escalation notifier) — none need routing/templating/multi-channel orchestration. Defensible "tell employee X about event Y" utility, architecturally much smaller than the shared platform's own notification module (preferences/templates/versioned content). Reasonable to keep narrow (or delegate to shared platform primitives later) rather than treat as equally severe as the Workflow/BusinessRule engine.

## IMPORTANT: a fully-built shared workflow platform ALREADY EXISTS separately from HR
`Entities/Workflow/`, `Application/Features/Workflow/` (Definitions/Delegations/Engine/EntityTypes/Instances/Notifications/Tasks/Templates/Integration/{HrLeave,InventoryAdjustment,PurchaseRequisition}), `Controllers/Workflow/`. **Already wired to LeaveRequest** via domain events: `StartLeaveApprovalWorkflowHandler.cs` listens for `LeaveRequestSubmittedDomainEvent`, best-effort-starts a platform WorkflowInstance only if an admin published a `hr-leave-approval` definition; `ApplyLeaveWorkflowOutcomeHandler.cs` applies the outcome by calling HR's OWN `ApproveLeaveRequestCommandHandler`/`RejectLeaveRequestCommandHandler` directly (not duplicating logic). **This is precisely the reference pattern the target spec wants** — domain events + integration ports, platform plugs in without redesigning HR — but it exists for only ONE of six approval flows, alongside (not replacing) the fully hardcoded LeaveRequestApproval path, and alongside the separate HR-local generic engine used only by CompensationChangeRequest. **Three different mechanisms for "approve a request" currently coexist in HR.**

## 6. Blast radius

**Core generic-engine violation (should be removed/replaced): ≈65 files**
- Domain: 13 files (WorkflowDefinition/Instance/StepDefinition/StepInstance/Delegation/EscalationEvent/StepDecision + 6 enums)
- Application: `Features/Hr/Workflows/**` = 39 files (Definitions, Jobs, Runtime incl. WorkflowRuntimeService.cs/IWorkflowRuntime.cs/WorkflowEscalationNotifier.cs)
- Controllers: 2 files (WorkflowDefinitionsController, WorkflowInstancesController under Hr)
- Frontend: workflow-definitions/ (4) + my-approvals/ (3) = 7 files
- Direct consumers to rewire: SubmitCompensationChangeRequestCommandHandler + Approve/Reject/Cancel siblings = 4 files

**Secondary/lower-confidence (BusinessRuleDefinition): ≈27 files** — not approval/task/notification routing, it's a rules table for credential requirements. Domain 1, Application 18, Controller 1, Frontend 4, consumers 3 query handlers. Recommend evaluating separately — may not need removal, just review.

**Notification piece (defensible utility): ≈16 files** — Domain 4, Application 8, Controller 1, Frontend 3. Likely keep-and-simplify rather than remove.

**Legacy per-feature approval entities (already close to target shape — likely STAY):** 12 domain files (Leave/Payroll/Privilege/Requisition/Expense/AttendanceAdjustment Approval+Stage) + their 12 approve/reject handlers — already domain-owned status/audit-trail entities per feature, matching the target end-state; gap is only that routing logic lives inline instead of being delegated via domain events (the way LeaveRequest's hr-leave-approval integration already demonstrates).

**EF migrations**: 33 migration files touch Hr Workflow*/BusinessRuleDefinitions/Notifications tables — schema history, sizing info for a future consolidating migration, not files to edit directly.

## Recommended path
Use the ALREADY-EXISTING `HrLeave` integration (`Features/Workflow/Integration/HrLeave/*`) as the template. For CompensationChangeRequest: replace `IWorkflowRuntime.StartAsync`/`DecideAsync` calls with a domain event (`CompensationChangeRequestSubmittedDomainEvent` etc.) + new `Features/Workflow/Integration/HrCompensation/*` handler pair, then delete the HR-local engine (~65 files). Retire `my-approvals`/`workflow-definitions` frontend pages in favor of shared `Controllers/Workflow` endpoints (`WorkflowTasksController`, `WorkflowDefinitionsController` under `Controllers/Workflow/`) and the `his-workflow` app. Leave the five other legacy approval flows' domain entities/enums as-is (already correct shape); only migrate their ROUTING to platform integration handlers as real business need arises, same pattern as Leave — except Leave itself still needs the shadow-duplication resolved (see report 01).
