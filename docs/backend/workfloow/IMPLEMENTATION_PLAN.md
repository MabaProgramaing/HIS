# Shared Workflow Platform — Implementation Plan

Source spec: `Shared_HIS_Workflow_Approval_Task_Notification_Platform_Requirements_EN.docx` (v1.0, 2026-08-27).

This plan maps the spec to the GreenLand HIS codebase (modular monolith: .NET backend with CQRS/MediatR,
single database, Angular/Nx frontend). The spec describes a distributed enterprise platform; here it is
realized as an in-process shared platform with durable tables and hosted services, keeping every
architectural boundary the spec mandates (module-agnostic engine, versioned immutable definitions,
idempotent commands, append-only audit) so it can be extracted later without redesign.

## Architecture decisions

- **One platform area, module-agnostic**: `GreenLand.Domain/Entities/Workflow/*` +
  `GreenLand.Application/Features/Workflow/*` + `Controllers/Workflow/*`. No HR/Inventory/EMR
  rules inside the engine (SWF-GOV-003).
- **Definitions are JSON step graphs** stored in `WorkflowDefinitionVersion.StepsJson`, validated on
  publish (graph correctness per SWF-VER-004). Published versions immutable (SWF-VER-001);
  in-flight instances pin their version (SWF-VER-002).
- **Engine** = application-layer `WorkflowEngine` service that advances one instance step-by-step
  inside the request transaction. Step types (initial set): Approval, HumanTask, Condition,
  Notification, Timer, Terminal. Parallel/quorum approval is modeled inside the Approval step's
  policy (Sequential / ParallelAll / ParallelAny / Quorum) rather than generic fork/join graphs —
  covers AC-04 without an unbounded graph runtime.
- **Approver resolvers**: SpecificUser, Role, DirectManager, DepartmentHead, Group. Resolution
  snapshot stored on the task (SWF-AUD). DirectManager/DepartmentHead resolve from HR org data via
  a narrow read-only interface owned by the platform (no direct writes, SWF-GOV-004 respected).
- **Idempotency**: StartWorkflow requires a business key; unique index on
  (DefinitionCode, SourceModule, SourceEntityId, BusinessKey) for active instances. Decisions use
  optimistic concurrency (RowVersion) + task status guard, so duplicate clicks / stale tabs cannot
  double-decide (SWF-TASK-003, AC-09).
- **Timers/SLA**: `WorkflowTimer` rows + a `WorkflowTimerHostedService` polling due timers with an
  UPDATE-lease (no in-memory timers — anti-pattern §66). Business-hours math kept simple first
  (calendar-days SLA), calendars later.
- **Notifications**: `NotificationTemplate(+Version)` with declared variables, in-app
  `Notification` persistence + unread state; channel adapters behind `INotificationChannel`
  (in-app now, email adapter stub with provider abstraction). Delivery states per NTF-DEL-002.
- **Audit**: append-only `WorkflowAuditEvent` written by the engine for every start/step/resolve/
  assign/decide/escalate/admin action (§51). Timeline API projects a human-readable view (§52).
- **Unified inbox frontend**: new Nx app `his-workflow` served at `/workflow/`, PrimeNG, same
  shell/nav conventions as his-emr. Views: My Tasks, My Approvals, Overdue, History, Delegations,
  Notifications center, Definitions admin (list/publish), Instance timeline.
- **Module onboarding (first real workflow)**: HR Leave Request — HR submit emits a platform start
  (in-process integration point `IWorkflowGateway`), manager approval chain, finalize command back
  into HR through the existing HR application service (revalidation stays in HR). This proves
  AC-07/AC-10/J.1 inside the monolith.

## Phases (each = build + lint + test + commit + push + deploy + prod verify)

1. **P1 Core runtime**: entities + EF config + migration; definition draft/validate/publish;
   start instance; engine (Condition/Notification/Terminal + Approval sequential); timeline;
   permissions; handler tests.
2. **P2 Tasks & approvals**: unified task model, inbox queries (My Tasks/Approvals/Overdue),
   claim/complete/comment, approve/reject/return, ParallelAll/Any/Quorum policies + resolver set,
   concurrency guards, tests.
3. **P3 Controls**: delegation CRUD + effective-actor resolution + audit of acting authority;
   SLA due dates, reminders + escalation via timer service; SoD (requester cannot approve own
   request); admin cancel/retry; tests.
4. **P4 Notifications**: templates + versions + publish, render with declared variables, in-app
   center (list/mark read), preferences, delivery attempts + retry states; tests.
5. **P5 Frontend**: `his-workflow` app (inbox, task detail + decision actions, timeline,
   delegations, notifications, definitions admin) + deploy wiring (nginx `/workflow/`, CI build).
6. **P6 Onboarding**: seed HR Leave Approval definition; wire HR leave request submit → start
   workflow; finalize/reject callbacks into HR with revalidation; end-to-end test; prod verify.

## Tracking

Progress log: `PROGRESS.md` next to this file. Each phase records commit hash, deploy run id and
prod verification result.
