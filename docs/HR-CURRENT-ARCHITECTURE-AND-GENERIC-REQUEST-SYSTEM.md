# HR — Current Architecture and "Generic Request" System

**Type:** Architecture audit / as-built documentation
**Date:** 2026-08-28
**Scope:** The HR subsystem of the GreenLand HIS monorepo, with special focus on how *requests* and
*approvals* are actually implemented today.
**Method:** Direct inspection of source code, EF Core entity configurations, migrations, the model
snapshot, CQRS commands/queries/handlers/validators, controllers, Angular models/services/pages, seeders,
and the existing test suites. Where the existing documentation and the implementation disagree, **the
implementation is reported as fact and the discrepancy is flagged**.

> **Read this first — the single most important finding.**
> The brief for this document assumed an architecture shaped like
> `Generic Request Envelope → Request Type Definition → Dynamic Form → Dynamic Payload → Validator →
> Handler → Finalizer`.
> **That architecture does not exist in this codebase.** There is no `HRRequest`, no `RequestType`, no
> `RequestFieldDefinition`, no `RequestFieldValue`, no dynamic form renderer, and no request-type
> registry/handler-key dispatch anywhere in HR (verified by exhaustive grep across
> `backend/src` and `frontend/his-hr`).
> What *is* generic in HR is **approval routing**, not requests. Every HR request is a **strongly typed
> domain entity with its own table, its own columns, its own status enum, its own CQRS commands, and its
> own hand-written Angular page**. Three different approval mechanisms sit on top of those typed
> entities, and they coexist. Sections 3, 7, 8 and 25 develop this in full.

---

## Table of contents

1. [Repository / project structure](#1-repository--project-structure)
2. [HR domain overview](#2-hr-domain-overview)
3. [The "generic request system" — executive summary](#3-the-generic-request-system--executive-summary)
4. [Core entities of the generic (approval) layer](#4-core-entities-of-the-generic-approval-layer)
5. [How request types are defined](#5-how-request-types-are-defined)
6. [Generic form system](#6-generic-form-system)
7. [Data storage strategy](#7-data-storage-strategy)
8. [Generic vs strongly typed requests](#8-generic-vs-strongly-typed-requests)
9. [Request lifecycle](#9-request-lifecycle)
10. [Request creation flow](#10-request-creation-flow)
11. [Validation architecture](#11-validation-architecture)
12. [Request handler / processor architecture](#12-request-handler--processor-architecture)
13. [Finalization / business effects](#13-finalization--business-effects)
14. [Domain model impact](#14-domain-model-impact)
15. [Database design analysis](#15-database-design-analysis)
16. [Frontend architecture](#16-frontend-architecture)
17. [Request detail pages](#17-request-detail-pages)
18. [Searching / filtering / reporting](#18-searching--filtering--reporting)
19. [Attachment architecture](#19-attachment-architecture)
20. [Comment / history / audit architecture](#20-comment--history--audit-architecture)
21. [Workflow / approval readiness](#21-workflow--approval-readiness)
22. [Notification implementation](#22-notification-implementation)
23. [Domain events / outbox](#23-domain-events--outbox)
24. [Request type extensibility test](#24-request-type-extensibility-test)
25. [Generic architecture classification](#25-generic-architecture-classification)
26. [Architectural strengths](#26-architectural-strengths)
27. [Architectural risks](#27-architectural-risks)
28. [Generic vs domain boundary assessment](#28-generic-vs-domain-boundary-assessment)
29. [Complexity / technical debt hotspots](#29-complexity--technical-debt-hotspots)
30. [Current test coverage](#30-current-test-coverage)
31. [Real request walkthroughs](#31-real-request-walkthroughs)
32. [Architecture diagrams](#32-architecture-diagrams)
33. [File / class index](#33-file--class-index)
34. [Final architecture summary](#34-final-architecture-summary)
35. [Findings classification](#35-findings-classification)

---

## 1. Repository / project structure

### 1.1 Actual tree (HR-relevant paths only)

```text
greenland-his/
├── backend/
│   ├── src/
│   │   ├── Core/
│   │   │   ├── GreenLand.Domain/                     # No dependencies. Entities + enums + domain events.
│   │   │   │   ├── Common/                           # AuditableEntity, IDomainEvent, base types
│   │   │   │   ├── Entities/
│   │   │   │   │   ├── Hr/                           # 322 files: 162 entity classes + 160 enums (FLAT folder)
│   │   │   │   │   ├── Workflow/                     # 30 files: the SHARED cross-module workflow platform
│   │   │   │   │   ├── Shared/                       # AppUser, Role, Permission, AuditLog, AuditEvent, Session
│   │   │   │   │   ├── Emr/  Billing/  Inventory/  Integration/
│   │   │   │   ├── Events/                           # ~70 domain events (incl. LeaveRequestSubmittedDomainEvent)
│   │   │   │   └── ValueObjects/                     # PersonName, ContactInfo, ...
│   │   │   └── GreenLand.Application/                # MediatR CQRS, FluentValidation, no EF provider
│   │   │       ├── Common/
│   │   │       │   ├── Behaviors/                    # Validation, Authorization, Transaction, AuditLogging, Logging, Performance, ExceptionHandling
│   │   │       │   ├── Events/                       # DomainEventNotification<T> adapter
│   │   │       │   ├── Integration/                  # IntegrationEvent, IIntegrationEventPublisher, OutboxDispatcher, IInboxGuard, ICorrelationContext
│   │   │       │   ├── Interfaces/                   # IApplicationDbContext (324 DbSets), IUnitOfWork, INotificationService, ...
│   │   │       │   ├── Messaging/                    # ICommand, IQuery, IRequirePermission, IAuditableAction, ISkipTransaction
│   │   │       │   ├── Models/                       # Result / Error / PagedResult
│   │   │       │   └── Services/                     # RuleConditionEvaluator, CurrentEmployeeResolver, SensitiveDataMasker
│   │   │       └── Features/
│   │   │           ├── Hr/                           # 98 sub-module folders (one per HR functional area)
│   │   │           │   ├── Workflows/                # HR-LOCAL approval engine (definitions + runtime + jobs)
│   │   │           │   ├── BusinessRules/            # HR-LOCAL declarative rule engine
│   │   │           │   ├── Notifications/            # HR-LOCAL notification engine + Hangfire jobs
│   │   │           │   ├── Ess/  Mss/                # Self-service facades over the typed modules
│   │   │           │   └── LeaveRequests/ Overtime/ ShiftMarketplace/ AttendanceAdjustments/ ...
│   │   │           └── Workflow/                     # SHARED cross-module platform (engine, tasks, notifications)
│   │   │               └── Integration/HrLeave/      # The only HR↔platform seam that exists
│   │   ├── Infrastructure/
│   │   │   ├── GreenLand.Persistence/
│   │   │   │   ├── ApplicationDbContext.cs           # implements IApplicationDbContext
│   │   │   │   ├── Configurations/Hr/                # 162 IEntityTypeConfiguration classes → schema "hr"
│   │   │   │   ├── Configurations/Workflow/          # 16 configurations → schema "workflow"
│   │   │   │   ├── Migrations/                       # 107 migrations
│   │   │   │   ├── Interceptors/                     # DispatchDomainEventsInterceptor, auditing, soft delete
│   │   │   │   └── Seed/                             # IdentitySeeder (permissions/roles), WorkflowDefinitionSeeder
│   │   │   ├── GreenLand.Infrastructure/             # Repositories (generic repo + UoW), Services (email, files, clock)
│   │   │   └── GreenLand.Identity/                   # Auth / JWT
│   │   └── Presentation/
│   │       └── GreenLand.API/
│   │           ├── Controllers/Hr/                   # 110 controllers
│   │           ├── Controllers/Workflow/             # 6 controllers
│   │           ├── Services/                         # 3 hosted services (workflow timers, workflow email, outbox)
│   │           └── Program.cs                        # Hangfire recurring jobs incl. WorkflowEscalationNotificationJob
│   └── tests/
│       ├── GreenLand.Domain.Tests/Entities/Hr/       # 48 entity state-machine test classes
│       └── GreenLand.Application.Tests/Features/     # Hr/ (17 classes) + Workflow/ (7 classes)
├── frontend/                                          # Nx workspace
│   ├── his-hr/src/app/                               # 97 feature folders, 347 .ts files, 172 routes
│   │   ├── shared/hr-nav.component.ts                # 16-group HR sidebar
│   │   ├── shared/rule-condition.util.ts             # the ONLY shared "generic" helper in his-hr
│   │   ├── leave-requests/  overtime/  compensation-requests/  attendance-adjustments/ ...
│   │   ├── my-approvals/                             # the HR-local generic approvals inbox
│   │   ├── workflow-definitions/  business-rules/    # admin config screens
│   │   └── ess/  mss/                                # self-service hubs
│   ├── his-workflow/src/app/                         # the SHARED platform app (tasks/instances/definitions/...)
│   ├── his-shared/src/lib/                           # PrimeNG-based UI kit, auth, http, i18n
│   └── his-shell/
└── docs/
    ├── backend/HR/                                   # roadmap + phase summary + the 241-section source spec
    └── backend/workfloow/                            # shared-platform plan + progress log + .docx requirements
```

### 1.2 Role of each major folder

| Folder | Role |
| --- | --- |
| `GreenLand.Domain/Entities/Hr` | All HR aggregates and enums, **flat, no sub-folders**. Rich domain models: private setters, static `Create` factories, guarded state transitions that `throw` on invariant violation. |
| `GreenLand.Domain/Entities/Workflow` | A **separate, module-agnostic** workflow platform domain (definitions/versions/instances/tasks/decisions/timers/notifications). Namespace-collides deliberately with `Entities.Hr` on `WorkflowDefinition`, `WorkflowInstance`, `WorkflowStepInstance`, `WorkflowDelegation`, `WorkflowStepStatus`, `WorkflowInstanceStatus`. |
| `GreenLand.Application/Features/Hr/<Area>` | One folder per functional area, each with `Commands/<Name>/{Command,Handler,Validator}.cs`, `Queries/<Name>/{Query,Handler,Validator}.cs`, `DTOs/`, and occasionally a plain service (`LeaveLedgerPoster`, `AttendanceRecalculationRunner`, `PayrollCalculationRunner`). |
| `GreenLand.Application/Features/Hr/Workflows` | The **HR-local generic approval engine**: definition CRUD + `WorkflowRuntimeService` + escalation job. |
| `GreenLand.Application/Features/Workflow` | The **shared platform**: `WorkflowEngine`, graph parser/validator, tasks, delegations, notifications, templates, timers, plus `Integration/<Module>` start/outcome seams. |
| `GreenLand.Persistence/Configurations/Hr` | 162 fluent configurations. Every HR table lives in PostgreSQL schema `hr`. |
| `GreenLand.Persistence/Configurations/Workflow` | 16 configurations in schema `workflow`. Platform tables that collide by class name are renamed (`PlatformWorkflowDefinitions`, `PlatformWorkflowInstances`, `PlatformWorkflowStepInstances`, `PlatformWorkflowDelegations`). |
| `GreenLand.API/Controllers/Hr` | 110 thin controllers, each `[Authorize]`, `api/v{version:apiVersion}/hr/<resource>`, delegating to MediatR and mapping `Result` → `IActionResult`. |
| `frontend/his-hr` | Angular standalone-component app. **One folder per HR feature**, each with `<feature>.page.ts`, `<feature>.service.ts`, `<feature>.models.ts`. No shared form engine. |
| `frontend/his-workflow` | Separate Angular app for the shared platform (unified inbox, instances, definitions builder, delegations, notifications). |

---

## 2. HR domain overview

Functional coverage, verified against entities + Application features + controllers + frontend pages.
"Fully implemented" here means: domain entity(ies) + EF configuration + migration + CQRS commands and
queries + controller + at least one Angular page.

| # | Functional area | Status | Principal entities |
| --- | --- | --- | --- |
| 1 | Organization / Facility / OrgUnit / CostCenter | Fully implemented | `Organization`, `Facility`, `OrgUnit`, `CostCenter` |
| 2 | Job architecture (families, grades, jobs, descriptions) | Fully implemented | `JobFamily`, `JobGrade`, `Job`, `JobDescription`, `JobDescriptionAcknowledgement` |
| 3 | Positions & workforce establishment | Fully implemented | `Position`, `PositionCompetency`, `WorkforceEstablishment`, `StaffingStandard` |
| 4 | Employee master + history | Fully implemented | `Employee`, `EmploymentAssignment`, `EmployeeDependent`, `EmployeeDocument`, `ServiceBreak` |
| 5 | Contracts & probation | Fully implemented | `EmploymentContract`, `ProbationRecord`, `ProbationReview` |
| 6 | Onboarding | Fully implemented | `OnboardingTemplate`, `OnboardingTemplateTask`, `OnboardingInstance`, `OnboardingTaskInstance` |
| 7 | Recruitment / ATS | Fully implemented | `RecruitmentRequisition`, `RequisitionApproval`, `Candidate`, `JobApplication`, `Interview`, `InterviewScorecard`, `Offer`, `PreEmploymentCheck` |
| 8 | Credentialing & clinical privileging | Fully implemented | `Credential`, `CredentialVerification`, `ClinicalPrivilege`, `PrivilegeRequest`, `PrivilegeApproval`, `PrivilegeHistory`, `OppeEvaluation`, `FppeEvaluation`, `Competency` |
| 9 | Attendance & time | Fully implemented | `RawAttendanceTransaction`, `AttendanceRecord`, `AttendanceCalculator`, `AttendanceAdjustmentRequest`, `AttendanceAdjustmentApproval`, `BiometricDevice` |
| 10 | Rostering / shift marketplace / on-call | Fully implemented | `RosterPeriod`, `RosterEntry`, `RosterRequirement`, `RosterConflict`, `ShiftSwapRequest`, `OnCallAssignment`, `CallBackEvent`, `OvertimeRequest` |
| 11 | Leave & absence | Fully implemented | `LeaveType`, `LeavePolicy`, `LeaveBalance`, `LeaveLedgerEntry`, `LeaveRequest`, `LeaveRequestApproval`, `AbsenceRecord`, `PublicHoliday` |
| 12 | Payroll | Fully implemented | `PayrollComponent`, `PayrollRun`, `PayrollRunApproval`, `Payslip`, `PayslipLine`, `PayrollBankBatch`, `PayrollJournalEntry`, `PayrollAccountMapping` |
| 13 | Compensation & benefits | Fully implemented | `SalaryBand`, `SalaryStep`, `CompensationChangeRequest`, `BenefitPlan`, `BenefitEnrollment`, `InsurancePlan`, `InsuranceEnrollment`, `EmployeeLoan`, `ExpenseClaim` |
| 14 | Performance & talent | Fully implemented | `PerformanceReviewCycle`, `PerformanceReview`, `PerformanceGoal`, `CalibrationSession`, `PerformanceImprovementPlan`, `SuccessionPlan`, `CareerDevelopmentPlan` |
| 15 | Training / LMS | Fully implemented | `TrainingCourse`, `TrainingSession`, `TrainingEnrollment` |
| 16 | Employee relations | Fully implemented | `DisciplinaryCase`, `DisciplinaryAction`, `Grievance`, `GrievanceInvestigationNote` |
| 17 | Occupational health & safety | Fully implemented | `OccupationalHealthAssessment`, `VaccinationRecord`, `ExposureIncident`, `ExposureFollowUpTest`, `SafetyIncident` |
| 18 | Workforce planning & analytics | Fully implemented | `WorkloadAssessment`, `StaffingPool`, plus report queries under `Features/Hr/Reports` and `Features/Hr/Dashboards` |
| 19 | ESS / MSS | Fully implemented | No entities of its own — thin facades (`Features/Hr/Ess`, `Features/Hr/Mss`) over the typed modules |
| 20 | HR service desk | Fully implemented | `HrTicket`, `TicketComment` |
| 21 | Offboarding & final settlement | Fully implemented | `OffboardingCase`, `OffboardingClearance`, `KnowledgeTransferTask`, `EndOfServicePolicy` |
| 22 | Documents & letters | Fully implemented | `EmployeeDocument`, `LetterTemplate`, `GeneratedLetter`, `PolicyDocument` |
| 23 | Committees & surveys | Fully implemented | `Committee`, `CommitteeMeeting`, `CommitteeDecision`, `Survey`, `SurveyQuestion`, `SurveyResponse`, `SurveyAnswer` |
| 24 | Work authorization / visas | Fully implemented | `WorkAuthorization` |
| 25 | Assets & access management | Fully implemented | `EmployeeAsset`, plus `Features/Hr/AccessManagement` |
| 26 | HR-local workflow engine | Fully implemented, **one consumer** | `WorkflowDefinition`, `WorkflowStepDefinition`, `WorkflowInstance`, `WorkflowStepInstance`, `WorkflowStepDecision`, `WorkflowDelegation`, `WorkflowEscalationEvent` (all in `Entities.Hr`) |
| 27 | HR-local business rules engine | **Partially implemented** | `BusinessRuleDefinition` — full CRUD + evaluation service, but **only the `RequireCredentialType` action type is consumed anywhere** (`IBusinessRuleEvaluationService` XML doc states this explicitly) |
| 28 | HR-local notification engine | Fully implemented | `Notification`, `NotificationChannel`, `NotificationType` + `NotificationService` + 4 Hangfire expiry jobs |
| 29 | Integration hub | **Partially implemented** | `IntegrationMessageLog` — 7 HR domain events are logged in-process; `RetryCount`, `ErrorMessage`, `Failed`/`DeadLettered` statuses are declared but **never written** (documented as deliberate in the entity XML doc) |
| 30 | Predictive analytics / AI insights | **Skeleton** | `IHrInsightsAiService` interface + `Features/Hr/PredictiveAnalytics`; no ML model, heuristic queries only |
| 31 | **Generic request framework** | **Not found** | — see §3 |

**Not found (searched for explicitly, absent):** `HRRequest`, `GenericRequest`, `RequestType`,
`RequestCategory`, `RequestFieldDefinition`, `RequestFieldOption`, `RequestValue`/`RequestFieldValue`,
`RequestAttachment`, `RequestComment`, `RequestHistory`, `RequestStatusHistory`, `RequestAction`,
`IHrRequestHandler`, `RequestProcessor`, `RequestFinalizerResolver`, `HandlerKey`, `DynamicFormService`.

---

## 3. The "generic request system" — executive summary

### 3.1 What "generic" actually means here

In this codebase, **"generic" applies to approval routing and to a small condition-expression language —
never to the request payload, the request schema, or the request UI.**

There is no single generic request system. There are **three coexisting approval mechanisms**, all
operating on strongly typed HR entities:

| # | Mechanism | Where it lives | Configurable at runtime? | Consumers today |
| --- | --- | --- | --- | --- |
| **A** | **Hardcoded per-entity approval chains** | Inside each HR entity (`CurrentStage` enum + a sibling `*Approval` audit entity) | No — stage enums are compiled in | Leave, Attendance adjustment, Expense claim, Privilege request, Recruitment requisition, Payroll run. Plus single-decision entities: Overtime, Shift swap, Loan |
| **B** | **HR-local Generic Workflow Engine** | `Entities.Hr.WorkflowDefinition` + `Features/Hr/Workflows/Runtime/WorkflowRuntimeService.cs`, tables in schema `hr` | **Yes** — admins create definitions + steps through `/hr/workflow-definitions` | **Exactly one: `CompensationChangeRequest`** (workflow key `"CompensationChangeRequest.Approval"`) |
| **C** | **Shared cross-module Workflow Platform** | `Entities.Workflow.*` + `Features/Workflow/Engine/WorkflowEngine.cs`, tables in schema `workflow`, own Angular app `his-workflow` | **Yes** — versioned, published JSON step graphs | **Exactly one HR entity: `LeaveRequest`** (definition code `hr-leave-approval`), plus 3 Inventory entities |

`LeaveRequest` is therefore driven by **both A and C simultaneously**: the platform (C) routes the manager
task, and when it terminates it calls HR's own `ApproveLeaveRequestCommandHandler`, which walks the
hardcoded stage chain (A). See §31.3.

### 3.2 The actual architecture, drawn

```text
┌─────────────────────────────────────────────────────────────────────────────┐
│  WHAT DOES NOT EXIST                                                        │
│    Employee → RequestType → Generic Request → Dynamic Request Data →        │
│    Dynamic Validation → Dynamic Handler → Finalizer                         │
└─────────────────────────────────────────────────────────────────────────────┘

WHAT EXISTS  (one lane per request kind; the lanes are independent)

  Angular page (hand-written, per request type)
        │  typed JSON body
        ▼
  Controller  api/v1/hr/<resource>          ← 110 controllers, one per resource
        │
        ▼
  MediatR pipeline: Logging → Exception → Performance → Authorization(IRequirePermission)
                    → Validation(FluentValidation) → Transaction → AuditLogging
        │
        ▼
  <Verb><Entity>CommandHandler              ← hand-written, per request type
        │
        ├─── typed domain entity  (own table, own columns, own status enum)
        │
        └─── approval routing, ONE of:
             ┌── (A) entity.CurrentStage advance + <Entity>Approval audit row
             ├── (B) IWorkflowRuntime.StartAsync/DecideAsync   → hr.WorkflowInstances
             └── (C) domain event → Features/Workflow/Integration/<Module>/Start…Handler
                                       → workflow.PlatformWorkflowInstances + WorkflowTasks
        │
        ▼
  Finalization: hand-written inside the same command handler
     (leave ledger posting, attendance recalculation, contract revision, …)
```

### 3.3 Concrete evidence

* `backend/src/Core/GreenLand.Application/Features/Hr/` contains **98** feature folders. Every single one
  models a *named* HR concept. None is named `Requests`, `GenericRequests`, or `RequestTypes`.
* `IApplicationDbContext` exposes **324 DbSets**. None of them is a generic request, request type,
  request field, or request value set.
* `frontend/his-hr/src/app/shared/` contains exactly **three files**: `hr-nav.component.ts`,
  `hr-nav.component.scss`, `rule-condition.util.ts`. There is no `DynamicRequestForm`, `FieldRenderer`,
  or `RequestTypeSelector` component.
* `IWorkflowRuntime.StartAsync(...)` is called from exactly **one** production call site:
  [`SubmitCompensationChangeRequestCommandHandler.cs:47`](backend/src/Core/GreenLand.Application/Features/Hr/CompensationManagement/Commands/SubmitCompensationChangeRequest/SubmitCompensationChangeRequestCommandHandler.cs:47).
* The only two truly generic runtime artefacts in HR are
  [`RuleConditionEvaluator`](backend/src/Core/GreenLand.Application/Common/Services/RuleConditionEvaluator.cs)
  (a JSON boolean-expression evaluator shared by mechanism B's step conditions and the business-rule
  engine) and
  [`ReportResultDto`](backend/src/Core/GreenLand.Application/Features/Hr/Reports/DTOs/ReportResultDto.cs)
  (a shared tabular output shape — whose own XML doc says "This is deliberately not a configurable
  report-builder").

### 3.4 Discrepancy with existing documentation

`docs/backend/HR/2026-08-24-hr-roadmap.md` (Phase 15) and the XML doc on
`Entities/Hr/WorkflowDefinition.cs` both describe the HR engine as the thing that "replaces the fixed,
hardcoded per-module stage enum + audit-trail-entity shape **every** prior approval-chain module in this
codebase used."

**Implementation reality:** the retrofit was applied to `CompensationChangeRequest` only. Migration
`20260825235404_AddHrWorkflowAndBusinessRuleEngine.cs` drops exactly one table
(`hr.CompensationChangeRequestApprovals`) and one pair of columns. `LeaveRequestApproval`,
`AttendanceAdjustmentApproval`, `ExpenseClaimApproval`, `PrivilegeApproval`, `RequisitionApproval` and
`PayrollRunApproval` — with their `*ApprovalStage` enums — all still exist and are still the live path.
The generalisation is therefore **stated as complete in prose and is ~14% complete in code (1 of 7
chains)**.

---

## 4. Core entities of the generic (approval) layer

Because there is no generic *request* entity, this section documents the entities of the two generic
*approval* engines, plus the per-entity approval-audit entities they were meant to replace.

### 4.1 Mechanism B — HR-local Generic Workflow Engine (`hr` schema)

All types live in `backend/src/Core/GreenLand.Domain/Entities/Hr/`. All derive from `AuditableEntity`
(`Id` GUID v7 PK, `CreatedAt/CreatedBy/UpdatedAt/UpdatedBy`, `IsDeleted` soft delete, `RowVersion`
concurrency token).

| Entity | File | Table | Purpose | Key fields | Relationships |
| --- | --- | --- | --- | --- | --- |
| `WorkflowDefinition` | `Hr/WorkflowDefinition.cs` | `hr.WorkflowDefinitions` | A named, admin-authored approval chain, looked up by `Key`. Immutable once activated. | `Key` (≤200), `Name`, `Description`, `EntityType` (≤100, **free-text string**), `IsActive` | Owns `_steps` (field-only navigation) |
| `WorkflowStepDefinition` | `Hr/WorkflowStepDefinition.cs` | `hr.WorkflowStepDefinitions` | One ordered step: who decides, how many, SLA, optional condition | `StepOrder`, `Name`, `ApprovalMode`, `MinApprovalsRequired` (1–20), `ApproverSourceType`, `ApproverRoleCode`, `ApproverUserId`, `ManagerHierarchyLevel`, `SlaHours`, `ConditionJson` (**jsonb**), `ConditionEffect` | FK → `WorkflowDefinitions` (Restrict); FK `ApproverUserId` → `hr.Employees` |
| `WorkflowInstance` | `Hr/WorkflowInstance.cs` | `hr.WorkflowInstances` | One running/finished execution against a concrete entity | `EntityType` (string), `EntityId` (**untyped GUID, no FK**), `RequesterEmployeeId`, `Status`, `CurrentStepDefinitionId`, `ContextDataJson` (**jsonb**), `StartedAt`, `CompletedAt`, `RejectionReason` | FK → `WorkflowDefinitions`, `Employees`, `WorkflowStepDefinitions` |
| `WorkflowStepInstance` | `Hr/WorkflowStepInstance.cs` | `hr.WorkflowStepInstances` | One pass through a step definition | `StepOrder` (snapshot), `Status`, `EnteredAt`, `SlaDueAt`, `CompletedAt`, `OverrideApproverEmployeeId` | FK → `WorkflowInstances`, `WorkflowStepDefinitions`, `Employees` |
| `WorkflowStepDecision` | `Hr/WorkflowStepDecision.cs` | `hr.WorkflowStepDecisions` | One human decision (append-only). Multiple rows per step under `Parallel` mode. | `ApproverEmployeeId`, `Decision`, `Comments` (≤1000), `DecidedAt` | FK → `WorkflowStepInstances`, `Employees` |
| `WorkflowDelegation` | `Hr/WorkflowDelegation.cs` | `hr.WorkflowDelegations` | "While I'm away route my approvals to X". Deliberately unscoped by role or entity type. | `DelegatorEmployeeId`, `DelegateEmployeeId`, `StartDate`, `EndDate`, `IsActive`, `Reason` | FK → `Employees` ×2 |
| `WorkflowEscalationEvent` | `Hr/WorkflowEscalationEvent.cs` | `hr.WorkflowEscalationEvents` | Append-only SLA-breach record | `EscalatedAt`, `Reason` | FK → `WorkflowStepInstances` |
| `BusinessRuleDefinition` | `Hr/BusinessRuleDefinition.cs` | `hr.BusinessRuleDefinitions` | Declarative rule: condition → actions, effective-dated + versioned | `Key`, `Name`, `Category`, `ConditionJson` (**jsonb**), `ActionsJson` (**jsonb**), `Priority`, `EffectiveFrom`, `EffectiveTo`, `IsActive`, `Version` | none |

**Enums:** `WorkflowApprovalMode` (`Sequential=1`, `Parallel=2`), `WorkflowApproverSourceType`
(`Role=1`, `SpecificUser=2`, `ManagerHierarchy=3`, `DepartmentHead=4`), `WorkflowStepConditionEffect`
(`None=0`, `Skip=1`, `AutoApprove=2`, `AutoReject=3`), `WorkflowInstanceStatus` (`Running`, `Approved`,
`Rejected`, `ReturnedForModification`, `Cancelled`), `WorkflowStepStatus` (`Pending`, `Approved`,
`Rejected`, `Skipped`, `Escalated`), `WorkflowStepDecisionType` (`Approved`, `Rejected`,
`ReturnedForModification`). All persisted **as strings** via `HasConversion<string>()`.

Relationship diagram (mechanism B — actual):

```text
WorkflowDefinition (Key, EntityType, IsActive)
   │
   └── WorkflowStepDefinition (StepOrder, ApproverSourceType, ConditionJson, ConditionEffect)
          ▲
          │ (CurrentStepDefinitionId)
WorkflowInstance (EntityType:string, EntityId:Guid — NO FK to any request table, ContextDataJson)
   │
   └── WorkflowStepInstance (Status, SlaDueAt, OverrideApproverEmployeeId)
          ├── WorkflowStepDecision   (ApproverEmployeeId, Decision, Comments)   ← append-only
          └── WorkflowEscalationEvent (EscalatedAt, Reason)                     ← append-only

WorkflowDelegation (Delegator, Delegate, StartDate..EndDate)   ← global, unrelated to any instance
BusinessRuleDefinition (Category, ConditionJson, ActionsJson)  ← unrelated to workflow instances
```

### 4.2 Mechanism C — Shared Workflow Platform (`workflow` schema)

All types live in `backend/src/Core/GreenLand.Domain/Entities/Workflow/`.

| Entity | Table | Purpose | Key fields |
| --- | --- | --- | --- |
| `WorkflowDefinition` | `workflow.PlatformWorkflowDefinitions` | Module-agnostic named process | `Code` (lower-cased, ≤100), `Name`, `SourceModule`, `EntityType`, `IsArchived` |
| `WorkflowDefinitionVersion` | `workflow.WorkflowDefinitionVersions` | **Immutable published step graph as JSON** | `VersionNumber`, `Status` (`Draft`/`Invalid`/`Published`/`Deprecated`/`Retired`), `StepsJson`, `ChangeReason`, `PublishedAt`, `PublishedBy` |
| `WorkflowInstance` | `workflow.PlatformWorkflowInstances` | One execution; pins its version | `DefinitionCode`, `SourceModule`, `SourceEntityType`, `SourceEntityId` (**string**), `BusinessKey`, `ActiveBusinessKey` (**unique index** = duplicate-trigger protection), `Status`, `CurrentStepKey`, `ContextJson`, `InitiatorId`, **`CorrelationId`**, `TerminalReason` |
| `WorkflowStepInstance` | `workflow.PlatformWorkflowStepInstances` | One entered step | `StepKey`, `StepType`, `Status`, `EnteredAt`, `ExitedAt`, `Notes` |
| `WorkflowTask` | `workflow.WorkflowTasks` | One person's work item; denormalises the source reference for the unified inbox | `StepKey`, `TaskType`, `Title`, `SourceModule/EntityType/EntityId`, `AssigneeId`, `OnBehalfOfId`, `Status`, `Priority`, `DueAt`, `Decision`, `CompletionComment`, **`DeepLink`** |
| `WorkflowTaskComment` | `workflow.WorkflowTaskComments` | Append-only task comments | |
| `WorkflowApprovalDecision` | `workflow.WorkflowApprovalDecisions` | Immutable decision record; comment mandatory for reject/return | `ActorId`, `EffectivePrincipalId`, `Decision`, `Comment`, `DecidedAt` |
| `WorkflowAuditEvent` | `workflow.WorkflowAuditEvents` | Append-only platform audit trail (not an `AuditableEntity`) | `EventType`, `StepKey`, `TaskId`, `ActorId`, `Details`, `CorrelationId`, `OccurredAt` |
| `WorkflowDelegation` | `workflow.PlatformWorkflowDelegations` | Time-boxed, optionally module-scoped delegation | |
| `WorkflowTimer` | `workflow.WorkflowTimers` | Durable SLA reminder / escalation / step delay | |
| `WorkflowNotification` / `…Delivery` / `…Preference` / `…Template` / `…TemplateVersion` | `workflow.*` | In-app + email notification channel with published, variable-whitelisted templates | |
| `WorkflowEntityType` | `workflow.WorkflowEntityTypes` | **Curated catalog** of `(module, code, displayName)` so definitions never free-type entity strings | |

Relationship diagram (mechanism C — actual):

```text
WorkflowDefinition (Code, SourceModule, EntityType)
   │
   └── WorkflowDefinitionVersion (VersionNumber, StepsJson, Status)   ← immutable when Published
          ▲ pinned by
WorkflowInstance (SourceEntityId:string, ActiveBusinessKey UNIQUE, CorrelationId, ContextJson)
   ├── WorkflowStepInstance (StepKey, StepType, Status)
   │      └── WorkflowTask (AssigneeId, OnBehalfOfId, DueAt, DeepLink)
   │             ├── WorkflowTaskComment
   │             └── WorkflowApprovalDecision (ActorId, EffectivePrincipalId)
   ├── WorkflowTimer (SlaReminder | Escalation | StepDelay)
   ├── WorkflowNotification → WorkflowNotificationDelivery (email)
   └── WorkflowAuditEvent  (append-only, carries CorrelationId)

WorkflowEntityType (module + code catalog)   ← validated against at definition-create time
```

### 4.3 Mechanism A — per-entity approval-audit entities (still live)

| Request entity | Stage enum | Audit entity | Table |
| --- | --- | --- | --- |
| `LeaveRequest` | `LeaveRequestApprovalStage` (`ManagerReview`, `HrReview`) | `LeaveRequestApproval` | `hr.LeaveRequestApprovals` |
| `AttendanceAdjustmentRequest` | `AttendanceAdjustmentStage` (`ManagerReview`, `HrReview`) | `AttendanceAdjustmentApproval` | `hr.AttendanceAdjustmentApprovals` |
| `ExpenseClaim` | `ExpenseApprovalStage` (`ManagerReview`, `FinanceReview`) | `ExpenseClaimApproval` | `hr.ExpenseClaimApprovals` |
| `PrivilegeRequest` | `PrivilegeApprovalStage` (5 stages, `CredentialReview` → `MedicalExecutiveCommittee`) | `PrivilegeApproval` | `hr.PrivilegeApprovals` |
| `RecruitmentRequisition` | `RequisitionApprovalStage` (`DepartmentManager`, `Hr`, `Finance`, `Executive`) | `RequisitionApproval` | `hr.RequisitionApprovals` |
| `PayrollRun` | `PayrollApprovalStage` (`HrApproval`, `FinanceApproval`) | `PayrollRunApproval` | `hr.PayrollRunApprovals` |
| `OvertimeRequest` | *(none — single decision)* | *(none — `ApproverId`/`ApprovalComments`/`ApprovedAt` inline)* | `hr.OvertimeRequests` |
| `ShiftSwapRequest` | *(none — single decision)* | *(none — `DecidedByEmployeeId`/`DecisionComments`/`DecidedAt` inline)* | `hr.ShiftSwapRequests` |
| `EmployeeLoan` | *(none — single decision)* | *(none — `ApprovedBy` string/`ApprovedAt` inline)* | `hr.EmployeeLoans` |

Every one of these `ApprovalDecision` values is the two-valued `ApprovalDecision` enum
(`Approved=1`, `Rejected=2`) — there is no "return for modification" in mechanism A.

---

## 5. How request types are defined

### 5.1 Request types themselves

**A new HR request type is created by writing code and shipping a migration.** There is no data-driven
request-type registry. Adding one requires, minimally:

1. A new entity class + status enum in `Entities/Hr/`.
2. An `IEntityTypeConfiguration` in `Configurations/Hr/`.
3. An EF Core migration.
4. A `DbSet` on `IApplicationDbContext` **and** `ApplicationDbContext`.
5. Commands/queries/handlers/validators/DTOs under `Features/Hr/<Area>/`.
6. Permission codes seeded in `IdentitySeeder.cs`.
7. A controller in `Controllers/Hr/`.
8. An Angular page + service + models folder, a route in `app.routes.ts`, and a nav link in
   `hr-nav.component.ts`.

Concrete evidence: `CompensationChangeRequest` — the newest and most "generic" request type in HR — still
required all eight of the above.

### 5.2 Approval chains (the part that *is* configurable)

| Question | Mechanism A (hardcoded) | Mechanism B (HR engine) | Mechanism C (platform) |
| --- | --- | --- | --- |
| Admin can create a new chain without code? | **No** | **Yes** — `POST api/v1/hr/workflow-definitions` then `POST .../{id}/steps` then `PUT .../{id}/activate` | **Yes** — create draft, edit graph, `validate`, `publish` |
| Add a step without deployment? | No | Yes, **while the definition is inactive only** (`AddStep` throws once `IsActive`) | Yes, as a **new draft version** |
| Disable a chain? | No | Yes — `PUT .../{id}/deactivate` | Yes — archive the definition / deprecate the version |
| Effective dating? | No | **No** on workflow definitions. **Yes** on `BusinessRuleDefinition` (`EffectiveFrom`/`EffectiveTo`) | No date range; versioning instead |
| Versioning? | No | **No first-class version.** Convention: deactivate and create a new definition with the same `Key` (partial unique index enforces one active per key). `BusinessRuleDefinition` has an integer `Version` bumped on `Update`. | **Yes, first-class** — `WorkflowDefinitionVersion` with `Draft/Invalid/Published/Deprecated/Retired`; running instances pin their version |
| Categories configurable? | n/a | `BusinessRuleDefinition.Category` is a free-text `varchar(150)` | `WorkflowEntityType` is a **curated catalog table**, validated server-side |
| Behaviour config-driven or code-driven? | Code | **Routing** is config-driven; **what approval DOES** is code | **Routing + notification + SLA + timers** are config-driven; **what approval DOES** is code, in the module's outcome handler |

### 5.3 Real example — mechanism B, from the test suite

`CompensationWorkflowRetrofitTests` publishes a two-step definition and proves the skip condition works:

```text
WorkflowDefinition  Key = "CompensationChangeRequest.Approval"  EntityType = "CompensationChangeRequest"
  step 1  "HR Review"       ApprovalMode=Sequential  MinApprovals=1  Source=Role("HR")
  step 2  "Finance Review"  ApprovalMode=Sequential  MinApprovals=1  Source=Role("Finance")
          ConditionEffect = Skip
          ConditionJson   = { "field": "ProposedSalary", "operator": "LessThan", "value": 5000 }
  → Activate()
```

At submission `SubmitCompensationChangeRequestCommandHandler` builds the context the condition reads
against:

```csharp
var contextData = new Dictionary<string, object?>
{
    ["ProposedSalary"]          = changeRequest.ProposedSalary,
    ["CurrentSalary"]           = changeRequest.CurrentSalary,
    ["PerformanceScore"]        = changeRequest.PerformanceScore,
    ["DepartmentBudgetAmount"]  = changeRequest.DepartmentBudgetAmount
};
```

**These four keys are hardcoded in the handler.** An admin authoring a condition on any other field of
`CompensationChangeRequest` gets a silently non-matching condition — `RuleConditionEvaluator` treats an
unknown field as "did not match" and never errors.

### 5.4 Real example — mechanism C, from `WorkflowDefinitionSeeder`

```json
{
  "start": "managerApproval",
  "steps": [
    { "key": "managerApproval", "type": "Approval",
      "name": "Direct manager approval",
      "taskTitle": "Approve leave request for {{employeeName}}",
      "assignee": { "resolver": "DirectManager", "contextKey": "employeeId" },
      "policy": "Any", "disallowSelfApproval": true,
      "slaHours": 48, "reminderAtPercent": 50, "next": "done" },
    { "key": "done", "type": "Terminal", "outcome": "Completed" }
  ]
}
```

Seeded and published as `hr-leave-approval` v1 (idempotent — created once, later revisions go through the
admin screen as new versions).

### 5.5 Discrepancy — nothing is seeded for mechanism B

`WorkflowDefinitionSeeder` seeds **platform** definitions only. There is **no seeder for
`hr.WorkflowDefinitions`**. Consequently, on a fresh database
`SubmitCompensationChangeRequestCommand` fails with `Workflow.NotConfigured` and — because the handler
runs inside `TransactionBehavior` — the whole submit rolls back. The `CompensationChangeRequest` XML doc
states this is intentional, not a bug.

---

## 6. Generic form system

**There is no generic form system in HR.** This is a direct, verified negative finding.

### 6.1 Evidence

* `frontend/his-hr/src/app/shared/` holds three files; none is a form renderer.
* `frontend/his-shared/src/lib/ui/` holds 12 presentational components: `button`, `chart`,
  `confirm-dialog`, `data-table`, `input`, `logo`, `module-icon`, `printable-document`, `skeleton`,
  `toast`. `data-table` is a **column-config-driven table**, the closest thing to metadata-driven UI in
  the workspace — it renders *lists*, never forms.
* Every HR create/edit form is a hand-written Angular Reactive Form. Example:
  `leave-requests.page.ts` (186 lines) declares its `leaveTypeId / startDate / endDate / isHalfDay /
  reason / attachmentDocumentId` controls literally.
* Field types, requiredness, min/max, regex, visibility conditions, dependencies, read-only, options,
  lookup endpoints and display order are all expressed in **TypeScript template + validator code**, per
  page. None of it is data.

### 6.2 The three metadata-driven *form-like* structures that do exist

None of them is a request form; documented here for completeness because they are the nearest analogues.

| Structure | Files | What it is | Field types supported |
| --- | --- | --- | --- |
| **Survey questions** | `Entities/Hr/Survey.cs`, `SurveyQuestion.cs`, `SurveyQuestionType.cs`, `SurveyResponse.cs`, `SurveyAnswer.cs` | A genuine small EAV: a survey has ordered questions; a response has answers keyed by `SurveyQuestionId`. | `Rating1To5`, `FreeText`, `YesNo` — **three**. No required flag, no default, no min/max, no regex, no visibility conditions, no dependencies, no options table, no lookup source, no localisation. `SurveyQuestion.DisplayOrder` is the only presentation metadata. |
| **Onboarding template tasks** | `OnboardingTemplate.cs`, `OnboardingTemplateTask.cs`, `OnboardingTaskInstance.cs` | Template of tasks matched by `JobId`/`EmployeeType`/`OrgUnitId`/`FacilityId`, **snapshotted** into instances at onboarding time. | Not a form — a checklist. `TaskName`, `OwnerRole` (free-text), `DueDaysFromStart`, `IsMandatory`, `RequiredEvidence` (free-text), `Sequence`. |
| **Letter templates** | `LetterTemplate.cs`, `GeneratedLetter.cs` | `BodyTemplate` string with token substitution → `GeneratedLetter`. | Output-only; no input form. |

The shared platform has one more: `WorkflowNotificationTemplateVersion`, which carries a **declared
variable whitelist** and substitutes only declared variables at render time. Again output-only.

### 6.3 Frontend rendering architecture (actual)

```text
app.routes.ts (172 routes, all lazy loadComponent)
     │
     ├── <feature>.page.ts        standalone component, ChangeDetectionStrategy.OnPush, signals
     │        ├── AppShellLayoutComponent + HrNavComponent   (from @greenland/his-shared)
     │        ├── inline <template> with a hand-written form and/or table
     │        └── injects <feature>.service.ts
     │
     ├── <feature>.service.ts     thin HttpClient wrapper over api/v1/hr/<resource>
     └── <feature>.models.ts      hand-maintained TypeScript mirrors of the backend DTOs
```

`my-approvals.models.ts` carries an explicit comment that the decision `value` integers *must* match
`GreenLand.Domain.Entities.Hr.WorkflowStepDecisionType`; `workflow-definitions.models.ts` repeats the
pattern for three more enums. **Frontend/backend enum agreement is maintained by hand and by comment,
not by generation.**

---

## 7. Data storage strategy

This is the section the brief flagged as critical. The answer is unambiguous.

### 7.1 Which pattern is used

**Pattern C — typed tables — for 100% of HR request payload data.**
There is **no** JSON payload column, **no** EAV/key-value table, and **no** hybrid, for request data.

Every request type has its own table with its own strongly typed, constrained columns.

```sql
-- hr.LeaveRequests  (from LeaveRequestConfiguration.cs)
Id                    uuid            PK
EmployeeId            uuid            NOT NULL  FK → hr.Employees      (Restrict)
LeaveTypeId           uuid            NOT NULL  FK → hr.LeaveTypes     (Restrict)
StartDate             date            NOT NULL
EndDate               date            NOT NULL
TotalDays             numeric(6,2)    NOT NULL
IsHalfDay             boolean         NOT NULL
Reason                varchar(1000)   NULL
AttachmentDocumentId  uuid            NULL      FK → hr.EmployeeDocuments (Restrict)
Status                varchar(20)     NOT NULL  -- enum as STRING
CurrentStage          varchar(20)     NULL      -- enum as STRING
RequiresHrApproval    boolean         NOT NULL
RejectionReason       varchar(1000)   NULL
CancelledAt           timestamptz     NULL
CancelledReason       varchar(1000)   NULL
CreatedAt/By, UpdatedAt/By, IsDeleted, RowVersion
INDEX (EmployeeId, StartDate) · INDEX (Status) · INDEX (IsDeleted) WHERE IsDeleted = false
```

```sql
-- hr.CompensationChangeRequests  (from CompensationChangeRequestConfiguration.cs)
EmployeeId              uuid           NOT NULL  FK → hr.Employees            (Restrict)
ChangeType              varchar(30)    NOT NULL  -- enum as STRING
CurrentSalary           numeric(18,2)  NOT NULL
ProposedSalary          numeric(18,2)  NOT NULL
EffectiveDate           date           NOT NULL
Justification           varchar(2000)  NULL
PerformanceScore        numeric(5,2)   NULL
DepartmentBudgetAmount  numeric(18,2)  NULL
Status                  varchar(30)    NOT NULL
RejectionReason         varchar(1000)  NULL
CancelledReason         varchar(1000)  NULL
ResultingContractId     uuid           NULL      FK → hr.EmploymentContracts  (Restrict)
INDEX (EmployeeId) · INDEX (Status) · INDEX (IsDeleted) WHERE IsDeleted = false
```

### 7.2 Type preservation

| Concept | Representation |
| --- | --- |
| Dates | `DateOnly` → `date` |
| Timestamps | `DateTimeOffset` → `timestamptz` |
| Money / hours / days | `decimal` with explicit `HasPrecision(p, s)` — e.g. `numeric(18,2)` salary, `numeric(6,2)` leave days, `numeric(5,2)` performance score |
| Booleans | `bool` → `boolean` |
| Enums | `HasConversion<string>()` with `HasMaxLength(...)` — **stored as readable strings, not ints** |
| References | Real `uuid` FK columns with `.HasOne<T>().WithMany().HasForeignKey(...).OnDelete(DeleteBehavior.Restrict)` |
| Free text | `varchar(n)` with an explicit max length on every nullable text column |

Referential integrity for request payload data is therefore **complete and database-enforced**. There is
no dynamic value to coerce, so no coercion bugs are possible in the payload.

### 7.3 Where JSON *is* used (four places, all orchestration metadata — never request payload)

| Column | Type | Contents | Queryable? |
| --- | --- | --- | --- |
| `hr.WorkflowStepDefinitions.ConditionJson` | `jsonb` | A `RuleConditionEvaluator` condition tree | **Not queried by SQL.** Loaded into memory and evaluated in C#. No GIN index. |
| `hr.WorkflowInstances.ContextDataJson` | `jsonb` | The 4-key snapshot the submitting handler passed to `StartAsync` | **Not queried by SQL.** `WorkflowRuntimeService.DeserializeContext` parses it in memory. No GIN index. |
| `hr.BusinessRuleDefinitions.ConditionJson` / `ActionsJson` | `jsonb` | Rule condition tree; `[{ "actionType": "...", "value": "..." }]` | **Not queried by SQL.** Candidate rules are pre-filtered by `Category`/`IsActive`/date columns, then evaluated in memory. |
| `workflow.WorkflowDefinitionVersions.StepsJson`, `workflow.PlatformWorkflowInstances.ContextJson` | `text` | The step graph; a small string→string orchestration context | Never queried by SQL. |

The platform's `ContextJson` is deliberately minimal — `StartLeaveApprovalWorkflowHandler` writes exactly
three keys (`employeeId`, `employeeName`, `leaveRequestId`), and the entity XML doc says it carries
"a small, typed orchestration context — never a copy of the source domain record".

### 7.4 Backend validation of stored values

* Request payload: validated three times — FluentValidation on the command, explicit `Result.Failure`
  guards in the handler, and `throw`-on-invariant inside the entity's `Create`/transition methods.
* JSON columns: **not schema-validated.** `RuleConditionEvaluator.Evaluate` catches `JsonException` and
  returns `false`; `WorkflowRuntimeService.DeserializeContext` catches `JsonException` and returns an
  empty dictionary. A malformed condition therefore *silently never fires*. `WorkflowGraphParser` +
  `WorkflowGraphValidator` are the exception: the platform validates its `StepsJson` at publish time
  (references, per-type completeness, reachability, automatic-cycle detection).

---

## 8. Generic vs strongly typed requests

Legend: **Envelope** = shares a generic request/instance record; **Dyn. form** = form generated from
stored metadata; **Dyn. payload** = payload stored generically; **Typed entity** = has its own table;
**Custom validator/handler/finalizer** = hand-written per type.

| Request type | Generic envelope | Dynamic form | Dynamic payload | Typed domain entity | Custom validator | Custom handler | Custom finalizer |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Leave** (`LeaveRequest`) | Partial — `workflow.PlatformWorkflowInstances` (mechanism C) | No | No | **Yes** `hr.LeaveRequests` | Yes | Yes | Yes — ledger + attendance recalc |
| **Overtime** (`OvertimeRequest`) | No | No | No | **Yes** `hr.OvertimeRequests` | Yes | Yes | Yes — `ValidateAgainstAttendance` |
| **Shift swap** (`ShiftSwapRequest`) | No | No | No | **Yes** `hr.ShiftSwapRequests` | Yes | Yes | Yes — roster entry reassignment |
| **Attendance correction** (`AttendanceAdjustmentRequest`) | No | No | No | **Yes** `hr.AttendanceAdjustmentRequests` | Yes | Yes | Yes — attendance recalculation |
| **Compensation change** (`CompensationChangeRequest`) | **Yes** — `hr.WorkflowInstances` (mechanism B) | No | No | **Yes** `hr.CompensationChangeRequests` | Yes | Yes | Yes — new `EmploymentContract` revision |
| **Expense claim** (`ExpenseClaim` + `ExpenseClaimLine`) | No | No | No | **Yes** `hr.ExpenseClaims` | Yes | Yes | Yes — reimbursement status |
| **Clinical privilege** (`PrivilegeRequest`) | No | No | No | **Yes** `hr.PrivilegeRequests` | Yes | Yes | Yes — privilege grant + `PrivilegeHistory` |
| **Recruitment requisition** (`RecruitmentRequisition`) | No | No | No | **Yes** `hr.RecruitmentRequisitions` | Yes | Yes | Yes — publish to ATS pipeline |
| **Loan / advance** (`EmployeeLoan`) | No | No | No | **Yes** `hr.EmployeeLoans` | Yes | Yes | Yes — disbursement + repayment schedule |
| **Payroll run approval** (`PayrollRun`) | No | No | No | **Yes** `hr.PayrollRuns` | Yes | Yes | Yes — finalise/lock/post |
| **HR ticket** (`HrTicket`) | No | No | No | **Yes** `hr.HrTickets` | Yes | Yes | Resolution/closure only |
| **Transfer** (`TransferEmployeeCommand`) | **No request entity at all** | No | No | Effect-only: `EmploymentAssignment` ledger row | Yes | Yes | Immediate — no approval |
| **Promotion** (`PromoteEmployeeCommand`) | **No request entity at all** | No | No | Effect-only: `EmploymentAssignment` + contract | Yes | Yes | Immediate — no approval |
| **Training enrolment** (`TrainingEnrollment`) | No | No | No | **Yes** `hr.TrainingEnrollments` | Yes | Yes | Status transitions |
| **Certificate / letter request** | **Not a request** — `GenerateLetterCommand` produces a `GeneratedLetter` directly | No | No | **Yes** `hr.GeneratedLetters` | Yes | Yes | n/a |
| **Bank account change** | **Not found** — no entity, no command, no screen | — | — | — | — | — | — |
| **Resignation** | Modelled as `OffboardingCase`, not as a submit-and-approve request | No | No | **Yes** `hr.OffboardingCases` | Yes | Yes | Yes — clearances + final settlement |

**Summary: 0 of 17 are generic in payload or form. 2 of 17 use a generic approval envelope, each a
different one.** Transfer and promotion — the two the brief names as archetypal complex requests — have
**no request entity at all**; they are privileged immediate commands.

---

## 9. Request lifecycle

There is no single state machine. Each typed entity owns its own.

### 9.1 Actual status enums

| Entity | Statuses | Stage sub-state |
| --- | --- | --- |
| `LeaveRequest` | `Draft=1`, `Pending=2`, `Approved=3`, `Rejected=4`, `Cancelled=5` | `CurrentStage` ∈ {`ManagerReview`, `HrReview`, null} |
| `AttendanceAdjustmentRequest` | `Pending=1`, `Applied=2`, `Rejected=3` | `CurrentStage` ∈ {`ManagerReview`, `HrReview`, null} |
| `OvertimeRequest` | `Pending=1`, `Approved=2`, `Rejected=3`, `Validated=4` | none |
| `ShiftSwapRequest` | `Pending=1`, `Approved=2`, `Rejected=3`, `Cancelled=4` | none |
| `CompensationChangeRequest` | `Draft`, `Pending`, `Approved`, `Rejected`, `Cancelled`, **`ReturnedForModification`** | none — the workflow instance owns the position |
| `ExpenseClaim` | `Draft`, `Pending`, `Approved`, `Rejected`, `Cancelled` | `CurrentStage` ∈ {`ManagerReview`, `FinanceReview`} + separate `ReimbursementStatus` |
| `PrivilegeRequest` | `Draft=1`, `PendingApproval=2`, `Approved=3`, `Rejected=4`, `Withdrawn=5` | `CurrentApprovalStage`, 5 values |
| `RecruitmentRequisition` | `Draft=1`, `PendingApproval=2`, `Approved=3`, `Rejected=4`, `Published=5`, `OnHold=6`, `Closed=7`, `Cancelled=8` | `RequisitionApprovalStage`, 4 values |
| `EmployeeLoan` | `PendingApproval`, `Approved`, `Active`, `Completed`, `Rejected`, `Cancelled` | none |
| `PayrollRun` | 13 statuses, `Draft` → … → `Posted` / `Reversed` | `PayrollApprovalStage`, 2 values |
| `HrTicket` | `Open`, `Assigned`, `InProgress`, `Escalated`, `Resolved`, `Closed` | none |
| **`hr.WorkflowInstance`** (B) | `Running=1`, `Approved=2`, `Rejected=3`, `ReturnedForModification=4`, `Cancelled=5` | `CurrentStepDefinitionId` |
| **`workflow.WorkflowInstance`** (C) | `Running=1`, `Waiting=2`, `Completed=3`, `Rejected=4`, `Cancelled=5`, `Failed=6` | `CurrentStepKey` |

There is **no `PendingExternalApproval` status anywhere**, and no `Returned` / `Withdrawn` outside the two
entities listed above.

### 9.2 Lifecycle rules, by question

| Question | Answer (verified) |
| --- | --- |
| Who can create drafts? | Anyone holding `hr:<area>:write`; ESS users hold `hr:ess:access` and go through the `Ess*` facade. **`Draft` is modelled but rarely reachable**: `CreateLeaveRequestCommandHandler` calls `SubmitForApproval` in the same call, so a leave request is never persisted as `Draft`. `CompensationChangeRequest` and `PrivilegeRequest` *do* persist a real `Draft`. |
| Who can submit? | The `Submit*` command's permission holder. ESS resolves the submitter's own employee via `ICurrentEmployeeResolver`. |
| Can a submitted request be edited? | **No, except `CompensationChangeRequest`**, whose `Revise(...)` works only from `Draft` or `ReturnedForModification` and resets the status to `Draft` (a fresh workflow instance starts on resubmission). |
| Can users withdraw? | Leave: `Cancel` from `Draft`/`Pending`, or from `Approved` while `today < StartDate`. Shift swap: `Cancel` from `Pending`. Privilege: `Withdraw`. Compensation: `Cancel` from `Draft`/`Pending`/`ReturnedForModification`. Overtime and attendance adjustment: **no cancel path**. |
| Can HR cancel them? | Same commands, gated on the HR write permission — no separate administrative cancel. |
| What happens after approval? | Hand-written finalisation inside the approving command handler — see §13. |
| What happens after rejection? | Terminal. `RejectionReason` recorded; the leave reservation is **not** reversed by `RejectLeaveRequestCommandHandler` (see §27, risk R-9). |
| Is finalisation automatic? | For A and B: yes, inline in the same transaction. For C: yes, but **out of band and best-effort** — a MediatR notification handler that logs and continues on failure. |

### 9.3 State diagrams

Leave request (mechanism A shape, which is also what mechanism C drives):

```mermaid
stateDiagram-v2
    [*] --> Draft: LeaveRequest.Create
    Draft --> Pending: SubmitForApproval(totalDays, requiresHrApproval)
    note right of Draft
      CreateLeaveRequestCommandHandler calls
      SubmitForApproval in the SAME call, so
      Draft is normally never persisted.
    end note

    state Pending {
        [*] --> ManagerReview
        ManagerReview --> HrReview: AdvanceApproval() when RequiresHrApproval
        ManagerReview --> [*]: AdvanceApproval() when !RequiresHrApproval
        HrReview --> [*]: AdvanceApproval()
    }

    Pending --> Approved: chain cleared
    Pending --> Rejected: Reject(reason)
    Draft --> Cancelled: Cancel
    Pending --> Cancelled: Cancel
    Approved --> Cancelled: Cancel while today < StartDate
    Approved --> [*]
    Rejected --> [*]
    Cancelled --> [*]
```

Compensation change request (mechanism B — the only "generic" one):

```mermaid
stateDiagram-v2
    [*] --> Draft: CreateCompensationChangeRequestCommand
    Draft --> Pending: SubmitForApproval + IWorkflowRuntime.StartAsync("CompensationChangeRequest.Approval")
    Pending --> Approved: DecideAsync ⇒ Approved (all steps cleared)
    Pending --> Rejected: DecideAsync ⇒ Rejected (human, or a step AutoReject condition)
    Pending --> ReturnedForModification: DecideAsync ⇒ ReturnedForModification
    ReturnedForModification --> Draft: Revise(...)
    Draft --> Cancelled: Cancel
    Pending --> Cancelled: Cancel (also cancels the running WorkflowInstance)
    ReturnedForModification --> Cancelled: Cancel
    Approved --> [*]: EmploymentContract revision created + activated
    Rejected --> [*]
    Cancelled --> [*]
```

---

## 10. Request creation flow

Traced end to end for a real leave request submitted from Employee Self-Service. Every name below is a
real file/class/route.

```text
 1. User opens  /ess  → ESS tab "Leave"
      frontend/his-hr/src/app/ess/ess.page.ts          (1844 lines, 17 tabs)
      frontend/his-hr/src/app/ess/ess.models.ts        → CreateMyLeaveRequestBody
      frontend/his-hr/src/app/ess/ess.service.ts

 2. Lookup data loaded (NOT a form definition — two fixed lookups)
      GET api/v1/hr/ess/lookups/leave-types    → EssListLeaveTypesQuery
      GET api/v1/hr/ess/leave-balances         → EssListMyLeaveBalanceQuery

 3. User fills a HAND-WRITTEN reactive form
      controls: leaveTypeId, startDate, endDate, isHalfDay, reason, attachmentDocumentId

 4. Payload constructed  (typed TS interface CreateMyLeaveRequestBody)

 5. API call
      POST api/v1/hr/ess/leave-requests
      GreenLand.API/Controllers/Hr/EssController.cs:228

 6. Command created
      EssCreateMyLeaveRequestCommand(LeaveTypeId, StartDate, EndDate, IsHalfDay, Reason, AttachmentDocumentId)
      : ICommand<Result<Guid>>, IRequirePermission { PermissionCode => "hr:ess:access" }

 7. MediatR pipeline (registration order in Application/DependencyInjection.cs)
      LoggingBehavior → ExceptionHandlingBehavior → PerformanceBehavior
      → AuthorizationBehavior   (checks IRequirePermission against the JWT claims)
      → ValidationBehavior      (EssCreateMyLeaveRequestCommandValidator — FluentValidation)
      → TransactionBehavior     (IBaseCommand and not ISkipTransaction ⇒ opens a DB transaction)
      → AuditLoggingBehavior    (only if the command implements IAuditableAction)

 8. EssCreateMyLeaveRequestCommandHandler
      ICurrentEmployeeResolver.ResolveCurrentEmployeeAsync()   → the caller's Employee row
      then DIRECTLY new CreateLeaveRequestCommandHandler(unitOfWork, dbContext).Handle(...)
      (a `new`, not ISender — deliberate: it bypasses the hr:leave-requests:write permission check)

 9. CreateLeaveRequestCommandHandler  — ALL business validation is hand-written here
      · date-range + half-day guards
      · Employee / LeaveType / EmployeeDocument existence
      · Position → FacilityId, JobGrade → Level
      · LeavePolicyMatcher.MatchAsync(leaveTypeId, facilityId, employeeType, gender, jobGradeLevel)
      · policy.RequiresProbationComplete   → ProbationRecords check
      · policy.MinServiceMonths            → tenure check
      · LeaveWorkingDaysCalculator.CountWorkingDaysAsync(...)   → TotalDays
      · policy.MinRequestDays / MaxRequestDays / RequiresAttachmentAboveDays
      · leaveType.IsPaid ⇒ LeaveLedgerPoster.GetOrCreateBalanceAsync + projected-remaining check
                            against policy.AllowNegativeBalance / MaxNegativeBalanceDays

10. Entity created and immediately submitted
      LeaveRequest.Create(...)                         → Status = Draft
      leaveRequest.SubmitForApproval(totalDays, policy.RequiresHrApproval)
          → AddDomainEvent(LeaveRequestSubmittedDomainEvent(Id, EmployeeId))
          → Status = Pending, CurrentStage = ManagerReview
          → TotalDays and RequiresHrApproval SNAPSHOTTED

11. Persisted
      repository.AddAsync(leaveRequest)
      LeaveLedgerPoster.PostAsync(..., LeaveLedgerEntryType.Reservation, totalDays, ...)
      unitOfWork.SaveChangesAsync()

12. Domain events dispatched
      Persistence/Interceptors/DispatchDomainEventsInterceptor
        → MediatR Publish(DomainEventNotification<LeaveRequestSubmittedDomainEvent>)
        → StartLeaveApprovalWorkflowHandler   (Features/Workflow/Integration/HrLeave)
             · currentUser.UserId must exist, else return
             · find PlatformWorkflowDefinition Code = "hr-leave-approval", not archived
             · find its Published WorkflowDefinitionVersion
             · pre-flight: employee.CurrentManagerId exists AND that manager has an AppUserId
             · idempotency: ActiveBusinessKey = "hr-leave-approval|hr|<id>|<id>" already present?
             · WorkflowGraphParser.TryParse(publishedVersion.StepsJson)
             · contextJson = { employeeId, employeeName, leaveRequestId }
             · WorkflowInstance.Create(...)  → CorrelationId = Guid.CreateVersion7()
             · WorkflowAuditEvent.Create(..., WorkflowStarted, ...)
             · WorkflowEngine.RunAsync(instance, graph, graph.Start)
                   → WorkflowStepInstance(Approval) + WorkflowTask(assignee = manager's AppUser)
                     + WorkflowNotification (+ email delivery if preferences allow)
                     + WorkflowTimer (SLA reminder at 50% of 48h, escalation at due)
             · dbContext.SaveChangesAsync()
        → any failure here LOGS AND RETURNS — leave submission is never blocked

13. NO outbox row is written.  (See section 23 — HR does not use IIntegrationEventPublisher.)

14. Response
      201 Created  { id: <leaveRequestId> }
```

**There is no step in this flow where a request-type record, a form definition, a field-definition list,
or a dynamic payload is read or written.** Steps 2 and 3 are the ones the brief expected to be
metadata-driven; they are two fixed lookups and a hand-written form.

---

## 11. Validation architecture

### 11.1 The five layers that actually exist

| Layer | Where | Nature | Example |
| --- | --- | --- | --- |
| **1. Frontend** | Angular Reactive Forms per page | `Validators.required`, `Validators.min`, hand-written cross-field checks | `workflow-definition-detail.page.ts`: `stepOrder: [1, [Validators.required, Validators.min(1)]]` |
| **2. FluentValidation** | `<Command>Validator : AbstractValidator<TCommand>`, run by `ValidationBehavior` | Shape-only: `NotEmpty`, `MaximumLength`, `GreaterThanOrEqualTo`, simple `Must(...)` | `EssCreateMyLeaveRequestCommandValidator` |
| **3. Application/business** | Inline in the command handler, returning `Result.Failure(Error...)` | The real rules — DB lookups, policy matching, balance math, payroll-lock checks | `CreateLeaveRequestCommandHandler` (≈14 distinct rules); `ApproveLeaveRequestCommandHandler.IsPayrollPeriodLockedAsync` |
| **4. Domain invariants** | Entity `Create` / transition methods — `throw ArgumentException` / `InvalidOperationException` | Last-resort guards that also protect non-handler callers | `LeaveRequest.SubmitForApproval` throws if not `Draft`; `WorkflowStepDefinition.Create` validates approver-source completeness |
| **5. Database constraints** | EF fluent config → PostgreSQL | `NOT NULL`, `varchar(n)`, `numeric(p,s)`, FKs with `DeleteBehavior.Restrict`, unique + filtered indexes | `hr.WorkflowDefinitions` unique index on `Key` filtered `WHERE "IsActive" = true AND "IsDeleted" = false` |

`ValidationBehavior` returns **only the first error** (`ResultFactory.CreateFailure<TResponse>(errors[0])`)
even though it collects them all.

### 11.2 Answers to the brief's questions

| Question | Answer |
| --- | --- |
| Can each request type register a custom validator? | Yes, but by **convention and DI assembly scanning** (`AddValidatorsFromAssembly`), keyed on the *command* type — not on a request type. There is no validator registry keyed by request-type code. |
| Are validation rules stored in configuration? | **Almost never.** Two exceptions, both narrow: (a) `LeavePolicy` columns (`MinRequestDays`, `MaxRequestDays`, `RequiresAttachmentAboveDays`, `RequiresProbationComplete`, `MinServiceMonths`, `AllowNegativeBalance`, `MaxNegativeBalanceDays`, `RequiresHrApproval`) — **typed columns, not a rule DSL**, consumed by hardcoded `if` statements in `CreateLeaveRequestCommandHandler`; (b) `BusinessRuleDefinition` — a genuine stored rule, but only its `RequireCredentialType` action is consumed anywhere. |
| Are business validations implemented through generic expressions? | **No.** `RuleConditionEvaluator` is used only for *workflow step routing* (skip / auto-approve / auto-reject) and for *business-rule firing*. It never gates a request submission. |
| Does validation access HR services / repositories? | Yes, extensively, at layer 3 — `IUnitOfWork.Repository<T>()`, `IApplicationDbContext`, plus domain services `LeavePolicyMatcher`, `LeaveWorkingDaysCalculator`, `LeaveLedgerPoster`, `AttendanceRecalculationRunner`. |
| Is validation strongly typed? | Yes at layers 1–5. The only weakly typed surface is the JSON condition tree, where an unknown field name is silently "no match". |
| Are generic rules used to implement complex business behaviour? | **No — and this is a deliberate strength.** The engines route; they never compute leave days, balances, overtime hours or salary. |

### 11.3 The condition language (`RuleConditionEvaluator`)

One evaluator, shared by mechanism B's step conditions and the business-rule engine
(`backend/src/Core/GreenLand.Application/Common/Services/RuleConditionEvaluator.cs`).

```jsonc
// group node
{ "op": "AND" | "OR", "conditions": [ /* nested nodes */ ] }
// leaf node
{ "field": "<context key>", "operator": "<op>", "value": <scalar or array> }
```

Operators: `Equals`, `NotEquals`, `Contains` (case-insensitive substring), `In` (array membership),
`GreaterThan`, `GreaterThanOrEqual`, `LessThan`, `LessThanOrEqual`.

Documented behaviours that matter:

* Malformed JSON ⇒ `false` (never throws) — "a bad admin edit can't crash a running workflow".
* An unknown `field` ⇒ `TryGetValue` misses ⇒ `actual == null` ⇒ almost always `false`.
* An **empty AND group is vacuously true** — the frontend exploits this as
  `ALWAYS_TRUE_CONDITION_JSON = {"op":"AND","conditions":[]}` for "always applies".
* Unknown operator ⇒ `false`.
* No date, null-check, `Between`, or `Exists` operator. No arithmetic. No function calls.

The platform (mechanism C) has a **separate, simpler** condition model:
`WorkflowConditionSpec(Left, Op, Right)` with ops `Eq, Ne, Gt, Ge, Lt, Le`, no nesting, evaluated inside
`WorkflowEngine`. **Two condition languages exist in the codebase.**

The Angular editor
(`frontend/his-hr/src/app/shared/rule-condition.util.ts`) exposes **only a single leaf** — its own comment
says "a nested `{ op, conditions }` group … this v1 UI deliberately does not expose". Nested groups are
therefore reachable only by direct API/DB writes, and `parseConditionJson` silently returns an empty form
when it meets one, so **opening such a rule in the UI and saving it would flatten it**.

---

## 12. Request handler / processor architecture

### 12.1 What dispatch actually looks like

There is **no** `IHrRequestHandler`, no handler registry, no strategy resolver, no factory, no
`HandlerKey`, and no reflection-based dispatch in HR. Verified by grep.

Dispatch is **MediatR's compile-time generic dispatch on the command type**:

```csharp
public sealed class ApproveLeaveRequestCommandHandler
    : IRequestHandler<ApproveLeaveRequestCommand, Result> { ... }
```

`ISender.Send(command)` resolves the single handler registered for that closed generic. The mapping
"`RequestType = LEAVE` ⇒ run leave logic" does not exist because **the route and the command type
already are the request type**: `PUT api/v1/hr/leave-requests/{id}/approve` → `ApproveLeaveRequestCommand`
→ `ApproveLeaveRequestCommandHandler`.

### 12.2 The two seams that *do* resemble a handler registry

**(a) Mechanism B — string-keyed workflow lookup.**

```csharp
// SubmitCompensationChangeRequestCommandHandler
public const string WorkflowKey = "CompensationChangeRequest.Approval";
await workflowRuntime.StartAsync(WorkflowKey, "CompensationChangeRequest", changeRequest.Id, ...);
```

`WorkflowRuntimeService.StartAsync` looks the definition up by `Key` and `IsActive`. Both the workflow key
and the entity-type string are **string literals in the handler**. `WorkflowInstance.EntityType`
is a `varchar(100)` with no catalog and no FK. The reverse direction — instance → module logic —
**does not exist**: `IWorkflowRuntime.DecideAsync` returns a `WorkflowDecisionOutcome` enum and the
*calling* module handler interprets it. There is no dispatcher that maps `EntityType` back to code.

**(b) Mechanism C — MediatR notification handlers as the registry.**

```csharp
// Features/Workflow/Integration/HrLeave/ApplyLeaveWorkflowOutcomeHandler.cs
: INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
  INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    if (domainEvent.DefinitionCode != HrLeaveWorkflowCodes.DefinitionCode) return;   // the "handler key"
```

Every terminal platform event is broadcast to **every** integration handler, and each one filters on its
own `DefinitionCode` constant. Four such handler pairs exist today:

| Integration folder | Definition code constant | Start handler | Outcome handler |
| --- | --- | --- | --- |
| `Integration/HrLeave` | `hr-leave-approval` | `StartLeaveApprovalWorkflowHandler` | `ApplyLeaveWorkflowOutcomeHandler` |
| `Integration/InventoryAdjustment` | `inventory-adjustment-approval` | `StartInventoryAdjustmentWorkflowHandler` | `ApplyInventoryAdjustmentOutcomeHandler` |
| `Integration/PurchaseRequisition` | `inventory-purchase-requisition-approval` | `StartPurchaseRequisitionWorkflowHandler` | `ApplyPurchaseRequisitionOutcomeHandler` |
| `Integration/PurchaseOrder` | `inventory-purchase-order-approval` | `StartPurchaseOrderWorkflowHandler` | `ApplyPurchaseOrderOutcomeHandler` |

This is a **linear-scan, string-compare pseudo-registry**: every registered handler is invoked per terminal
event and matches on a hand-maintained constant. It is the closest thing in the codebase to the
"HandlerKey → handler" pattern the brief asked about.

### 12.3 The eligibility resolver (mechanism B) — a real strategy switch

`WorkflowRuntimeService.ResolveSourceApproversAsync` is a `switch` on `WorkflowApproverSourceType`:

| Source | Resolution |
| --- | --- |
| `SpecificUser` | `[stepDefinition.ApproverUserId]` |
| `Role` | `AppUsers.Where(u => u.Roles.Any(r => r.Name == ApproverRoleCode))` → join to `Employees` on `UserId` |
| `ManagerHierarchy` | Walk `Employee.CurrentManagerId` `ManagerHierarchyLevel` times |
| `DepartmentHead` | Requester → `CurrentPositionId` → `Position.OrgUnitId` → the position in that org unit with `ReportingPositionId == null` → its occupant. The code comments this as an honest best-effort because `OrgUnit` has **no head field**. |

Then `ResolveApproverPoolAsync` removes the requester unconditionally (maker–checker, spec §178), and
`IsEligibleApproverAsync` unions in anyone covering an approver via an active `WorkflowDelegation`.

The platform's equivalent is `WorkflowEngine.ResolveUsersAsync`, a `switch` on
`WorkflowResolverTypes`: `SpecificUser`, `Role`, `Initiator`, `ContextUser`, `DirectManager`.
**Two resolver vocabularies exist, with different member sets** (`DepartmentHead` only in B;
`Initiator`/`ContextUser` only in C).

---

## 13. Finalization / business effects

Finalisation is **hand-written inside the command handler that records the final approval**. There is no
finalizer interface, no finalizer registry, and no post-approval hook.

### 13.1 Implemented cases

**Leave — `ApproveLeaveRequestCommandHandler`**

```text
Approve (stage advance)
  ├─ guard: status Pending && CurrentStage != null
  ├─ guard: approver exists; approver != requester (maker–checker)
  ├─ guard (only when the transition REACHES Approved):
  │     IsPayrollPeriodLockedAsync → any PayrollRun Locked|Posted for the employee's facility
  │     (or company-wide) overlapping the leave dates ⇒ Conflict "LeaveRequest.PayrollPeriodLocked"
  ├─ leaveRequest.AdvanceApproval()                     (may stay Pending: Manager → HR)
  ├─ LeaveRequestApproval.Create(stage, approver, Approved, comments, now)     audit row
  └─ if now Approved:
        ├─ leaveType.IsPaid && TotalDays > 0
        │     └─ LeaveLedgerPoster.GetOrCreateBalanceAsync
        │        LeaveLedgerPoster.PostAsync(Consumption, TotalDays, StartDate, "LeaveRequest", id)
        ├─ SaveChangesAsync()          (MUST persist before recalculation reads it back)
        ├─ for each date StartDate..EndDate:
        │     AttendanceRecalculationRunner.RecalculateAsync(employee, date, now)
        └─ INotificationService.NotifyAsync(employee, LeaveApproved, …, sendEmail: true)
```

**Compensation change — `ApproveCompensationChangeRequestCommandHandler`**

```text
├─ guard: status == Pending; approver exists
├─ find the running hr.WorkflowInstance for ("CompensationChangeRequest", id)
├─ IWorkflowRuntime.DecideAsync(instance, approver, Approved, comments)
└─ switch on WorkflowDecisionOutcome:
     StillPending             → nothing
     Approved                 → MarkApproved()
                                CreateResultingContractAsync:
                                  · load the employee's Active EmploymentContract
                                  · new number "<old>-R<version+1>" (collision-suffixed with the request id)
                                  · EmploymentContract.Create(... BaseSalary = ProposedSalary ..., version+1,
                                    supersedes old, ContractRevisionType.Amendment)
                                  · newContract.Activate();  oldContract.MarkSuperseded()
                                  · changeRequest.LinkResultingContract(newContract.Id)
     Rejected                 → MarkRejected(comments)
     ReturnedForModification  → MarkReturnedForModification(comments)
```

Note the handler explicitly handles `Rejected` off an *Approve* action, because a later step's
`AutoReject` condition can fire during `AdvanceAsync`.

**Leave via the platform — `ApplyLeaveWorkflowOutcomeHandler`**

```text
on WorkflowInstanceCompleted / WorkflowInstanceRejected
  ├─ if DefinitionCode != "hr-leave-approval" → return
  ├─ parse SourceEntityId as Guid; load LeaveRequest
  ├─ if Status != Pending → log "stale", return          (the workflow never forces a domain state)
  ├─ resolve approver EMPLOYEE:
  │     latest WorkflowApprovalDecision.ActorId → Employees.AppUserId
  │     fallback → the requester's CurrentManagerId
  │     none → log warning, return
  └─ try {  new ApproveLeaveRequestCommandHandler(...).Handle(...)     direct `new`, NOT ISender, so the
            (or RejectLeaveRequestCommandHandler)                      deciding manager does not need
            if failure → LogWarning                                    hr:leave-requests:write
     } catch { LogError "reconcile … manually" }         (never rolls back the recorded decision)
```

**Other implemented finalisations (same inline pattern):**

| Request | Final effect | Where |
| --- | --- | --- |
| Attendance adjustment | Applies the corrected punches, then `AttendanceRecalculationRunner` | `Features/Hr/AttendanceAdjustments/Commands/...` |
| Overtime | `ValidateAgainstAttendance(actualMinutes)` → `Validated`; feeds payroll | `OvertimeRequest.cs` + `Features/Hr/Overtime` |
| Shift swap | Roster entries reassigned between requester and target | `Features/Hr/ShiftMarketplace` |
| Privilege request | Grants the privilege + writes `PrivilegeHistory` | `ApprovePrivilegeRequestStageCommandHandler` |
| Recruitment requisition | Final stage → `Approved`, then `Published` opens the ATS pipeline | `ApproveRequisitionStageCommandHandler` / `PublishRequisitionCommandHandler` |
| Expense claim | `Approved` → `MarkExpenseClaimReimbursed` sets `ReimbursementStatus` | `Features/Hr/ExpenseClaims` |
| Payroll run | `Finalized` → `Locked` → `BankPaymentGenerated` → `Posted` (journal entries) | `Features/Hr/PayrollRuns`, `PayrollAccounting` |
| Loan | `Approve` → `Disburse` → `Active` with repayment balance | `EmployeeLoan.cs` |
| Offboarding | Clearances + `FinalSettlementCalculator` | `Features/Hr/Offboarding` |

**Transfer / promotion — no approval at all.** `TransferEmployeeCommand` and `PromoteEmployeeCommand`
close the current `EmploymentAssignment`, open a new one tagged with an `AssignmentChangeType`, update
`Employee.CurrentPositionId`, and raise `EmployeeTransferredDomainEvent` /
`EmployeePositionChangedDomainEvent` — **immediately**, gated only by a permission check.

### 13.2 Does the generic layer manipulate domain tables?

**No — verified.** `WorkflowRuntimeService` touches only `WorkflowDefinitions`, `WorkflowStepDefinitions`,
`WorkflowInstances`, `WorkflowStepInstances`, `WorkflowStepDecisions`, `WorkflowDelegations`,
`WorkflowEscalationEvents`, plus **read-only** access to `Employees`, `Positions`, `AppUsers` for approver
resolution. `WorkflowEngine`'s class doc states "The engine never touches module business data
(SWF-GOV-003)" and the code bears that out.

### 13.3 The gap — the generic decide endpoint performs no finalisation

```csharp
// Features/Hr/Workflows/Runtime/Commands/DecideWorkflowStep/DecideWorkflowStepCommandHandler.cs
var result = await workflowRuntime.DecideAsync(request.WorkflowInstanceId, employee.Id, request.Decision, request.Comments, ct);
if (result.IsSuccess) await unitOfWork.SaveChangesAsync(ct);
return result;
```

`PUT api/v1/hr/workflows/instances/{id}/decide` advances the workflow **and stops there**. Nothing maps
`WorkflowInstance.EntityType` back to a module finaliser. The "My Approvals" page renders a **"Decide
Here"** button on every pending row unconditionally — including `CompensationChangeRequest`, for which it
also renders a separate "View / decide there" link:

```ts
// my-approvals.page.ts
const ENTITY_DETAIL_ROUTES: Record<string, string> = { CompensationChangeRequest: '/compensation-requests' };
...
} @else {
  <gl-button variant="ghost" (pressed)="startDecision(a)">Decide Here</gl-button>   // not gated on detailRoute()
}
```

Deciding the final step through "Decide Here" therefore sets `hr.WorkflowInstances.Status = Approved`
while `hr.CompensationChangeRequests.Status` stays `Pending`, and **no `EmploymentContract` revision is
created**. The request is then permanently stuck: `ApproveCompensationChangeRequestCommandHandler`
requires a *running* instance and will fail with `Workflow.NotRunning`. See section 27, risk **R-1**.

---

## 14. Domain model impact

The generic layer **wraps** the domain models; it does not replace them. This is the architecture's
clearest structural strength.

| Domain | Real domain models present today | Wrapped or replaced? |
| --- | --- | --- |
| **Leave** | `LeaveType`, `LeavePolicy` (eligibility/limits/accrual columns), `LeaveBalance`, `LeaveLedgerEntry` (append-only: `Reservation`/`Consumption`/…), `LeaveRequest`, `LeaveRequestApproval`, `AbsenceRecord`, `PublicHoliday`, `LeaveWorkingDaysCalculator`, `LeavePolicyMatcher`, `LeaveLedgerPoster` | **Wrapped.** The platform routes a task; every day-count, balance and ledger movement is HR's. |
| **Attendance** | `RawAttendanceTransaction`, `AttendanceRecord`, `AttendanceCalculator` (domain service), `AttendanceRecalculationRunner`, `AttendanceAdjustmentRequest`, `BiometricDevice` | **Wrapped** (in fact untouched — attendance corrections still use mechanism A only). |
| **Rostering** | `RosterPeriod`, `RosterEntry`, `RosterRequirement`, `RosterConflict`, `RosterConflictDetector`, `ShiftSwapRequest`, `EmployeeShiftAssignment`, `StaffingStandard` | **Wrapped** (untouched by both engines). |
| **Transfer / assignment** | `EmploymentAssignment` (effective-dated ledger, `EffectiveFrom`/`EffectiveTo`, `AssignmentChangeType` with 9 values) | **Neither** — there is no transfer *request*, so nothing wraps it. |
| **Compensation** | `SalaryBand`, `SalaryStep`, `EmploymentContract` (versioned + `SupersedesContractId` + `ContractRevisionType`), `CompensationChangeRequest` | **Wrapped** — mechanism B routes; the handler creates the contract revision. |
| **Payroll** | `PayrollComponent` (formula/calculation method), `PayrollRun` (13 statuses), `PayrollCalculationRunner`, `Payslip`, `PayslipLine`, `PayrollJournalEntry`, `PayrollBankBatch`, `PayrollAccountMapping` | **Wrapped** (untouched — payroll approval is still mechanism A). |
| **Credentialing** | `Credential`, `CredentialVerification` (PSV), `ClinicalPrivilege`, `PrivilegeRequest`, `PrivilegeHistory`, `OppeEvaluation`, `FppeEvaluation` | **Wrapped** (untouched). |
| **Position / establishment** | `Position`, `WorkforceEstablishment`, `StaffingStandard`, `PositionCompetency` | **Wrapped** (untouched). |

**No HR domain model has been replaced by a generic structure.** No HR business quantity (leave days,
balances, overtime minutes, salary, payroll amounts, FTE) is stored in a JSON blob or an EAV row.

---

## 15. Database design analysis

### 15.1 Schema inventory

* PostgreSQL schema `hr`: **162 tables** (one per HR entity class).
* PostgreSQL schema `workflow`: **16 tables**.
* 107 EF Core migrations total. HR's generic engine arrived in
  `20260825235404_AddHrWorkflowAndBusinessRuleEngine`; the platform in
  `20260827125326_AddWorkflowPlatformCore` plus four follow-ups.

### 15.2 The generic-layer tables in detail

**`hr` schema (mechanism B)**

| Table | Purpose | Notable columns | Indexes |
| --- | --- | --- | --- |
| `hr.WorkflowDefinitions` | Approval-chain header | `Key varchar(200)`, `EntityType varchar(100)`, `IsActive bool` | `IX_(Key)`; **unique** `(Key)` filtered `WHERE "IsActive"=true AND "IsDeleted"=false`; `(IsDeleted)` filtered |
| `hr.WorkflowStepDefinitions` | Ordered steps | `ApprovalMode` / `ApproverSourceType` / `ConditionEffect` as `varchar` (enum-as-string), `ConditionJson jsonb`, `SlaHours int` | `(WorkflowDefinitionId)`, `(ApproverUserId)`, `(IsDeleted)` |
| `hr.WorkflowInstances` | Running execution | `EntityType varchar(100)`, **`EntityId uuid` with NO FK**, `ContextDataJson jsonb NOT NULL` | `(EntityType, EntityId)`, `(Status)`, `(WorkflowDefinitionId)`, `(RequesterEmployeeId)`, `(CurrentStepDefinitionId)`, `(IsDeleted)` |
| `hr.WorkflowStepInstances` | Step pass | `Status varchar(20)`, `SlaDueAt timestamptz`, `OverrideApproverEmployeeId uuid` | `(WorkflowInstanceId)`, **`(Status, SlaDueAt)`** (exactly the SLA sweep's filter), `(OverrideApproverEmployeeId)`, `(IsDeleted)` |
| `hr.WorkflowStepDecisions` | Append-only decisions | `Decision varchar(30)`, `Comments varchar(1000)` | `(WorkflowStepInstanceId)`, `(ApproverEmployeeId)`, `(IsDeleted)` |
| `hr.WorkflowDelegations` | Delegation windows | `StartDate` / `EndDate date`, `IsActive bool` | `(DelegatorEmployeeId, IsActive)`, `(DelegateEmployeeId)`, `(IsDeleted)` |
| `hr.WorkflowEscalationEvents` | SLA breaches | `EscalatedAt`, `Reason varchar(1000)` | `(WorkflowStepInstanceId)`, `(IsDeleted)` |
| `hr.BusinessRuleDefinitions` | Declarative rules | `Category varchar(150)`, `ConditionJson jsonb`, `ActionsJson jsonb`, `Priority int`, `EffectiveFrom` / `EffectiveTo date`, `Version int` | `(Category)`, `(Category, IsActive)`, `(IsDeleted)` |

**Constraint notes:** every FK is `OnDelete(DeleteBehavior.Restrict)`; every table carries `RowVersion` as
an optimistic-concurrency token; every table has a filtered `IsDeleted` index supporting the global
soft-delete query filter. **`WorkflowInstances.EntityId` is the one deliberate integrity hole** — it is a
polymorphic pointer, so no FK can exist and nothing prevents an orphan.

**`workflow` schema (mechanism C)**

`PlatformWorkflowDefinitions`, `WorkflowDefinitionVersions`, `PlatformWorkflowInstances`,
`PlatformWorkflowStepInstances`, `WorkflowTasks`, `WorkflowTaskComments`, `WorkflowApprovalDecisions`,
`WorkflowAuditEvents`, `WorkflowTimers`, `WorkflowNotifications`, `WorkflowNotificationDeliveries`,
`WorkflowNotificationPreferences`, `WorkflowNotificationTemplates`,
`WorkflowNotificationTemplateVersions`, `PlatformWorkflowDelegations`, `WorkflowEntityTypes`.

Key indexes: `PlatformWorkflowInstances(ActiveBusinessKey)` **UNIQUE** (duplicate-trigger protection),
`(DefinitionCode, Status)`, `(SourceModule, SourceEntityType, SourceEntityId)`;
`WorkflowTasks(AssigneeId, Status)`, `(Status, DueAt)`, `(WorkflowInstanceId, Status)`.
`PlatformWorkflowInstances.SourceEntityId` is `varchar(100)` — likewise **no FK** to any module table.

### 15.3 Queryability of the example questions

| Question | Answerable in SQL? | How |
| --- | --- | --- |
| "All annual leave requests for ICU employees this month" | **Yes, efficiently** | `hr.LeaveRequests` JOIN `hr.LeaveTypes` JOIN `hr.Employees` JOIN `hr.Positions` JOIN `hr.OrgUnits`. Typed columns throughout; indexes `(EmployeeId, StartDate)` and `(Status)` available. No JSON, no EAV. |
| "All transfers effective next month" | **Yes** | `hr.EmploymentAssignments WHERE EffectiveFrom BETWEEN … AND ChangeType IN ('DepartmentTransfer', …)`. Note this queries the *effect ledger*, because no transfer request exists. |
| "All approved overtime above 10 hours" | **Yes** | `hr.OvertimeRequests WHERE Status = 'Approved' AND RequestedHours > 10` — `RequestedHours` is `numeric`, `Status` a string enum. |
| "All requests of any kind pending my decision" | **No single query.** Mechanism A needs a UNION across 6+ tables filtered on each `CurrentStage`; mechanism B is `hr.WorkflowStepInstances` but eligibility is resolved **in C#, per row**; mechanism C is `workflow.WorkflowTasks WHERE AssigneeId = ? AND Status IN ('Assigned','Claimed')` — the only one that is a genuine indexed inbox query. |
| "Average approval turnaround by request type" | **No.** Mechanism A stores `DecidedAt` per chain in six tables with six shapes; B and C each store it in their own. There is no unified decision table. |

### 15.4 A concrete scalability finding

`WorkflowRuntimeService.ListPendingApprovalsAsync` materialises **every pending or escalated step instance
system-wide**, then loops in memory calling `IsEligibleApproverAsync` per row — and that method issues
further DB queries (role membership, manager walk, department-head lookup, delegation check) **per row**.

```csharp
var pendingSteps = await ( /* no WHERE on approver */ ).ToListAsync(ct);
foreach (var row in pendingSteps) {
    var eligible = await IsEligibleApproverAsync(...);   // N+1, and several queries each
    if (!eligible) continue;
    results.Add(...);
}
```

`EvaluateSlaBreachesAsync` similarly materialises all pending steps with an SLA before filtering
`s.SlaDueAt < now` in memory — with an in-code justification (SQLite in the test fixture cannot translate
`DateTimeOffset` comparisons) and an explicit note that this is "the exact same … scale
`ListPendingApprovalsAsync` already pulls into memory". With one live consumer this is harmless; it does
not survive generalisation to all HR requests. See section 27, risk **R-4**.

The platform's inbox (`ListMyWorkflowTasksQuery` over `WorkflowTasks(AssigneeId, Status)`) has no such
problem — assignment is materialised into a row at task-creation time.

---

## 16. Frontend architecture

### 16.1 Two applications

| App | Path | Serves | Guard |
| --- | --- | --- | --- |
| `frontend/his-hr` | `/hr/` | All 97 HR feature areas, 172 lazy routes, 347 `.ts` files | `module:hr` |
| `frontend/his-workflow` | `/workflow/` | The shared platform: My Inbox, Task detail, Instances, Instance detail, Definitions, Delegations, Notifications | `module:workflow` |

Both consume `@greenland/his-shared` (`frontend/his-shared/src/lib`): PrimeNG theme preset, auth
service/guards/interceptors, `ApiClientService`, `DataTableComponent`, `InputComponent`,
`ButtonComponent`, `ToastService`, `ConfirmDialogService`, `AppShellLayoutComponent`,
`LocalizedNamePipe`, `DirectionService` (RTL), `PermissionService`.

### 16.2 The per-feature component hierarchy (actual)

```text
AppComponent
 └── RouterOutlet  (app.routes.ts — 172 entries, every one an explicit lazy loadComponent)
      └── <Feature>Page                      standalone, OnPush, signals
           ├── AppShellLayoutComponent        from @greenland/his-shared
           │    └── [gl-sidebar-nav] HrNavComponent      16 nav groups, permission-gated links
           ├── inline hand-written <table>    list view
           └── inline hand-written <form>     create/edit view (Reactive Forms)
```

There is no `HRRequestsPage`, no `RequestTypeSelector`, no `DynamicRequestForm`, no `FieldRenderer`.

### 16.3 Where the brief's screens actually live

| Brief's concept | Reality |
| --- | --- |
| Request list | **17+ separate list pages** — `leave-requests.page.ts`, `overtime/…`, `compensation-requests.page.ts`, `attendance-adjustments/…`, `expense-claims/…`, `privileges/…`, `requisitions/…`, `loans/…`, `hr-tickets/…`, `shift-marketplace/…` |
| My Requests | `ess/ess.page.ts` — **one 1844-line component with 17 hard-coded tabs**: profile, documents, attendance, roster, leave, overtime, payslips, benefits, loans, expenses, training, credentials, goals, performance, letters, surveys, tickets. Each tab is a bespoke section; there is no loop over a request-type list. |
| Request detail | One `<feature>-detail.page.ts` per feature (e.g. `leave-request-detail.page.ts`, 188 lines; `compensation-request-detail.page.ts`, 226 lines) |
| Create Request | Inline forms on the list page or on the ESS tab |
| Dynamic form renderer | **Does not exist** |
| Request history | Per-feature: `listApprovals(id)` → a `<ul>` of `{stage} — {decision} by {approverName}` |
| Attachments | A `attachmentDocumentId` picker on leave only; documents themselves live under `documents/` |
| Comments | Only on `HrTicket` (`TicketComment`) and on platform `WorkflowTask` (`WorkflowTaskComment`) |
| Status display | A plain string interpolation of the DTO's `status` field, per page |

### 16.4 The two genuinely cross-type HR screens

**`my-approvals/`** — the only HR screen driven by mechanism B, therefore the only one that lists items of
*any* entity type:

```text
MyApprovalsPage
 ├── GET api/v1/hr/workflows/my-pending-approvals  → PendingWorkflowApproval[]
 │      { workflowInstanceId, workflowStepInstanceId, entityType, entityId,
 │        workflowDefinitionName, stepName, enteredAt, slaDueAt }
 ├── table columns: Entity Type | Workflow / Step | Entered | SLA Due | Actions
 ├── ENTITY_DETAIL_ROUTES map → optional "View / decide there" link
 ├── inline generic decide control (Approve / Reject / Return for Modification + comments)
 └── "Delegate My Approvals" card → POST api/v1/hr/workflows/delegations
```

It shows only `entityType` as a **raw string** and `entityId` as a **raw GUID** — the request's own data
(who, how much, which dates) is not available to this screen at all, because
`PendingWorkflowApprovalDto` carries no payload.

**`workflow-definitions/`** — the admin configuration screen for mechanism B: list + detail with an
add-step form whose fields are conditionally shown per `approverSourceType` (1 ⇒ role code, 2 ⇒ employee
picker, 3 ⇒ hierarchy level) and a single-leaf condition editor when `conditionEffect !== 0`.

`business-rules/` is its counterpart for `BusinessRuleDefinition` (list + form, same condition editor).

### 16.5 The platform frontend (`his-workflow`)

Per `docs/backend/workfloow/PROGRESS.md` and the source: My Inbox (filterable task table, overdue
highlighting), Task detail (approve/reject with mandatory comment/complete/claim + comment thread),
Instances list and detail (tasks + human-readable timeline built from `WorkflowAuditEvents`, admin
cancel), Definitions admin with a **visual steps builder** (`steps-builder.component`) that compiles an
ordered chain of Approval/Task/Notification/Wait cards into the step graph, falling back to an
"Advanced (JSON)" editor for branching graphs, Delegations, and a Notifications centre with per-category
email preferences.

**This visual steps builder is the most metadata-driven UI in the workspace — and it authors *workflows*,
never *request forms*.**

---

## 17. Request detail pages

| Question | Answer |
| --- | --- |
| Does the frontend re-read a schema? | **No.** There is no schema to read. |
| Does it render stored values dynamically? | **No.** Each detail page interpolates named fields from a typed DTO. |
| Does it use type-specific components? | **Yes** — one hand-written page per request type. |
| Does it display structured data? | Yes — typed fields, formatted per page. |
| Does it display raw JSON? | Only in one place: the workflow-definition **Advanced (JSON)** editor in `his-workflow`, and the single-leaf condition editor in `his-hr`. Never for request payloads. |
| Does it use labels from field definitions? | **No.** Labels are literals in the template, translated through `ngx-translate` keys where i18n is applied (`public/i18n/`). |

Representative example — `leave-request-detail.page.ts`:

```html
<!-- approval history: a plain list over a typed DTO -->
@if (approvals().length > 0) {
  @for (a of approvals(); track a.id) {
    <span><strong>{{ a.stage }}</strong> — {{ a.decision }} by {{ a.approverName }}
      ({{ a.decidedAt.substring(0, 10) }})@if (a.comments) { — {{ a.comments }} }</span>
  }
}
```

`LeaveRequestApproval` on the client is a hand-maintained interface with exactly the fields the backend
DTO returns. Date formatting is `.substring(0, 10)` — string slicing, not a date pipe. The same idiom
recurs in `my-approvals.page.ts`.

---

## 18. Searching / filtering / reporting

### 18.1 Filtering

Every list query exposes a **fixed set of typed filter parameters**, declared on the query record and
translated to `IQueryable` predicates in the handler. Example:

```csharp
new ListLeaveRequestsQuery(Guid? employeeId, LeaveRequestStatus? status, int pageNumber, int pageSize)
```

* Pagination is offset-based (`pageNumber`/`pageSize`, defaulting to 1/20 in the controller) with a
  cursor variant (`CursorPagedResult`) available elsewhere in the codebase.
* Sorting is hardcoded per query (typically by date or code); there is no `sortBy` parameter on the HR
  request lists inspected.
* **There are no dynamic-field filters, because there are no dynamic fields.** Every filterable attribute
  is a real indexed column.
* `ListWorkflowInstancesQuery` (platform) filters by definition code, status, module, and assignee, and
  has a dedicated validator.

### 18.2 The example filter questions

| Filter | Supported today? |
| --- | --- |
| `StartDate` | Yes — `hr.LeaveRequests.StartDate` is a `date` column with index `(EmployeeId, StartDate)`. Not exposed as an API filter on `ListLeaveRequestsQuery`, but trivially addable and index-backed. |
| `LeaveType` | Yes — `LeaveTypeId` FK column; exposed via the leave reports. |
| `TargetDepartment` | Only through a join to `Employees → Positions → OrgUnits`; no denormalised column on the request. |
| `OvertimeHours` | Yes — `hr.OvertimeRequests.RequestedHours numeric`; no index, so a range scan on a large table would be a sequential scan. |

### 18.3 Reporting

`Features/Hr/Reports` holds **8 report families** (`Employee`, `Attendance`, `Leave`, `Payroll`,
`Credentialing`, `Performance`, `Roster`, `Training`, `Workforce`), each with an enum of concrete report
types (e.g. `LeaveReportType` = `LeaveBalance`, `LeaveUtilization`, `LeaveLiability`, `Absence`,
`CarryForward`, `ExpiringLeave`).

All of them return the same shape:

```csharp
public sealed record ReportColumn(string Key, string Label);
public sealed record ReportResultDto(
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    int TotalCount, int PageNumber, int PageSize);
```

The DTO's own XML doc is explicit: *"This is deliberately not a configurable report-builder: the set of
reports, their filters, and what each column means are fixed in code per report type, not assembled at
runtime."* `ReportRowBuilder` is described as *"not a report-builder engine itself … just the trivial
row-shaping/paging boilerplate"*.

**Important limitation:** `ReportRowBuilder.Paginate` calls `data.ToList()` and then `Skip`/`Take` — so
**paging happens in memory, after the full result set has been materialised**. Column labels exist "for
CSV export", but no CSV/Excel writer was found in the backend; export, if present, is client-side.

There is **no cross-request-type report** ("all pending requests", "approval turnaround by type"),
because there is no unified request table to build one from.

---

## 19. Attachment architecture

### 19.1 The one real attachment entity: `EmployeeDocument`

`hr.EmployeeDocuments` is HR's general document store, and it is well developed:

| Concern | Implementation |
| --- | --- |
| Identity | `EmployeeId`, `DocumentType` (enum), `DocumentNumber`, `IssueDate`, `ExpiryDate`, `Issuer`, `Country` |
| Versioning | `Version int`, `SupersedesDocumentId`, `IsCurrentVersion bool` — append-only revisions |
| Verification | `VerificationStatus` (enum), `VerifiedBy`, `VerifiedAt`, `VerificationNotes` |
| Security | `ConfidentialityLevel` (enum) + `hr:documents:*` permissions + `SensitiveDataMasker` for PII |
| Storage | `FileName`, `ContentType`, `FileSizeBytes`, `StoragePath`, **`Sha256Hash`** — the bytes live behind `IFileStorageService`; the DB holds the pointer and an integrity hash |
| Polymorphic link | `RelatedEntityType string` + `RelatedEntityId Guid` — **no FK**, same pattern as `WorkflowInstance.EntityId` |

### 19.2 How requests attach files

| Question | Answer |
| --- | --- |
| Generic attachment entity? | **No dedicated request-attachment entity.** `LeaveRequest.AttachmentDocumentId` is a **single nullable FK** to `hr.EmployeeDocuments` — the only request-to-document link found. Other request types can only relate documents loosely through `EmployeeDocument.RelatedEntityType`/`RelatedEntityId`. |
| Multiple attachments per request? | **No.** One document per leave request, by column cardinality. |
| Enterprise storage integration? | `IFileStorageService` abstraction with `StoragePath`; the concrete adapter lives in `GreenLand.Infrastructure/Services`. |
| Per-request-type attachment requirements? | **One rule, hardcoded:** `LeavePolicy.RequiresAttachmentAboveDays` — enforced in `CreateLeaveRequestCommandHandler` (`"LeaveRequest.AttachmentRequired"`). Not generic, not configurable per request type. |
| File-type rules? | `ContentType` is recorded; no allow-list constraint was found in the domain or configuration. |
| Security? | Permission-gated endpoints + `ConfidentialityLevel` on the row. |
| Audit? | `AuditableEntity` fields + `AuditLog` rows via `AuditLoggingBehavior` for commands marked `IAuditableAction`. `Sha256Hash` gives tamper evidence. |
| Platform attachments? | **None.** `WorkflowTask` has no attachment; only `WorkflowTaskComment` text. |

---

## 20. Comment / history / audit architecture

### 20.1 Comments

| Where | Entity | Notes |
| --- | --- | --- |
| HR service desk | `TicketComment` (`TicketId`, `AuthorEmployeeId?`, `AuthorName`, `Body`) | The only HR comment thread. `AuthorName` is denormalised, so a comment survives an employee record change. |
| Platform tasks | `WorkflowTaskComment` | Append-only, via `AddWorkflowTaskCommentCommand`. |
| Approval comments | `LeaveRequestApproval.Comments`, `WorkflowStepDecision.Comments`, `WorkflowApprovalDecision.Comment`, `OvertimeRequest.ApprovalComments`, `ShiftSwapRequest.DecisionComments` | **Single-value fields on the decision, not threads.** |

**No HR request other than `HrTicket` has a comment thread.**

### 20.2 History — four distinct trails, deliberately separated

| Trail | Entity | Written by | Transaction semantics | Contents |
| --- | --- | --- | --- | --- |
| **Business approval history (A)** | `LeaveRequestApproval`, `AttendanceAdjustmentApproval`, `ExpenseClaimApproval`, `PrivilegeApproval`, `RequisitionApproval`, `PayrollRunApproval` | The approving command handler | Same transaction as the approval | `Stage`, `ApproverId`, `Decision`, `Comments`, `DecidedAt` |
| **Business approval history (B)** | `WorkflowStepDecision` + `WorkflowEscalationEvent` | `WorkflowRuntimeService` | Same transaction (caller saves) | `ApproverEmployeeId`, `Decision`, `Comments`, `DecidedAt` / escalation reason |
| **Business approval history (C)** | `WorkflowApprovalDecision` + `WorkflowAuditEvent` | `WorkflowEngine` | Same transaction | Decision **plus** `ActorId` vs `EffectivePrincipalId` (delegation), plus a full append-only event stream carrying `CorrelationId` |
| **Generic business-activity log** | `Shared.AuditLog` | `AuditLoggingBehavior`, automatically, for any command implementing `IAuditableAction` | **Inside** the command's transaction — "a row exists if and only if the command it records actually committed" | `UserId`, `UserName`, `Action` (= command type name), `EntityName`, `EntityId` |
| **Security/auth audit** | `Shared.AuditEvent` | Handlers explicitly, via `IAuditService`, **on its own DbContext** | **Outside** the business transaction, so it survives a rollback | login, MFA, session, break-glass access |

The `AuditLog` / `AuditEvent` split is explicitly documented in both entity XML docs and is a genuine
strength: business activity is transactional, security audit is not.

### 20.3 Old/new values

**Not captured anywhere.** No entity, interceptor, or behaviour records field-level before/after values.
`AuditLog.Action` is only the command's type name; `AuditLog` has no payload column. Historical *state* is
recovered instead from purpose-built append-only ledgers — `EmploymentAssignment` (position/manager/FTE
over time), `EmploymentContract` versions with `SupersedesContractId`, `LeaveLedgerEntry`,
`PrivilegeHistory`, `EmployeeDocument` versions, `RosterEntryChangeLog`, `ApplicationStageHistory`.

### 20.4 Business history vs security audit — summary

* **Business request history** answers "who approved what, when, at which stage, with what comment" and is
  fragmented across **three** schemes (A, B, C).
* **Security/audit history** answers "who authenticated, whose session, which break-glass access" and is
  unified in `AuditEvent`.
* The generic `AuditLog` sits between them: unified across all commands, but only at
  command-name granularity.

---

## 21. Workflow / approval readiness

The brief asks whether HR is *prepared* for a shared workflow platform. **The platform already exists and
HR is already connected to it — for exactly one entity.**

### 21.1 Capability checklist

| Capability | Mechanism A (typed chains) | Mechanism B (HR engine) | Mechanism C (platform) |
| --- | --- | --- | --- |
| `PendingExternalApproval` state | **No** | **No** — `Pending` covers both | **No** — the source entity keeps its own status; the platform has `Running`/`Waiting` |
| `WorkflowInstanceId` on the request | No | **No** — the link is reverse-only (`WorkflowInstance.EntityType` + `EntityId`), resolved by query | **No** — reverse-only via `SourceModule`/`SourceEntityType`/`SourceEntityId` |
| `CorrelationId` | No | **No** — `hr.WorkflowInstances` has no correlation column | **Yes** — `WorkflowInstance.CorrelationId` (GUID v7), propagated onto every `WorkflowAuditEvent` |
| `CausationId` | No | No | **Not on the workflow entities.** `ICorrelationContext` declares `CorrelationId` + `CausationId`, and `IntegrationEvent` carries both — but that path is Inventory-only |
| Outbox events | No | No | **No.** The start handler runs *inside* the submitting transaction and is documented as "the in-process equivalent of a transactional outbox". `OutboxMessage`/`OutboxDispatcher` exist but are used by Inventory only |
| Approval-outcome command/API | n/a | `PUT api/v1/hr/workflows/instances/{id}/decide` — **but it performs no module finalisation** (§13.3) | `POST api/v1/workflow/tasks/{id}/decide` → terminal domain event → module outcome handler |
| Idempotency | `[Idempotent]` middleware on POSTs | `Workflow.AlreadyRunning` guard on `StartAsync` | **`ActiveBusinessKey` UNIQUE index**, plus an explicit `alreadyStarted` pre-check, plus `[Idempotent]` on the decision POST |
| Inbox deduplication | n/a | n/a | `IInboxGuard` exists in `Common/Integration` but **no HR or workflow code calls it** |
| Deep-link metadata | n/a | **No** — the frontend hardcodes `ENTITY_DETAIL_ROUTES` | **Yes** — `WorkflowTask.DeepLink` column |
| Workflow context builder | n/a | Hardcoded 4-key dictionary in `SubmitCompensationChangeRequestCommandHandler` | Hardcoded 3-key dictionary in `StartLeaveApprovalWorkflowHandler` |
| Versioned definitions | n/a | **No** (deactivate + recreate by `Key`) | **Yes** — `WorkflowDefinitionVersion`, instances pin their version |
| Delegation | n/a | `hr.WorkflowDelegations`, global, applied at decision time | `workflow.PlatformWorkflowDelegations`, module-scopable, applied as a **single hop at task-creation time**, records `OnBehalfOfId` + `EffectivePrincipalId` |
| SLA / escalation | n/a | `SlaHours` + `EvaluateSlaBreachesAsync` + Hangfire `WorkflowEscalationNotificationJob` (every 15 min) | `WorkflowTimer` rows + `WorkflowTimerProcessor` + `WorkflowTimerHostedService` (30 s poll), with `reminderAtPercent` and `escalateTo` |
| Entity-type catalog | n/a | **No** — free-text `EntityType` | **Yes** — `WorkflowEntityTypes`, validated server-side at definition creation |
| Notification channels | n/a | HR `Notification` (InApp + Email) | `WorkflowNotification` + `WorkflowNotificationDelivery` (email, backoff, dead-letter) + per-category preferences + published templates |

### 21.2 Does a local approval engine exist?

**Yes — two of them, and both are live.** Mechanism A (six hardcoded chains) and mechanism B (the HR
Generic Workflow Engine, tables in schema `hr`, admin screens at `/hr/workflow-definitions` and
`/hr/my-approvals`). `IApplicationDbContext` documents the coexistence explicitly:

> *"HR's own maker-checker/approval-routing engine (spec §Automation) — pre-dates and is independent of
> the generic cross-module platform under `GreenLand.Domain.Entities.Workflow`. Both are kept: this one
> backs the existing HR Workflow Definitions/Business Rules screens and Compensation retrofit, the
> platform one backs the newer cross-module task/notification engine."*

Neither is being removed. `LeaveRequest` is currently governed by A **and** C at the same time; the
platform's outcome handler drives A's stage machine.

---

## 22. Notification implementation

### 22.1 HR-local notification engine

| Aspect | Implementation |
| --- | --- |
| Entity | `hr.Notifications` — `Notification(RecipientEmployeeId, Type, Channel, Subject, Body, ReferenceEntityType, ReferenceEntityId, DeliveryStatus)` |
| Channels | `NotificationChannel` = `InApp`, `Email`. **No SMS, no push.** |
| Service | `INotificationService.NotifyAsync(...)` → `NotificationService` |
| Contract | Always writes one `InApp` row; when `sendEmail` and the employee has `WorkEmail` or `PersonalEmail`, also writes an `Email` row and attempts `IEmailService.SendAsync` |
| Failure policy | **Never throws.** Two nested try/catch layers; an SMTP failure marks that row `Failed` and logs a warning; any other failure is caught at the top and logged as an error. The triggering business action is never affected. |
| Transaction | **Commits its own changes** (`dbContext.SaveChangesAsync`) — deliberately unlike `IWorkflowRuntime`, because most callers are Hangfire jobs with no ambient unit of work. The XML doc says: *"This asymmetry with `IWorkflowRuntime` is intentional — do not 'fix' it into matching that service's contract."* |
| Templates | **None.** Subject and body are C# string literals / interpolations at each call site. |
| Scheduled producers | Hangfire recurring jobs: `CredentialExpiryNotificationJob`, `ContractExpiryNotificationJob`, `ProbationEndingNotificationJob`, `WorkAuthorizationExpiryNotificationJob`, `WorkflowEscalationNotificationJob` (15 min) |
| API | `GET api/v1/hr/notifications` (`ListMyNotificationsQuery`), `PUT .../{id}/read` |

### 22.2 Platform notification engine

Entirely separate and considerably richer: `WorkflowNotification` (in-app) →
`WorkflowNotificationDelivery` (email, address snapshotted, exponential backoff, dead-letter after 5
attempts, dispatched by `WorkflowEmailDispatcher` + `WorkflowEmailHostedService` on a 30 s poll),
`WorkflowNotificationPreference` (per-category email opt-out, with escalations locked on server-side),
and `WorkflowNotificationTemplate` / `WorkflowNotificationTemplateVersion` (published, immutable, with a
**declared-variable whitelist** so only declared variables are substituted).

### 22.3 Classification

| Question | Answer |
| --- | --- |
| Generic? | The HR one is generic **in shape** (any recipient, any type, any reference entity) but has **no templates** and **no preferences**. |
| HR-specific? | Yes — `NotificationType` is an HR enum and `NotifyAsync` takes an **employee** id, not a user id. |
| Shared? | No. `INotificationService` lives in `Common/Interfaces` but its implementation and its entity are `Features/Hr` / `Entities.Hr`. Inventory, EMR and Billing do not use it. |
| Temporary? | Nothing marks it as temporary, and it is the only notifier for the 6 HR approval chains that are not on the platform. |
| Duplication | **Two full notification stacks exist** — HR's (`hr.Notifications`) and the platform's (`workflow.WorkflowNotifications`). A user on both paths has **two in-app inboxes** in two different Angular apps. See section 27, risk **R-3**. |

---

## 23. Domain events / outbox

### 23.1 Events actually implemented and consumed

`GreenLand.Domain/Events/` contains ~70 domain events. HR-relevant ones, with their real consumers:

| Event | Producer | Trigger | Payload | Consumer(s) |
| --- | --- | --- | --- | --- |
| `LeaveRequestSubmittedDomainEvent` | `LeaveRequest.SubmitForApproval()` | Leave submitted | `LeaveRequestId`, `EmployeeId` | `StartLeaveApprovalWorkflowHandler` (starts the platform instance) |
| `WorkflowInstanceCompletedDomainEvent` | `Workflow.WorkflowInstance` terminal transition | Platform workflow completes | `WorkflowInstanceId`, `DefinitionCode`, `SourceEntityId` | `ApplyLeaveWorkflowOutcomeHandler`, `ApplyInventoryAdjustmentOutcomeHandler`, `ApplyPurchaseRequisitionOutcomeHandler`, `ApplyPurchaseOrderOutcomeHandler` |
| `WorkflowInstanceRejectedDomainEvent` | same | Platform workflow rejected | + `Reason` | same four |
| `EmployeeCreatedDomainEvent` | `Employee.Create` | Hire | employee identity | `EmployeeCreatedIntegrationEventHandler` → `IntegrationMessageLog` row |
| `EmployeeActivatedDomainEvent` | `Employee.Activate` | Activation | employee identity | `EmployeeActivatedIntegrationEventHandler` → log row |
| `EmployeeTransferredDomainEvent` | `TransferEmployeeCommandHandler` | Transfer committed | employee + position | `EmployeeTransferredIntegrationEventHandler` → log row |
| `EmployeeTerminatedDomainEvent` | `Employee.Terminate` | Termination | employee + reason | `EmployeeTerminatedIntegrationEventHandler` → log row |
| `CredentialExpiredDomainEvent` | `Credential` expiry | Expiry job | credential identity | `CredentialExpiredIntegrationEventHandler` → log row |
| `PrivilegeSuspendedDomainEvent` | `SuspendPrivilegeCommandHandler` | Suspension | privilege identity | `PrivilegeSuspendedIntegrationEventHandler` → log row |
| `PayrollFinalizedDomainEvent` | `PayrollRun.Finalize` | Payroll finalised | run identity | `PayrollFinalizedIntegrationEventHandler` → log row |
| `EmployeePositionChangedDomainEvent` | `Employee.AssignTo` | Position field change | employee + position | **No subscriber** — deliberately unlogged to avoid a duplicate row alongside `EmployeeTransferred` (documented in `IntegrationEventTypes`) |

**There is no `HR.Leave.Requested`, `HR.Overtime.Requested`, or `HR.Transfer.Requested` integration
event.** HR request submissions raise exactly one domain event (`LeaveRequestSubmittedDomainEvent`);
overtime, shift swap, attendance correction, expense claim, privilege, requisition, loan and compensation
submissions raise **none**.

### 23.2 Dispatch mechanics

```text
SaveChangesAsync()
  → DispatchDomainEventsInterceptor  (Persistence/Interceptors)
  → IPublisher.Publish(new DomainEventNotification<TEvent>(evt))
  → every registered INotificationHandler<DomainEventNotification<TEvent>>
```

All **in-process, synchronous MediatR**. There is no message broker.

### 23.3 Outbox — exists, but HR does not use it

| Component | Status |
| --- | --- |
| `IntegrationEvent` record | `EventId`, `EventType`, `SchemaVersion`, `OccurredAt`, `AggregateType`, `AggregateId`, `CorrelationId`, `Payload`, `FacilityId?`, `CausationId?`, `ActorId?` |
| `IIntegrationEventPublisher` | Port; implemented by `InProcessIntegrationEventPublisher` — writes an `OutboxMessage` row in the caller's transaction **and** publishes in-process immediately |
| `OutboxDispatcher` + `OutboxDispatcherHostedService` | Drains `Pending`/`Failed` rows in batches of 100, ordered by GUID-v7 `Id`, marks `Published` or `Failed` with an attempt counter. Documented as "today this is a safety net" |
| `IInboxGuard` | Interface declared. **Zero call sites anywhere in the solution.** |
| **HR usage** | **None.** The only producer is `Features/Inventory/Integration/InventoryDomainEventToOutboxHandlers.cs` |

HR's equivalent is `hr.IntegrationMessageLog` — a **log, not an outbox**. Its own XML doc is candid:

> *"every dispatch in this codebase today is synchronous, in-process MediatR — there is no real network
> hop and no real external subscriber … `RetryCount` and `ErrorMessage` exist for a future real external
> dispatcher to use and sit unused at their defaults today; `Failed`/`DeadLettered` are likewise never
> written by anything in this pass."*

Rows are created already `Delivered`.

### 23.4 Retry / versioning / correlation / idempotency

| Concern | HR | Platform | Inventory outbox |
| --- | --- | --- | --- |
| Retry | None (`RetryCount` unused) | Email deliveries: exponential backoff, dead-letter after 5 | `OutboxDispatcher` re-attempts `Failed` rows |
| Event versioning | None | None (graph versions, not event versions) | `IntegrationEvent.SchemaVersion` |
| Correlation | `IntegrationMessageLog.CorrelationId` (from `ICorrelationContext`, sourced from the `X-Correlation-Id` header) | `WorkflowInstance.CorrelationId` → `WorkflowAuditEvent.CorrelationId` | `IntegrationEvent.CorrelationId` |
| Causation | Not on any HR entity | Not on any workflow entity | `IntegrationEvent.CausationId` |
| Idempotency | `[Idempotent]` API middleware | `ActiveBusinessKey` UNIQUE + explicit pre-check | Consumers "dedupe on `EventId`" per the XML doc; `IInboxGuard` is the intended mechanism but is uncalled |

---

## 24. Request type extensibility test

### 24.1 Case 1 — "Parking Permit Request" (vehicle plate, vehicle type, parking zone, start date, notes)

This is the **simplest possible** new request, and it is a **full-stack code change plus a database
migration**. There is no configuration-only path.

| # | Work item | File(s) |
| --- | --- | --- |
| 1 | `ParkingPermitRequest` entity: `EmployeeId`, `VehiclePlate`, `VehicleTypeId`, `ParkingZoneId`, `StartDate`, `Notes`, `Status`, `RejectionReason` | `Domain/Entities/Hr/ParkingPermitRequest.cs` |
| 2 | `ParkingPermitStatus` enum | `Domain/Entities/Hr/ParkingPermitStatus.cs` |
| 3 | **Two new master-data tables** — `VehicleType` and `ParkingZone`, bilingual (Ar/En), soft-deactivating, admin-managed. **Required by `CLAUDE.md`'s Structured Clinical Data Entry & Free-Text Restriction Policy**: "never introduce a free-text input for a value that can be modeled as reference/master data". Only `VehiclePlate` (an identifier) and `Notes` (genuine narrative) may be free text. | 2 entities + 2 configurations + CRUD features + 2 controllers + 2 admin screens |
| 4 | EF configuration: table `hr.ParkingPermitRequests`, enum-as-string, precision, FKs `Restrict`, indexes `(EmployeeId)`, `(Status)`, `(IsDeleted)` filtered | `Persistence/Configurations/Hr/ParkingPermitRequestConfiguration.cs` |
| 5 | EF Core migration | `Persistence/Migrations/<ts>_AddParkingPermits.cs` (+ Designer + snapshot delta) |
| 6 | `DbSet` declarations | `IApplicationDbContext.cs` **and** `ApplicationDbContext.cs` (3 new sets) |
| 7 | Commands + validators + handlers: `Create`, `Submit`, `Approve`, `Reject`, `Cancel` | `Features/Hr/ParkingPermits/Commands/...` (≈13 files) |
| 8 | Queries + DTOs: `ListParkingPermitRequests` (+ validator), `GetParkingPermitRequestById` | `Features/Hr/ParkingPermits/Queries/...` (≈7 files) |
| 9 | Permission codes `hr:parking-permits:read` / `:write` (+ the 2 master-data pairs), granted to `Administrator` | `Persistence/Seed/IdentitySeeder.cs` |
| 10 | Controller | `API/Controllers/Hr/ParkingPermitsController.cs` |
| 11 | Approval routing — choose one: **A** add a `CurrentStage` enum + a `ParkingPermitApproval` entity + table; **B** call `IWorkflowRuntime.StartAsync("ParkingPermitRequest.Approval", …)` and hand-build the context dictionary, and add a `DecideAsync` interpretation in the approve handler, and add the type to `ENTITY_DETAIL_ROUTES`, **and accept risk R-1**; **C** author a platform definition + `Integration/HrParkingPermit/` start + outcome handlers + a `WorkflowEntityType` catalog row + a start-context builder | 1–8 files depending on the choice |
| 12 | Angular: `parking-permits.models.ts`, `.service.ts`, `.page.ts`, `-detail.page.ts` | `frontend/his-hr/src/app/parking-permits/` |
| 13 | Route in `app.routes.ts` + nav link in `hr-nav.component.ts` + i18n keys | 3 files |
| 14 | ESS tab (if employees self-submit): a new `EssTab` union member, a new `TABS` entry, a new section, new service methods, new `Ess*` command/query + `EssController` endpoints | `ess.page.ts` (already 1844 lines), `ess.service.ts`, `ess.models.ts`, `Features/Hr/Ess/ParkingPermits/`, `EssController.cs` |
| 15 | Tests | 1 domain test class + at least 1 application test class |

**Estimate: ~45–60 new files, 1 migration, edits to ~8 existing shared files.** A configuration-only
implementation is **impossible** — the closest available shortcut is `HrTicket` with
`TicketCategory = Facilities` and the structured fields lost into the free-text `Description`, which
would violate the project's own structured-data policy.

### 24.2 Case 2 — "Complex Department Transfer Request"

Requires: current assignment, target position, effective date, credential validation, position-vacancy
validation, cost-centre update, assignment finalisation.

**Starting point: there is no transfer request entity at all.** `TransferEmployeeCommand` performs an
immediate, unapproved transfer.

Everything in case 1 applies, plus:

| # | Additional work | Why |
| --- | --- | --- |
| 16 | `DepartmentTransferRequest` entity: `EmployeeId`, `CurrentAssignmentId`, `TargetPositionId`, `EffectiveDate`, `Reason`, `AssignmentChangeType`, `Status`, plus snapshots of the facts reviewed | Effective-dated approval means the request must snapshot what was reviewed — the codebase's own convention (`LeaveRequest.TotalDays`, `CompensationChangeRequest.CurrentSalary`) |
| 17 | Credential validation service: employee's `Credential` set vs the target `Position` → `PositionCompetency` requirements, **and** `IBusinessRuleEvaluationService.EvaluateAsync("…", ctx, asOf)` for `RequireCredentialType` actions | The rule engine's only consumed action type — reusable here |
| 18 | Position-vacancy validation: target `Position.Status`, current occupants, `WorkforceEstablishment` headcount ceiling | Hand-written; no generic capacity check exists |
| 19 | Cost-centre update: resolve the target position's `CostCenterId`, and decide the payroll-period boundary behaviour | Touches `PayrollRun` locking — the same `IsPayrollPeriodLockedAsync` concern leave already implements |
| 20 | Finalisation handler: close the current `EmploymentAssignment` (`Close(effectiveTo)`), open a new one (`Open(..., AssignmentChangeType.DepartmentTransfer)`), update `Employee.CurrentPositionId`/`CurrentManagerId`, possibly create an `EmploymentContract` revision, raise `EmployeeTransferredDomainEvent` | Must be reachable from **whichever** approval mechanism is chosen |
| 21 | **Future-dated execution**: nothing in HR schedules a state change for a future date. A Hangfire job would have to be written to apply approved transfers when `EffectiveDate` arrives. The platform's `WorkflowTimer` supports `delayMinutes`, not a business effective date. | **Missing capability** |
| 22 | The workflow context dictionary would need `targetOrgUnitId`, `targetJobGradeLevel`, `credentialsValid`, `vacancyAvailable`, … — each one a **new hardcoded key** in the submit handler before any admin condition can reference it | Direct consequence of §5.3 |
| 23 | Roster/attendance side effects on the effective date (open roster entries at the old unit, shift assignments, on-call) | No generic hook; hand-written |

**Estimate: ~70–90 new files, 1–2 migrations, 1 new recurring job, and a new
credential/vacancy validation service.** The generic layers contribute **routing, SLA, escalation,
delegation, and notification** — perhaps 15–20% of the work. **Everything that makes the request
"complex" is domain code that must be written by hand.**

### 24.3 What this demonstrates

The architecture's generic layer is a **routing** abstraction, not a **request** abstraction. It removes
the cost of *"who approves this, in what order, with what SLA"*. It removes none of the cost of
*"what is this request, what does it contain, what must be true about it, and what does approving it
do"*. For a trivial request (case 1) that leaves ~90% of the work; for a complex one (case 2), ~85%.

---

## 25. Generic architecture classification

Against the brief's scale:

| Option | Verdict |
| --- | --- |
| A. Generic UI only | **No** — the UI is the *least* generic layer (one hand-written page per type). |
| B. Generic Request Envelope | **No** — there is no request envelope. `WorkflowInstance` is an *approval* envelope; it carries no request data and has no FK to a request. |
| C. Generic Request + Dynamic Forms | **No** — no dynamic forms exist anywhere in HR. |
| D. Generic Request + Dynamic Data Storage | **No** — 100% typed columns for request payloads. |
| E. Generic Request + Pluggable Domain Handlers | **Partially, and only for approval outcomes** — the four `Integration/<Module>/Apply…OutcomeHandler` pairs are pluggable outcome handlers keyed on a definition-code string. But what they plug into is a *workflow*, not a *request*. |
| F. Fully metadata-driven / low-code request engine | **No** — emphatically not. |
| **G. Hybrid typed + generic architecture** | **Closest fit — with an important qualification.** |
| H. Other | See below. |

### 25.1 The precise classification

> **A strongly typed, per-request-type CQRS architecture, with a generic *approval-routing* layer
> available but adopted by only 2 of ~17 request types — and adopted through two different, coexisting
> engines.**

The "generic" axis in this system is **approval routing**, not requests. On that axis alone, mechanism C
(the platform) is a genuine **E** — versioned metadata-defined graphs, pluggable per-module start/outcome
handlers, a curated entity-type catalog, timers, delegation, templated notifications. Mechanism B is a
weaker **E** (metadata-defined linear chains, no versioning, no pluggable outcome handlers at all).

On the *request* axis the system is a pure **typed-domain architecture** — arguably the correct answer for
a clinical HR system, and consistent with the project's own structured-data-first policy in `CLAUDE.md`.

### 25.2 Why "hybrid" needs the qualification

A conventional hybrid would be *"one generic framework, with typed extensions where needed."* This system
is *"~17 independent typed verticals, over which three different approval mechanisms have been layered at
different times, none of which has been retired."* The genericity is **additive and unfinished**, not
foundational.

Is it "becoming too generic"? **No.** The opposite risk is live: the generic layers are
**under-adopted and duplicated**. Two workflow engines, two condition languages, two notification stacks,
two delegation models, two resolver vocabularies, two approval-audit shapes — plus six hardcoded chains
that use none of them.

---

## 26. Architectural strengths

Each is evidenced from the code, not assumed.

**S-1 — Domain semantics are strongly typed, end to end.**
Every request payload is a typed table with real FKs, real precision (`numeric(18,2)` salary,
`numeric(6,2)` leave days), real `NOT NULL`s, and enums stored as readable strings. Zero EAV, zero JSON
payloads. SQL reporting over request data is direct and index-backed (§15.3). This is the single most
consequential correct decision in the design.

**S-2 — The generic layer never computes business quantities.**
`WorkflowRuntimeService` and `WorkflowEngine` route and record; they never touch module tables.
`WorkflowEngine`'s doc states it explicitly (SWF-GOV-003), and the code holds to it. Leave-day counting,
balance ledgers, attendance recalculation, payroll and contract revisions all stay in HR code.

**S-3 — Rich, honest domain models.**
Private setters, static factories, guarded transitions that throw. Append-only ledgers where history
matters (`LeaveLedgerEntry`, `EmploymentAssignment`, `PrivilegeHistory`, `EmployeeDocument` versions,
`EmploymentContract` supersession). Deliberate snapshotting of facts at submission time
(`LeaveRequest.TotalDays`, `RequiresHrApproval`, `CompensationChangeRequest.CurrentSalary`,
`WorkflowInstance.ContextDataJson`) so later configuration changes never rewrite past decisions.

**S-4 — Uniform, well-factored request pipeline.**
Seven MediatR behaviours give every command the same authorization, validation, transaction, logging and
audit treatment. `IRequirePermission` is applied consistently across HR (the stricter EMR convention, per
the roadmap). `Result`/`Error` is used uniformly instead of exceptions for expected failures.

**S-5 — Exceptional in-code documentation.**
Class-level XML docs routinely explain *why*, name the alternative rejected, and flag honest scope limits
(`DepartmentHead` derivation, `IntegrationMessageLog` retry fields, the `NotificationService` /
`IWorkflowRuntime` save-semantics asymmetry, `ReportResultDto` "deliberately not a report builder"). This
is unusually high-quality and made this audit tractable.

**S-6 — The shared platform is genuinely well-built.**
Immutable published versions with instances pinned to their version; publish-time graph validation
(references, per-type completeness, reachability, automatic-cycle detection); `ActiveBusinessKey` unique
index for duplicate-trigger protection; `MaxAutomaticSteps` loop bound as defence in depth; correlation
IDs on an append-only audit trail; delegation recording actor vs effective principal; SoD self-approval
guard applied at both resolution and decision time; durable timers; templated notifications with a
declared-variable whitelist.

**S-7 — Fail-safe integration seams.**
`StartLeaveApprovalWorkflowHandler` degrades to HR's own screens (logs and returns) when no definition is
published or the manager chain is unlinked — enabling the platform can never block a leave submission.
`ApplyLeaveWorkflowOutcomeHandler` refuses to force a stale domain state and logs for reconciliation
rather than rolling back a recorded human decision.

**S-8 — One condition evaluator for two consumers.**
`RuleConditionEvaluator` is deliberately shared between workflow step conditions and business rules —
"this codebase deliberately does not build two condition systems" — and never throws on malformed input.
(Undercut by the platform having introduced a *third* condition model; see R-2.)

**S-9 — Clear audit separation.**
Transactional business activity (`AuditLog`) vs non-transactional security audit (`AuditEvent`, written on
its own DbContext so it survives rollback). Both entity docs explain the split.

---

## 27. Architectural risks

Severity: **High** = can cause data corruption, stuck business records, or a security gap.
**Medium** = maintenance/scale hazard that will bite as adoption grows. **Low** = friction.

---

**R-1 — The generic decide endpoint approves a workflow without finalising the request. (High)**

*Evidence:* `DecideWorkflowStepCommandHandler` calls `IWorkflowRuntime.DecideAsync` and saves; it performs
no module work. `my-approvals.page.ts` renders "Decide Here" on **every** pending row, ungated, alongside
its `ENTITY_DETAIL_ROUTES` link. `ApproveCompensationChangeRequestCommandHandler` requires a **running**
instance.

*Consequence:* Approving the final step of a `CompensationChangeRequest` from "My Approvals" sets
`hr.WorkflowInstances.Status = 'Approved'` while `hr.CompensationChangeRequests.Status` stays `'Pending'`,
**no `EmploymentContract` revision is created**, and the request becomes permanently unfixable through the
API (the module handler now fails `Workflow.NotConfigured`/`Workflow.NotRunning`). Only a DB edit
recovers it. The same trap awaits every future mechanism-B consumer.

*Files:* `Features/Hr/Workflows/Runtime/Commands/DecideWorkflowStep/DecideWorkflowStepCommandHandler.cs`,
`frontend/his-hr/src/app/my-approvals/my-approvals.page.ts`.

---

**R-2 — Two workflow engines, two condition languages, two delegation models, two resolver
vocabularies, two notification stacks. (High)**

*Evidence:* `Entities.Hr.WorkflowDefinition` vs `Entities.Workflow.WorkflowDefinition` (same class name,
different namespaces, both mapped — hence `PlatformWorkflowDefinitions` etc. as table names, and
fully-qualified `DbSet` declarations in `IApplicationDbContext`). `RuleConditionEvaluator`'s nested
AND/OR tree with 8 operators vs `WorkflowConditionSpec(Left, Op, Right)` with 6. `hr.WorkflowDelegations`
(global, applied at decision time) vs `workflow.PlatformWorkflowDelegations` (module-scopable, applied at
task-creation time, records `OnBehalfOfId`). `WorkflowApproverSourceType{Role, SpecificUser,
ManagerHierarchy, DepartmentHead}` vs `WorkflowResolverTypes{SpecificUser, Role, Initiator, ContextUser,
DirectManager}`. `hr.Notifications` vs `workflow.WorkflowNotifications`.

*Consequence:* A delegation set up in `/hr/my-approvals` does **not** redirect platform leave tasks, and a
delegation set up in `/workflow/delegations` does **not** redirect HR compensation steps. A manager must
configure delegation twice and must check two inboxes in two Angular apps. Every future engine feature
must be decided twice or diverge further.

---

**R-3 — Approval history is fragmented across three incompatible schemes. (High)**

*Evidence:* six `*Approval` tables with `*ApprovalStage` enums (mechanism A), `WorkflowStepDecision`
(B), `WorkflowApprovalDecision` + `WorkflowAuditEvent` (C).

*Consequence:* No query can answer "show every approval decision this manager made last quarter" or
"average approval turnaround by request type". Compliance/audit reporting across HR approvals requires a
hand-written UNION over three shapes, one of which (A) has six variants. A future consolidation is a data
migration, not a refactor.

---

**R-4 — `ListPendingApprovalsAsync` is an unbounded scan with a per-row N+1. (Medium, becomes High on adoption)**

*Evidence:* the method materialises every `Pending`/`Escalated` step instance system-wide with no
approver predicate, then calls `IsEligibleApproverAsync` per row, which itself issues 1–4 DB queries
(role membership, manager-chain walk, department-head resolution, delegation lookup).
`EvaluateSlaBreachesAsync` has the same materialise-then-filter shape, with an in-code justification
(SQLite in the test fixture) and an explicit acknowledgement of the scale.

*Consequence:* Harmless with one consumer. Onboarding leave + overtime + attendance + expenses onto
mechanism B would make "My Approvals" O(all pending steps × queries) on every page load. The platform's
`WorkflowTasks(AssigneeId, Status)` index shows the correct shape.

---

**R-5 — Hardcoded workflow context keys silently disable admin-authored conditions. (Medium)**

*Evidence:* `SubmitCompensationChangeRequestCommandHandler` builds a 4-key dictionary;
`StartLeaveApprovalWorkflowHandler` a 3-key one. `RuleConditionEvaluator` treats an unknown `field` as
"did not match" and never errors; malformed JSON likewise returns `false`.

*Consequence:* An admin who writes a condition on `EffectiveDate` or `ChangeType` gets a condition that
**never fires**, with no error, no warning, and no log line. There is no schema, no field catalog, and no
validation of `ConditionJson` against the context a workflow will actually receive.

---

**R-6 — `WorkflowInstance.EntityType` / `EntityId` is an unconstrained polymorphic pointer. (Medium)**

*Evidence:* `EntityType varchar(100)` free text (no catalog, unlike the platform's `WorkflowEntityTypes`);
`EntityId uuid` with no FK; the value is a string literal at the single call site. The platform has the
same shape (`SourceEntityId varchar(100)`), but at least validates `EntityType` against a catalog at
definition-creation time.

*Consequence:* Nothing prevents orphaned instances, typo'd entity types, or a deleted request leaving a
live instance. Nothing enumerates which entity types are workflow-capable.

---

**R-7 — Mechanism B has no definition versioning, and running instances reference mutable-by-recreation definitions. (Medium)**

*Evidence:* `WorkflowDefinition.Activate()` freezes steps (`AddStep`/`RemoveStep` throw when `IsActive`),
and the documented change procedure is "deactivate and create a new definition with the same `Key`".
`WorkflowInstance` stores `WorkflowDefinitionId`, and `WorkflowStepInstance` snapshots only `StepOrder`.
`AdvanceAsync` re-reads `WorkflowStepDefinitions` for `instance.WorkflowDefinitionId` on **every**
decision.

*Consequence:* Old instances keep working (they point at the deactivated definition row, which is not
deleted) — but there is no version number, no publish audit, and no way to answer "which version of the
chain approved this?" The platform solves this properly with `WorkflowDefinitionVersion`; mechanism B
does not.

---

**R-8 — HR's own generic engine is unseeded, so its one consumer fails closed on a fresh database. (Medium)**

*Evidence:* `WorkflowDefinitionSeeder` seeds **platform** definitions only. `StartAsync` returns
`Workflow.NotConfigured`, and `SubmitCompensationChangeRequestCommandHandler` runs inside
`TransactionBehavior`, so the whole submit rolls back.

*Consequence:* On any fresh environment, compensation change requests cannot be submitted until an admin
manually creates a definition, adds steps, and activates it. The entity doc calls this intentional; it is
still an undocumented-to-the-operator deployment step with a confusing failure mode.

---

**R-9 — Rejecting or cancelling a leave request does not appear to release the reserved balance. (Medium — needs confirmation)**

*Evidence:* `CreateLeaveRequestCommandHandler` posts a `LeaveLedgerEntryType.Reservation` at creation.
`ApproveLeaveRequestCommandHandler` posts a `Consumption` on final approval. No reversal posting was found
in `RejectLeaveRequestCommandHandler` or `CancelLeaveRequestCommandHandler` during this inspection.

*Consequence, if confirmed:* rejected and cancelled requests would leave the reservation on the ledger,
permanently depressing `LeaveBalance.RemainingBalance`. **Flagged as requiring verification rather than
asserted** — this audit did not read those two handlers line by line, and no test covers the case
(§30.2).

---

**R-10 — Permission bypass by direct handler instantiation. (Medium)**

*Evidence:* `EssCreateMyLeaveRequestCommandHandler` does
`new CreateLeaveRequestCommandHandler(unitOfWork, dbContext).Handle(command, ct)`.
`ApplyLeaveWorkflowOutcomeHandler` does `new ApproveLeaveRequestCommandHandler(...)` /
`new RejectLeaveRequestCommandHandler(...)`. Both are deliberate and documented (ESS users must not need
`hr:leave-requests:write`; a deciding manager must not need it either).

*Consequence:* `AuthorizationBehavior`, `ValidationBehavior`, `TransactionBehavior` and
`AuditLoggingBehavior` are **all skipped** for the inner command. The inner handler's own guards still
run, but no `AuditLog` row is written for the approval, and the constructor signature of those handlers is
now a de-facto public API — adding a dependency to `ApproveLeaveRequestCommandHandler` breaks two
unrelated call sites at compile time.

---

**R-11 — Transfer and promotion have no approval path at all. (Medium)**

*Evidence:* `TransferEmployeeCommand` / `PromoteEmployeeCommand` mutate `EmploymentAssignment`,
`Employee.CurrentPositionId` and (for promotion) the contract **immediately**, gated only by a permission
check. `WorkflowEntityTypes` seeds an `("hr", "EmployeeTransfer", "Employee Transfer")` catalog row — a
placeholder with **no definition, no request entity, and no integration handler**.

*Consequence:* The two highest-impact HR org changes bypass maker–checker entirely, while lower-impact
ones (leave, overtime) are approved. The seeded catalog row implies a capability that does not exist.

---

**R-12 — Frontend/backend enum agreement is maintained by hand. (Medium)**

*Evidence:* `my-approvals.models.ts`: *"`value` must match `GreenLand.Domain.Entities.Hr.WorkflowStepDecisionType`
exactly — sent as an integer (no string converter is configured)."* `workflow-definitions.models.ts`
repeats this for `WorkflowApprovalMode`, `WorkflowApproverSourceType`, `WorkflowStepConditionEffect`.
Meanwhile the *database* stores these enums as strings.

*Consequence:* Three representations of the same enum (C# member, DB string, wire integer) kept in sync by
comment. Reordering an enum member silently changes wire behaviour with no compile error on either side.

---

**R-13 — The condition editor flattens nested condition groups. (Low, but data-losing)**

*Evidence:* `rule-condition.util.ts` exposes a single leaf; `parseConditionJson` returns
`emptyConditionForm()` on any nested `{op, conditions}` group, with the comment *"neither is editable by
this single-leaf form"*.

*Consequence:* Opening an API-authored nested rule in the UI shows an empty condition; saving overwrites
the nested tree with the empty form (or `ALWAYS_TRUE_CONDITION_JSON`). Silent data loss.

---

**R-14 — `IInboxGuard` is declared and never called. (Low)**

*Evidence:* `Common/Integration/IInboxGuard.cs` documents inbound idempotency (spec §40.2). Zero call
sites in the solution.

*Consequence:* Dead abstraction implying a guarantee that does not exist. Harmless today (everything is
in-process), a real gap the moment a transport is introduced.

---

**R-15 — Report paging happens in memory after full materialisation. (Low → Medium at scale)**

*Evidence:* `ReportRowBuilder.Paginate` does `data.ToList()` then `Skip`/`Take`.

*Consequence:* Every report loads its entire result set before returning one page.

---

**R-16 — `BusinessRuleDefinition` is 85% unconsumed. (Low)**

*Evidence:* full CRUD, an admin screen, effective dating, versioning, priority ordering — and
`IBusinessRuleEvaluationService`'s own doc: *"This pass only implements real consumption of the
`RequireCredentialType` action type … other action types can be stored but nothing evaluates them yet."*
`ActionsJson` is an untyped `[{actionType, value}]` array with no allow-list.

*Consequence:* An admin can author a rule with any `actionType` string, activate it, see it stored — and
it silently does nothing. Matches the memory note *"unused admin screens/tables = likely bugs"*.

---

**R-17 — HR raises no submission events for 8 of 9 request types. (Low)**

*Evidence:* only `LeaveRequest.SubmitForApproval` raises a domain event. Overtime, shift swap, attendance
correction, expense claim, privilege, requisition, loan and compensation raise none.

*Consequence:* Onboarding any of them onto the platform requires first adding a domain event and a
dispatch point — the pattern exists but must be repeated per type.

---

**R-18 — Notification bodies are string literals at call sites. (Low)**

*Evidence:* `ApproveLeaveRequestCommandHandler` interpolates `$"Your leave request from {StartDate:yyyy-MM-dd} …"`.
No template table, no localisation — while the *platform* has published, whitelisted, versioned templates.

*Consequence:* HR notifications cannot be localised or edited without a deployment, in a system whose
frontend is fully bilingual (Ar/En with RTL).

---

### Risks explicitly checked for and **not** found

Excessive JSON payloads · EAV complexity in request data · missing FKs on request payloads · weak
payload type safety · business logic hidden in metadata · generic rule engine used for core business
rules · reflection-heavy handler dispatch · large `switch` statements over request types · domain
behaviour leaking into the UI · a request-system "God module".

The generic layers are **too small and too under-adopted** to have produced any of these.

---

## 28. Generic vs domain boundary assessment

The principle: *"Genericize repeated infrastructure. Keep important domain semantics strongly typed."*

### 28.1 Scorecard

| Concern | Should be generic? | Is it? | Assessment |
| --- | --- | --- | --- |
| Request envelope | Yes | **No** | Every request type re-implements Draft→Pending→Approved/Rejected/Cancelled, `RejectionReason`, `CancelledReason`, `CurrentStage`. ~17 near-identical shapes. **Missed genericisation.** |
| Request lifecycle | Yes | **No** | 13 distinct status enums with overlapping semantics and different numeric bases (some `= 1`, some implicit `0`). |
| Forms | Yes, for simple requests | **No** | Hand-written per page. Correct for clinical/complex forms; expensive for simple ones. |
| Attachments | Yes | **Partially** | `EmployeeDocument` is a good generic store, but request→document linkage is one nullable FK on `LeaveRequest` plus an unconstrained `RelatedEntityType`/`RelatedEntityId` pair. **Not a generic request-attachment capability.** |
| Comments | Yes | **No** | Only `HrTicket` and platform tasks have threads. |
| History | Yes | **No** | Three incompatible schemes (R-3). |
| Common UI (lists, tables, paging) | Yes | **Partially** | `DataTableComponent` + `PagedResult`/`CursorPagedResult` are genuinely shared; the pages around them are not. |
| Approval routing | Yes | **Yes, twice** | Both engines are real and reasonable. The duplication is the problem, not the abstraction. |
| SLA / escalation | Yes | **Yes, twice** | HR: `SlaHours` + 15-min Hangfire job. Platform: durable timers + 30-s hosted service with reminders and escalation targets. |
| Delegation | Yes | **Yes, twice** | Different semantics (R-2). |
| Notification | Yes | **Yes, twice** | HR's has no templates; the platform's does (R-2, R-18). |
| Workflow integration | Yes | **Yes** | The `Integration/<Module>/Start…` + `Apply…Outcome` pair is a clean, testable seam. |
| **Leave calculations** | **No** | **Correctly typed** | `LeaveWorkingDaysCalculator`, `LeavePolicyMatcher`, `LeaveLedgerPoster`, `LeaveBalance`, `LeaveLedgerEntry`. |
| **Attendance** | **No** | **Correctly typed** | `AttendanceCalculator`, `AttendanceRecalculationRunner`, `AttendanceRecord`. |
| **Overtime** | **No** | **Correctly typed** | `RequestedHours` / `ValidatedActualMinutes` as real numerics; validated against attendance. |
| **Shift feasibility** | **No** | **Correctly typed** | `RosterConflictDetector`, `RosterRequirement`, `RosterConflict`. |
| **Transfer** | **No** | **Correctly typed** (but unapproved — R-11) | `EmploymentAssignment` effective-dated ledger + `AssignmentChangeType`. |
| **Payroll** | **No** | **Correctly typed** | `PayrollCalculationRunner`, `PayrollComponent`, `Payslip`, `PayrollJournalEntry`. |
| **Position changes** | **No** | **Correctly typed** | `Position`, `WorkforceEstablishment`, `PositionCompetency`. |
| **Loans** | **No** | **Correctly typed** | `Principal`, `InterestRate`, `MonthlyInstallment`, `Balance` as `numeric`. |
| **Resignation / offboarding** | **No** | **Correctly typed** | `OffboardingCase`, `OffboardingClearance`, `FinalSettlementCalculator`. |
| **Contract changes** | **No** | **Correctly typed** | Versioned `EmploymentContract` with supersession. |

### 28.2 Verdict

**The second half of the principle is followed rigorously. The first half is followed only for approval
routing, and there it is followed twice.**

Domain semantics are exactly where they should be: strongly typed, in HR, computed by named services,
persisted in constrained columns and append-only ledgers. **Not one HR business quantity has leaked into
a generic structure.** That is the hard half, and it is right.

The repeated *infrastructure* — envelope, lifecycle, history, comments, attachments — has **not** been
genericised, and the infrastructure that *has* (routing, SLA, delegation, notification) has been built
twice. So the system sits **below** the principle on generic infrastructure and **on** it for domain
logic:

```text
                 too generic
                      ▲
                      │
  domain logic ───────┼──────────  ● correctly typed (§14, §28.1 lower block)
                      │
  approval routing ───┼───── ●●    two engines, both reasonable, duplicated
                      │
  envelope/history ───┼─ ●         not genericised at all; 17 copies
  /comments/attach    │
                      ▼
                 too duplicated
```

---

## 29. Complexity / technical debt hotspots

| Component | File | LOC | Responsibility | Complexity | Risk | Reason |
| --- | --- | --- | --- | --- | --- | --- |
| `WorkflowRuntimeService` | `Features/Hr/Workflows/Runtime/WorkflowRuntimeService.cs` | 546 | Start / decide / cancel / reassign / delegate / list pending / SLA sweep / approver resolution — **8 public responsibilities in one class** | **High** | **High** | The `AdvanceAsync` loop mixes condition evaluation, three auto-outcomes, SLA computation and instance mutation. `ListPendingApprovalsAsync` and `EvaluateSlaBreachesAsync` both scan globally (R-4). Only one consumer, so it is under-exercised. |
| `WorkflowEngine` | `Features/Workflow/Engine/WorkflowEngine.cs` | 627 | Step execution, decision aggregation (Any/All/Quorum), task creation, notification dispatch, condition evaluation, resolver switch, terminal handling | **High** | Medium | Largest single class in either engine; a `MaxAutomaticSteps = 100` bound guards against mis-published graphs. Well tested (7 test classes), which materially lowers the risk. |
| `ess.page.ts` | `frontend/his-hr/src/app/ess/ess.page.ts` | **1844** | 17 hard-coded self-service tabs in one standalone component | **High** | Medium | Every new employee-facing request type grows it. No sub-components; the entire employee self-service surface is one file. Paired with `ess.service.ts` (285 lines) and 44 backend `Ess*` command/query files. |
| `CreateLeaveRequestCommandHandler` | `Features/Hr/LeaveRequests/Commands/CreateLeaveRequest/` | ~150 | 14 sequential business rules + policy matching + working-day counting + balance reservation + submission | **Medium-High** | Medium | The most rule-dense handler in HR. Every rule is a hardcoded `if` over `LeavePolicy` columns. Correct and readable, but the template every future request type will copy. |
| `IApplicationDbContext` | `Common/Interfaces/IApplicationDbContext.cs` | ~620 | **324 `DbSet` declarations** | **Medium** | Medium | A single interface every feature depends on; every new entity edits it and `ApplicationDbContext`. Requires fully-qualified type names for the 6 HR/Workflow name collisions. A guaranteed merge-conflict point across concurrent work. |
| `ApplicationDbContextModelSnapshot` | `Persistence/Migrations/` | very large | EF model snapshot | n/a | **High** | Known hazard (project memory: *"after merging others' migrations, run an empty MergeProbe migration"* — duplicate DDL once crash-looped production). 107 migrations, multiple concurrent feature branches. |
| `ApplyLeaveWorkflowOutcomeHandler` | `Features/Workflow/Integration/HrLeave/` | ~150 | Cross-module outcome application | **Medium** | **High** | Directly `new`s two HR handlers (R-10); swallows all exceptions with a "reconcile manually" log; resolves the approver employee through a two-step fallback. The only cross-module write path in HR, and its failures are silent to the user. |
| `hr-nav.component.ts` | `frontend/his-hr/src/app/shared/` | ~460 | 16 nav groups, ~97 permission-gated links | **Medium** | Low | Edited by every new feature; pure markup but a constant merge point. |
| `IdentitySeeder.cs` | `Persistence/Seed/` | ~470 | The whole permission catalog (246+ codes) and role grants | **Medium** | **High** | Documented production incident: growth to 246 codes pushed the Administrator JWT past nginx's 8 k header buffer → every admin call returned 400. Hotfixed by raising `large_client_header_buffers` to 32 k. **The structural fix (server-side permission lookup) is still outstanding.** Every new request type adds ≥2 codes. |
| `my-approvals.page.ts` | `frontend/his-hr/src/app/my-approvals/` | 248 | Cross-entity approvals inbox | Low | **High** | Small, but hosts R-1. Also the only screen that must know about every workflow-capable entity type, via a hardcoded map. |

---

## 30. Current test coverage

### 30.1 What exists

**Domain tests** — `backend/tests/GreenLand.Domain.Tests/Entities/Hr/`: 48 test classes, one per
state-machine-bearing entity (`CompensationChangeRequestTests`, `ExpenseClaimTests`, `PayrollRunTests`,
`HrTicketTests`, `EmployeeTests`, `OffboardingCaseTests`, …). `Entities/Workflow/`:
`WorkflowDefinitionVersionTests`, `WorkflowInstanceTests`, `WorkflowTaskTests`.

**Application tests** — SQLite in-memory fixture (`SqliteInMemoryFixture`) against a real
`ApplicationDbContext`.

| Area | Test class | Cases |
| --- | --- | --- |
| Mechanism B end-to-end | `Features/Hr/CompensationManagement/CompensationWorkflowRetrofitTests` | `BelowThreshold_AutoSkipsFinance_ApprovedAfterOnlyHrDecision`, `AboveThreshold_RequiresBothHrAndFinanceDecisions`, `Submit_WithNoActiveWorkflowDefinition_FailsWithWorkflowNotConfigured` |
| Maker–checker | `Features/Hr/Workflows/WorkflowMakerCheckerTests` | `Requester_TriesToApproveOwnRequest_IsRejectedAsIneligible`, `GenuineDifferentApprover_CanStillApprove` |
| SLA escalation | `Features/Hr/Workflows/WorkflowEscalationNotificationTests` | `OverdueStep_IsEscalatedAndNotifiesEligibleApproverAndAdministrators`, `NoEscalatedSteps_NotifiesNobody` |
| Leave finalisation guard | `Features/Hr/LeaveRequests/ApproveLeaveRequestPayrollLockTests` | payroll-period locking |
| HR notifications | `Features/Hr/Notifications/NotificationServiceTests` | |
| Integration hub | `Features/Hr/Integration/IntegrationHubEventHandlerTests` | |
| Platform: publish validation | `Features/Workflow/PublishWorkflowDefinitionCommandHandlerTests` | valid draft, previous version deprecated, unknown reference fails, automatic cycle fails |
| Platform: execution | `Features/Workflow/StartWorkflowCommandHandlerTests` | sequential chain start→completion, **duplicate business key returns the existing instance**, rejection terminal, **stale second decision returns Conflict**, non-assignee forbidden, condition routing both branches, unpublished definition fails |
| Platform: policies + SoD | `Features/Workflow/ApprovalPolicyTests` | All approves/rejects, Quorum reached/unreachable, ContextUser resolver, SoD excludes requester, reassign-to-requester blocked, reassign happy path |
| Platform: delegation + timers | `Features/Workflow/DelegationAndTimerTests` | active delegation redirects and records effective principal, revoked delegation ignored, timer step suspends/resumes, SLA reminder then escalation fire, decided task cancels its timers |
| Platform: notifications | `Features/Workflow/NotificationPlatformTests` | delivery queued with snapshotted address, preference suppression, escalation overrides preference, dispatch sends and escapes HTML, failure backoff to dead-letter, published template immutable |
| **HR↔platform integration** | `Features/Workflow/HrLeaveWorkflowIntegrationTests` | `Submission_StartsDirectManagerWorkflowWithRenderedTitle`, `Submission_WithoutManagerLink_SkipsQuietly`, `ManagerApproval_TerminatesWorkflowAndOutcomeApprovesTheLeave`, `ManagerRejection_OutcomeRejectsTheLeave`, `Outcome_OnAlreadyDecidedRequest_IsNotApplied` |
| Entity-type catalog | `Features/Workflow/WorkflowEntityTypeCatalogTests` | unknown entity type fails, catalogued succeeds |

Per `docs/backend/workfloow/PROGRESS.md` the suite stood at **601 domain + 643 application** tests.

### 30.2 Coverage against the brief's checklist

| Concern | Covered? |
| --- | --- |
| Generic request creation | **n/a** — no generic request exists |
| Dynamic forms | **n/a** — none exist |
| Validation | **Thin.** No dedicated test class for `CreateLeaveRequestCommandHandler`'s 14 rules; no test class for `RuleConditionEvaluator` itself (it is exercised only indirectly, via the compensation skip condition) |
| Request lifecycle | **Good at the entity level** (48 domain test classes) |
| Handlers | **Uneven.** Excellent for the compensation retrofit and the platform; **absent** for overtime, shift swap, attendance adjustment, expense claim, privilege, requisition and loan handlers |
| Finalization | Leave (payroll lock + platform outcome) and compensation (contract revision, via the retrofit tests) are covered. **Not covered:** privilege grant, requisition publish, expense reimbursement, loan disbursement, shift-swap roster reassignment |
| Workflow integration | **Strong** — 5 end-to-end HR-leave integration tests including the stale-outcome case |
| Idempotency | **Covered for the platform** (`Handle_DuplicateBusinessKey_ReturnsExistingInstance`). **Not covered** for mechanism B's `Workflow.AlreadyRunning`, nor for the `[Idempotent]` API middleware |

### 30.3 Important missing tests (stated, not written)

1. **R-1 regression** — deciding a `CompensationChangeRequest`'s final step through
   `DecideWorkflowStepCommand` and asserting what happens to `hr.CompensationChangeRequests.Status`.
   Nothing exercises this path today.
2. **Leave ledger reversal on reject/cancel** (R-9) — no test asserts that a rejected or cancelled
   request releases its `Reservation`.
3. **`RuleConditionEvaluator` unit tests** — malformed JSON, unknown field, unknown operator, empty AND
   group, nested OR, `In` with mixed types, numeric-vs-string coercion. This class is shared by two
   engines and fails silently by design; it deserves direct tests.
4. **`ListPendingApprovalsAsync` correctness under delegation + override + role resolution combined.**
5. **Mechanism B's `Workflow.AlreadyRunning`** duplicate-start guard.
6. **Handler-level tests for the six mechanism-A approval chains** — stage advance, final-stage
   finalisation, and the maker–checker guard on each.
7. **`ApplyLeaveWorkflowOutcomeHandler`'s technical-failure path** — the `catch` that logs and continues
   is untested, and it is the only thing standing between a recorded approval and a silently unapplied
   one.

---

## 31. Real request walkthroughs

Three implemented request types, one per complexity tier, traced with real file and class names.

### 31.1 Simple — Overtime Request (mechanism A, single decision, no chain)

| Stage | Actual artefacts |
| --- | --- |
| **UI** | `frontend/his-hr/src/app/overtime/` (list + inline form) and the ESS "Overtime" tab in `ess/ess.page.ts`. Payload interface `CreateMyOvertimeRequestBody { type: number; overtimeDate: string; requestedHours: number; reason: string \| null }` |
| **API** | `POST api/v1/hr/ess/overtime-requests` (`EssController.cs:257`) or `POST api/v1/hr/overtime` |
| **Command** | `EssCreateMyOvertimeRequestCommand` → resolves the employee → `CreateOvertimeRequestCommand` |
| **Validation** | FluentValidation on shape; handler guards on employee existence and `RequestedHours > 0`; `OvertimeRequest.Create` throws on empty employee / non-positive hours |
| **Persistence** | `hr.OvertimeRequests` — `EmployeeId`, `RequestedByEmployeeId`, `Type`, `OvertimeDate date`, `RequestedHours numeric`, `Reason`, `Status = Pending`. **Created directly as `Pending`; there is no `Draft`.** |
| **Workflow boundary** | **None.** No domain event, no workflow instance, no task. |
| **Approval** | `MssApproveOvertimeRequestCommand` / `MssRejectOvertimeRequestCommand` (`Features/Hr/Mss/Approvals/`), listed by `MssListPendingOvertimeApprovalsQuery`. `OvertimeRequest.Approve(approverId, comments, approvedAt)` sets `Status = Approved` and writes `ApproverId` / `ApprovalComments` / `ApprovedAt` **inline on the request row** — no audit entity. |
| **Finalisation** | `ValidateAgainstAttendance(actualMinutes, validatedAt)` moves `Approved → Validated` and records `ValidatedActualMinutes`; the validated figure is what payroll consumes. |
| **Domain effect** | Payroll earnings via `PayrollCalculationRunner`. |

**Takeaway:** the simplest tier still required a dedicated entity, table, migration, feature folder,
controller, MSS approval pair, and Angular page. It gets **no** SLA, **no** escalation, **no**
delegation, and **no** audit trail — because those live only in the two engines it does not use.

### 31.2 Medium — Compensation Change Request (mechanism B, the only generic-envelope request)

```mermaid
sequenceDiagram
    autonumber
    participant UI as compensation-requests.page.ts
    participant API as CompensationChangeRequestsController
    participant CR as Create/Submit handlers
    participant WR as WorkflowRuntimeService
    participant EV as RuleConditionEvaluator
    participant DB as PostgreSQL (schema hr)
    participant AP as ApproveCompensationChangeRequestCommandHandler

    UI->>API: POST hr/compensation-change-requests
    API->>CR: CreateCompensationChangeRequestCommand
    CR->>DB: INSERT CompensationChangeRequests (Status=Draft, CurrentSalary snapshotted)

    UI->>API: PUT hr/compensation-change-requests/{id}/submit
    API->>CR: SubmitCompensationChangeRequestCommand
    CR->>CR: changeRequest.SubmitForApproval()  → Status=Pending
    CR->>WR: StartAsync("CompensationChangeRequest.Approval", "CompensationChangeRequest", id,<br/>employeeId, {ProposedSalary, CurrentSalary, PerformanceScore, DepartmentBudgetAmount})
    WR->>DB: SELECT active WorkflowDefinition by Key
    alt no active definition
        WR-->>CR: Failure Workflow.NotConfigured
        CR-->>API: TransactionBehavior rolls the whole submit back
    end
    WR->>DB: guard: no Running instance for (EntityType, EntityId)
    WR->>DB: INSERT WorkflowInstances (ContextDataJson = the 4 keys)
    WR->>WR: AdvanceAsync(from step 0)
    loop each step in StepOrder
        WR->>EV: Evaluate(step.ConditionJson, context)
        alt Skip / AutoApprove
            WR->>DB: INSERT WorkflowStepInstances (already resolved) → continue
        else AutoReject
            WR->>DB: INSERT rejected step; instance.Reject(...)
        else human step
            WR->>DB: INSERT WorkflowStepInstances (Pending, SlaDueAt = now + SlaHours)
            WR->>DB: instance.MoveToStep(step.Id)
        end
    end

    Note over UI,AP: Approver opens /compensation-requests/{id}  (NOT "Decide Here" — see R-1)
    UI->>API: PUT hr/compensation-change-requests/{id}/approve
    API->>AP: ApproveCompensationChangeRequestCommand
    AP->>DB: find the Running WorkflowInstance for this entity
    AP->>WR: DecideAsync(instanceId, approverId, Approved, comments)
    WR->>WR: IsEligibleApproverAsync (source resolution + delegation; requester always excluded)
    WR->>DB: INSERT WorkflowStepDecisions
    WR->>WR: quorum check vs MinApprovalsRequired, then AdvanceAsync
    WR-->>AP: WorkflowDecisionOutcome
    alt Approved
        AP->>DB: MarkApproved()
        AP->>DB: EmploymentContract.Create(BaseSalary = ProposedSalary, version+1, supersedes old, Amendment)
        AP->>DB: newContract.Activate(); oldContract.MarkSuperseded()
        AP->>DB: LinkResultingContract(newContract.Id)
    else Rejected / ReturnedForModification
        AP->>DB: MarkRejected(...) / MarkReturnedForModification(...)
    end
    AP->>DB: SaveChangesAsync  (one transaction, via TransactionBehavior)
```

Files: `Domain/Entities/Hr/CompensationChangeRequest.cs`,
`Features/Hr/CompensationManagement/Commands/{Create,Submit,Approve,Reject,Revise,Cancel}…`,
`Features/Hr/Workflows/Runtime/WorkflowRuntimeService.cs`,
`Common/Services/RuleConditionEvaluator.cs`,
`API/Controllers/Hr/CompensationChangeRequestsController.cs`,
`frontend/his-hr/src/app/compensation-requests/`.

**Takeaway:** this is what "generic" looks like at its best in this codebase — the chain, the approvers,
the quorum, the SLA and the skip condition are all data. But the payload is still a typed table, the form
is still hand-written, and the finalisation (contract revision) is still 60 lines of hand-written code in
the approve handler.

### 31.3 Complex — Leave Request (mechanism A **and** C simultaneously)

```mermaid
sequenceDiagram
    autonumber
    participant ESS as ess.page.ts (Leave tab)
    participant API as EssController
    participant CL as CreateLeaveRequestCommandHandler
    participant POL as LeavePolicyMatcher / LeaveWorkingDaysCalculator / LeaveLedgerPoster
    participant HR as PostgreSQL schema hr
    participant DEI as DispatchDomainEventsInterceptor
    participant SW as StartLeaveApprovalWorkflowHandler
    participant WE as WorkflowEngine
    participant WF as PostgreSQL schema workflow
    participant INBOX as his-workflow My Inbox
    participant AO as ApplyLeaveWorkflowOutcomeHandler
    participant AL as ApproveLeaveRequestCommandHandler

    ESS->>API: POST hr/ess/leave-requests
    API->>CL: EssCreateMyLeaveRequestCommand → CreateLeaveRequestCommand
    CL->>POL: MatchAsync(leaveType, facility, employeeType, gender, jobGradeLevel)
    CL->>CL: probation · min service · min/max days · attachment-above-days
    CL->>POL: CountWorkingDaysAsync → TotalDays
    CL->>POL: GetOrCreateBalanceAsync → projected remaining vs AllowNegativeBalance
    CL->>CL: LeaveRequest.Create() then SubmitForApproval(TotalDays, policy.RequiresHrApproval)
    Note right of CL: raises LeaveRequestSubmittedDomainEvent<br/>Status=Pending, CurrentStage=ManagerReview
    CL->>HR: INSERT LeaveRequests + LeaveLedgerEntries(Reservation)
    CL->>HR: SaveChangesAsync
    HR->>DEI: interceptor collects domain events
    DEI->>SW: DomainEventNotification<LeaveRequestSubmittedDomainEvent>

    SW->>WF: definition "hr-leave-approval" + its Published version?
    SW->>HR: employee.CurrentManagerId set AND manager has AppUserId?
    alt any pre-flight fails
        SW-->>SW: log + return  (HR's own screens remain the path)
    end
    SW->>WF: guard on ActiveBusinessKey uniqueness
    SW->>SW: WorkflowGraphParser.TryParse(StepsJson)
    SW->>WF: INSERT PlatformWorkflowInstances (CorrelationId) + WorkflowAuditEvents(WorkflowStarted)
    SW->>WE: RunAsync(instance, graph, "managerApproval")
    WE->>WF: INSERT PlatformWorkflowStepInstances + WorkflowTasks(assignee = manager AppUser, DeepLink)
    WE->>WF: INSERT WorkflowNotifications (+ Delivery) + WorkflowTimers(reminder @50%, escalation @48h)

    INBOX->>WF: POST workflow/tasks/{id}/decide  (Approved)
    WF->>WE: ApplyDecisionAsync → policy Any satisfied → step completes → Terminal "Completed"
    WE->>WF: instance terminal → raises WorkflowInstanceCompletedDomainEvent
    WF->>AO: DomainEventNotification<WorkflowInstanceCompletedDomainEvent>
    AO->>AO: DefinitionCode == "hr-leave-approval"?
    AO->>HR: LeaveRequest still Pending?  (else log "stale" and return)
    AO->>WF: latest WorkflowApprovalDecision.ActorId → Employees.AppUserId (fallback: requester's manager)
    AO->>AL: new ApproveLeaveRequestCommandHandler(...).Handle(...)   [direct new, not ISender]
    AL->>HR: payroll-period lock check
    AL->>HR: AdvanceApproval() + INSERT LeaveRequestApprovals
    AL->>HR: LeaveLedgerPoster.PostAsync(Consumption)
    AL->>HR: SaveChangesAsync
    AL->>HR: AttendanceRecalculationRunner per date StartDate..EndDate
    AL->>HR: NotificationService.NotifyAsync(LeaveApproved, sendEmail: true)   [hr.Notifications]
```

**Two things to note in this trace.**

1. **Both mechanisms run.** The platform (C) owns routing, the task, the SLA timer, the platform
   notification and the platform audit trail. HR (A) owns `CurrentStage`, `LeaveRequestApproval`, the
   ledger, the attendance recalculation and a *second* notification in `hr.Notifications`. An approving
   manager therefore generates rows in **both** notification tables and **both** audit trails.
2. **The `RequiresHrApproval` case is not handled by the platform.** The seeded graph has a single
   manager-approval step and then terminates. If the matched `LeavePolicy` set
   `RequiresHrApproval = true`, `AdvanceApproval()` moves the request from `ManagerReview` to `HrReview`
   and it stays `Pending` — but the platform instance has already reached `Completed`. The HR review stage
   must then be cleared through HR's own screens. **The two state machines are only aligned for the
   `RequiresHrApproval = false` case.** Verified from `LeaveRequest.AdvanceApproval()` +
   `WorkflowDefinitionSeeder.HrLeaveApprovalSteps`; no test covers the `true` case.

---

## 32. Architecture diagrams

All diagrams reflect the implementation as inspected.

### A. Component architecture

```mermaid
graph TB
    subgraph FE["Frontend (Nx workspace)"]
        HR_APP["his-hr<br/>97 feature folders · 172 routes<br/>one hand-written page per request type"]
        WF_APP["his-workflow<br/>inbox · instances · definitions builder<br/>delegations · notifications"]
        SHARED["his-shared<br/>PrimeNG kit · auth · http · i18n · DataTable"]
        HR_APP --> SHARED
        WF_APP --> SHARED
    end

    subgraph API["GreenLand.API"]
        HRC["Controllers/Hr — 110"]
        WFC["Controllers/Workflow — 6"]
        HOSTED["Hosted services: WorkflowTimer · WorkflowEmail · OutboxDispatcher<br/>Hangfire: WorkflowEscalationNotificationJob + 4 expiry jobs"]
    end

    subgraph APP["GreenLand.Application"]
        PIPE["MediatR behaviours<br/>Logging → Exception → Performance → Authorization →<br/>Validation → Transaction → AuditLogging"]
        HRF["Features/Hr — 98 folders<br/>typed commands · queries · handlers · validators"]
        BENG["Features/Hr/Workflows<br/>IWorkflowRuntime / WorkflowRuntimeService"]
        BRULE["Features/Hr/BusinessRules<br/>IBusinessRuleEvaluationService"]
        HNOTIF["Features/Hr/Notifications<br/>INotificationService"]
        CENG["Features/Workflow/Engine<br/>WorkflowEngine · GraphParser · GraphValidator<br/>TimerProcessor · Notifier · EmailDispatcher"]
        CINT["Features/Workflow/Integration<br/>HrLeave · InventoryAdjustment · PurchaseRequisition · PurchaseOrder"]
        RCE["Common/Services/RuleConditionEvaluator"]
    end

    subgraph DOM["GreenLand.Domain"]
        HRE["Entities/Hr — 162 classes + 160 enums"]
        WFE["Entities/Workflow — 30 files"]
        EVT["Events — ~70 domain events"]
    end

    subgraph DB["PostgreSQL"]
        SHR[("schema hr — 162 tables")]
        SWF[("schema workflow — 16 tables")]
    end

    HR_APP --> HRC
    WF_APP --> WFC
    HRC --> PIPE --> HRF
    WFC --> PIPE
    HRF --> BENG
    HRF --> BRULE
    HRF --> HNOTIF
    BENG --> RCE
    BRULE --> RCE
    HRF -. domain events .-> EVT
    EVT -. MediatR notification .-> CINT
    CINT --> CENG
    CINT -. direct new .-> HRF
    HOSTED --> CENG
    HOSTED --> BENG
    HRF --> HRE --> SHR
    CENG --> WFE --> SWF
    BENG --> SHR

    style BENG fill:#fff3cd,stroke:#856404
    style CENG fill:#d1ecf1,stroke:#0c5460
    style CINT fill:#d1ecf1,stroke:#0c5460
    style HRF fill:#d4edda,stroke:#155724
```

Green = strongly typed HR domain. Yellow = HR-local generic engine (mechanism B). Blue = shared platform
(mechanism C).

### B. Database relationships (the generic layers, and their non-relationship to requests)

```mermaid
erDiagram
    LeaveRequests ||--o{ LeaveRequestApprovals : "mechanism A audit"
    LeaveRequests }o--|| Employees : "FK Restrict"
    LeaveRequests }o--|| LeaveTypes : "FK Restrict"
    LeaveRequests }o--o| EmployeeDocuments : "AttachmentDocumentId FK"
    LeaveRequests ||--o{ LeaveLedgerEntries : "Reservation / Consumption"

    CompensationChangeRequests }o--|| Employees : "FK Restrict"
    CompensationChangeRequests }o--o| EmploymentContracts : "ResultingContractId FK"

    WorkflowDefinitions ||--o{ WorkflowStepDefinitions : "steps (Restrict)"
    WorkflowDefinitions ||--o{ WorkflowInstances : "FK Restrict"
    WorkflowInstances ||--o{ WorkflowStepInstances : "FK Restrict"
    WorkflowStepInstances ||--o{ WorkflowStepDecisions : "append-only"
    WorkflowStepInstances ||--o{ WorkflowEscalationEvents : "append-only"
    WorkflowInstances }o..o{ CompensationChangeRequests : "EntityType+EntityId - NO FK"

    PlatformWorkflowDefinitions ||--o{ WorkflowDefinitionVersions : "versions"
    WorkflowDefinitionVersions ||--o{ PlatformWorkflowInstances : "pinned version"
    PlatformWorkflowInstances ||--o{ PlatformWorkflowStepInstances : ""
    PlatformWorkflowInstances ||--o{ WorkflowAuditEvents : "append-only"
    PlatformWorkflowInstances ||--o{ WorkflowTimers : ""
    PlatformWorkflowStepInstances ||--o{ WorkflowTasks : ""
    WorkflowTasks ||--o{ WorkflowTaskComments : ""
    WorkflowTasks ||--o| WorkflowApprovalDecisions : "one per task (unique)"
    PlatformWorkflowInstances }o..o{ LeaveRequests : "SourceEntityId string - NO FK"
```

The two dotted relationships are the **only** links between an approval engine and a request, and
neither is enforced by the database.

### C. Request creation flow

```mermaid
flowchart TD
    A["User opens a request page<br/>(hand-written Angular component)"] --> B["Two fixed lookup calls<br/>(NOT a form definition)"]
    B --> C["Hand-written Reactive Form"]
    C --> D["Typed TS payload interface"]
    D --> E["POST api/v1/hr/&lt;resource&gt;"]
    E --> F["Typed Command record<br/>: ICommand&lt;Result&lt;Guid&gt;&gt;, IRequirePermission"]
    F --> G["AuthorizationBehavior<br/>IRequirePermission vs JWT claims"]
    G --> H["ValidationBehavior<br/>FluentValidation — first error only"]
    H --> I["TransactionBehavior<br/>opens a DB transaction"]
    I --> J["Command handler<br/>ALL business rules hardcoded here"]
    J --> K["Entity factory + guarded transition<br/>throws on invariant violation"]
    K --> L["INSERT into the request's OWN typed table"]
    L --> M{"Does this type raise a<br/>submission domain event?"}
    M -->|"Leave only"| N["DispatchDomainEventsInterceptor<br/>→ StartLeaveApprovalWorkflowHandler"]
    M -->|"Compensation"| O["IWorkflowRuntime.StartAsync<br/>inline, same transaction"]
    M -->|"8 other types"| P["Nothing — entity status alone"]
    N --> Q["workflow.PlatformWorkflowInstances<br/>+ WorkflowTasks + Timers + Notifications"]
    O --> R["hr.WorkflowInstances + WorkflowStepInstances"]
    P --> S["hr.&lt;Entity&gt;.Status = Pending<br/>CurrentStage = first stage"]
    Q --> T["201 Created"]
    R --> T
    S --> T

    style P fill:#f8d7da,stroke:#721c24
    style R fill:#fff3cd,stroke:#856404
    style Q fill:#d1ecf1,stroke:#0c5460
```

### D. Approval integration flow (the platform seam)

```mermaid
flowchart LR
    subgraph MOD["Source module (HR)"]
        SUB["Submit command<br/>raises a domain event"]
        FIN["Approve/Reject command handler<br/>owns ALL business effects"]
    end
    subgraph SEAM["Features/Workflow/Integration/&lt;Module&gt;"]
        ST["Start…WorkflowHandler<br/>· definition published?<br/>· approver chain resolvable?<br/>· ActiveBusinessKey duplicate?<br/>· build the start context<br/>best-effort: logs and returns on any miss"]
        OUT["Apply…OutcomeHandler<br/>· DefinitionCode filter<br/>· entity still Pending?<br/>· resolve the actor's employee<br/>· try/catch — never rolls back the decision"]
    end
    subgraph PLAT["Shared platform"]
        ENG["WorkflowEngine<br/>graph execution · Any/All/Quorum · SoD"]
        TASK["WorkflowTasks<br/>unified inbox, DeepLink"]
        TIM["WorkflowTimers<br/>SLA reminder · escalation"]
        NOT["WorkflowNotifications<br/>in-app + templated email"]
        AUD["WorkflowAuditEvents<br/>append-only, CorrelationId"]
    end
    SUB -->|"domain event"| ST --> ENG
    ENG --> TASK
    ENG --> TIM
    ENG --> NOT
    ENG --> AUD
    TASK -->|"human decides"| ENG
    ENG -->|"terminal domain event"| OUT
    OUT -->|"direct new(), not ISender"| FIN
```

### E. Generic vs domain-specific boundary

```mermaid
flowchart TB
    subgraph GEN["GENERIC INFRASTRUCTURE (what the engines own)"]
        G1["Step routing and ordering"]
        G2["Approver resolution<br/>Role · SpecificUser · ManagerHierarchy · DepartmentHead<br/>Initiator · ContextUser · DirectManager"]
        G3["Quorum / policy — Any · All · Quorum · MinApprovalsRequired"]
        G4["Conditional skip / auto-approve / auto-reject"]
        G5["SLA timers, reminders, escalation"]
        G6["Delegation"]
        G7["Decision audit trail"]
        G8["Notification dispatch"]
    end
    subgraph BND["THE SEAM"]
        B1["mechanism B: WorkflowDecisionOutcome enum<br/>returned to the module's own handler"]
        B2["mechanism C: terminal domain event<br/>→ Apply…OutcomeHandler → module handler"]
    end
    subgraph DOM["DOMAIN LOGIC (what HR owns — 100% typed)"]
        D1["Leave: policy matching · working-day counting ·<br/>balance ledger · negative-balance limits"]
        D2["Attendance: punch ingestion · calculation · recalculation"]
        D3["Overtime: hours vs validated actual minutes"]
        D4["Rostering: requirements · conflict detection · swaps"]
        D5["Compensation: contract revision + supersession"]
        D6["Payroll: components · runs · payslips · journals · locking"]
        D7["Credentialing: PSV · privileges · OPPE/FPPE"]
        D8["Positions: establishment · vacancy · competencies"]
        D9["Offboarding: clearances · final settlement"]
    end
    GEN --> BND --> DOM
    style GEN fill:#d1ecf1,stroke:#0c5460
    style DOM fill:#d4edda,stroke:#155724
    style BND fill:#fff3cd,stroke:#856404
```

### F. One real request lifecycle — Leave, both mechanisms at once

```mermaid
stateDiagram-v2
    direction LR

    state "HR domain (schema hr)" as HRD {
        [*] --> Draft
        Draft --> Pending_Manager: SubmitForApproval()
        Pending_Manager --> Pending_HR: AdvanceApproval() when RequiresHrApproval
        Pending_Manager --> Approved: AdvanceApproval() when NOT RequiresHrApproval
        Pending_HR --> Approved: AdvanceApproval()
        Pending_Manager --> Rejected: Reject(reason)
        Pending_HR --> Rejected: Reject(reason)
        Draft --> Cancelled: Cancel
        Pending_Manager --> Cancelled: Cancel
        Approved --> Cancelled: Cancel while today < StartDate
    }

    state "Platform (schema workflow)" as PL {
        [*] --> Running: StartLeaveApprovalWorkflowHandler
        Running --> Waiting: WorkflowTask created for the direct manager
        Waiting --> Completed: task Approved (policy Any) then Terminal
        Waiting --> Rejected_P: task Rejected
        Waiting --> Cancelled_P: admin cancel
    }

    Draft --> Running: LeaveRequestSubmittedDomainEvent
    Completed --> Pending_Manager: ApplyLeaveWorkflowOutcomeHandler<br/>→ ApproveLeaveRequestCommandHandler
    Rejected_P --> Pending_Manager: ApplyLeaveWorkflowOutcomeHandler<br/>→ RejectLeaveRequestCommandHandler

    note right of Pending_HR
      GAP: the seeded platform graph has ONE
      approval step and then terminates.
      When RequiresHrApproval is true the
      request lands here while the platform
      instance is already Completed — the HR
      stage must be cleared on HR's own screens.
      Untested.
    end note
```

---

## 33. File / class index

| Responsibility | File / class |
| --- | --- |
| **Mechanism B — HR-local generic approval engine** | |
| Runtime contract | `backend/src/Core/GreenLand.Application/Features/Hr/Workflows/Runtime/IWorkflowRuntime.cs` |
| Runtime implementation (546 LOC) | `…/Features/Hr/Workflows/Runtime/WorkflowRuntimeService.cs` |
| Decision outcome enum | `…/Features/Hr/Workflows/Runtime/WorkflowDecisionOutcome.cs` |
| Pending-approval DTO | `…/Features/Hr/Workflows/Runtime/PendingWorkflowApprovalDto.cs` |
| Generic decide command (**no finalisation — R-1**) | `…/Features/Hr/Workflows/Runtime/Commands/DecideWorkflowStep/DecideWorkflowStepCommandHandler.cs` |
| Reassign / delegate / revoke / SLA sweep | `…/Features/Hr/Workflows/Runtime/Commands/{ReassignWorkflowStep,DelegateWorkflowApprovals,RevokeWorkflowDelegation,EvaluateSlaBreaches}/` |
| Escalation notifier + Hangfire job | `…/Features/Hr/Workflows/Runtime/WorkflowEscalationNotifier.cs`, `…/Features/Hr/Workflows/Jobs/WorkflowEscalationNotificationJob.cs` |
| Definition CRUD | `…/Features/Hr/Workflows/Definitions/Commands/{Create,AddStep,RemoveStep,Activate,Deactivate}…` |
| Definition entity | `backend/src/Core/GreenLand.Domain/Entities/Hr/WorkflowDefinition.cs` |
| Step definition entity | `…/Entities/Hr/WorkflowStepDefinition.cs` |
| Instance entity | `…/Entities/Hr/WorkflowInstance.cs` |
| Step instance entity | `…/Entities/Hr/WorkflowStepInstance.cs` |
| Decision entity | `…/Entities/Hr/WorkflowStepDecision.cs` |
| Delegation entity | `…/Entities/Hr/WorkflowDelegation.cs` |
| Escalation event entity | `…/Entities/Hr/WorkflowEscalationEvent.cs` |
| EF configurations | `backend/src/Infrastructure/GreenLand.Persistence/Configurations/Hr/Workflow*Configuration.cs` |
| Migration | `…/Persistence/Migrations/20260825235404_AddHrWorkflowAndBusinessRuleEngine.cs` |
| API — runtime | `backend/src/Presentation/GreenLand.API/Controllers/Hr/WorkflowInstancesController.cs` |
| API — admin | `…/Controllers/Hr/WorkflowDefinitionsController.cs` |
| UI — approvals inbox (**hosts R-1**) | `frontend/his-hr/src/app/my-approvals/my-approvals.page.ts` |
| UI — definition admin | `frontend/his-hr/src/app/workflow-definitions/` |
| **Condition / rule engine** | |
| Shared condition evaluator | `backend/src/Core/GreenLand.Application/Common/Services/RuleConditionEvaluator.cs` |
| Business rule entity | `backend/src/Core/GreenLand.Domain/Entities/Hr/BusinessRuleDefinition.cs` |
| Business rule evaluation | `…/Features/Hr/BusinessRules/{IBusinessRuleEvaluationService,BusinessRuleEvaluationService,BusinessRuleActionDto}.cs` |
| Business rule API / UI | `…/Controllers/Hr/BusinessRuleDefinitionsController.cs`, `frontend/his-hr/src/app/business-rules/` |
| Single-leaf condition editor | `frontend/his-hr/src/app/shared/rule-condition.util.ts` |
| **Mechanism C — shared platform** | |
| Engine (627 LOC) | `backend/src/Core/GreenLand.Application/Features/Workflow/Engine/WorkflowEngine.cs` |
| Graph model / parser / validator | `…/Features/Workflow/Engine/{WorkflowGraph,WorkflowGraphParser,WorkflowGraphValidator}.cs` |
| Timers / notifier / email | `…/Features/Workflow/Engine/{WorkflowTimerProcessor,WorkflowNotifier,WorkflowEmailDispatcher}.cs` |
| HR leave start seam | `…/Features/Workflow/Integration/HrLeave/StartLeaveApprovalWorkflowHandler.cs` |
| HR leave outcome seam | `…/Features/Workflow/Integration/HrLeave/ApplyLeaveWorkflowOutcomeHandler.cs` |
| HR leave contract codes | `…/Features/Workflow/Integration/HrLeave/HrLeaveWorkflowCodes.cs` |
| Definition / version / instance / task / decision entities | `backend/src/Core/GreenLand.Domain/Entities/Workflow/` |
| Entity-type catalog | `…/Entities/Workflow/WorkflowEntityType.cs` |
| EF configurations | `…/Persistence/Configurations/Workflow/` (16 files) |
| Seeder (definitions + entity types) | `…/Persistence/Seed/WorkflowDefinitionSeeder.cs` |
| Migrations | `…/Migrations/2026082712{5326_AddWorkflowPlatformCore,0516_AddWorkflowTaskCollaboration}.cs`, `…131440_AddWorkflowDelegationAndTimerPayload.cs`, `…140000_AddWorkflowNotificationPlatform.cs`, `…164831_AddWorkflowEntityTypeCatalog.cs` |
| API | `backend/src/Presentation/GreenLand.API/Controllers/Workflow/` (6 controllers) |
| Hosted services | `…/GreenLand.API/Services/{WorkflowTimerHostedService,WorkflowEmailHostedService,OutboxDispatcherHostedService}.cs` |
| UI | `frontend/his-workflow/src/app/` |
| **Representative typed request — Leave** | |
| Entity + status + stage + approval | `…/Entities/Hr/{LeaveRequest,LeaveRequestStatus,LeaveRequestApprovalStage,LeaveRequestApproval}.cs` |
| Create handler (14 business rules) | `…/Features/Hr/LeaveRequests/Commands/CreateLeaveRequest/CreateLeaveRequestCommandHandler.cs` |
| Approve handler (finalisation) | `…/Features/Hr/LeaveRequests/Commands/ApproveLeaveRequest/ApproveLeaveRequestCommandHandler.cs` |
| Working-day calculator | `…/Features/Hr/LeaveRequests/LeaveWorkingDaysCalculator.cs` |
| Policy matcher | `…/Features/Hr/LeavePolicies/LeavePolicyMatcher.cs` |
| Ledger poster | `…/Features/Hr/LeaveBalances/LeaveLedgerPoster.cs` |
| ESS facade | `…/Features/Hr/Ess/Leave/EssCreateMyLeaveRequestCommand.cs` |
| API | `…/Controllers/Hr/LeaveRequestsController.cs`, `…/Controllers/Hr/EssController.cs` |
| UI | `frontend/his-hr/src/app/leave-requests/`, `frontend/his-hr/src/app/ess/ess.page.ts` |
| **Cross-cutting** | |
| DbContext interface (324 DbSets) | `backend/src/Core/GreenLand.Application/Common/Interfaces/IApplicationDbContext.cs` |
| DbContext | `backend/src/Infrastructure/GreenLand.Persistence/ApplicationDbContext.cs` |
| MediatR behaviours | `…/Application/Common/Behaviors/` (7 files) |
| Result / Error | `…/Application/Common/Models/{Result,Error,ErrorType,ResultFactory}.cs` |
| Permission marker | `…/Application/Common/Messaging/IRequirePermission.cs` |
| Domain event adapter | `…/Application/Common/Events/DomainEventNotification.cs` |
| Domain event dispatch | `…/Persistence/Interceptors/DispatchDomainEventsInterceptor.cs` |
| Outbox (Inventory-only) | `…/Application/Common/Integration/{IntegrationEvent,IIntegrationEventPublisher,OutboxDispatcher,IInboxGuard,ICorrelationContext}.cs` |
| HR notifications | `…/Application/Common/Interfaces/INotificationService.cs`, `…/Features/Hr/Notifications/NotificationService.cs` |
| HR integration hub | `…/Entities/Hr/IntegrationMessageLog.cs`, `…/Features/Hr/Integration/EventHandlers/` |
| Permission catalog + roles | `…/Persistence/Seed/IdentitySeeder.cs` |
| Report shape | `…/Features/Hr/Reports/DTOs/ReportResultDto.cs`, `…/Features/Hr/Reports/ReportRowBuilder.cs` |
| Audit entities | `…/Entities/Shared/{AuditLog,AuditEvent}.cs` |
| **Tests** | |
| Mechanism B end-to-end | `backend/tests/GreenLand.Application.Tests/Features/Hr/CompensationManagement/CompensationWorkflowRetrofitTests.cs` |
| Maker–checker | `…/Features/Hr/Workflows/WorkflowMakerCheckerTests.cs` |
| SLA escalation | `…/Features/Hr/Workflows/WorkflowEscalationNotificationTests.cs` |
| HR↔platform integration | `…/Features/Workflow/HrLeaveWorkflowIntegrationTests.cs` |
| Platform engine | `…/Features/Workflow/{StartWorkflowCommandHandler,ApprovalPolicy,DelegationAndTimer,NotificationPlatform,PublishWorkflowDefinitionCommandHandler,WorkflowEntityTypeCatalog}Tests.cs` |
| **Existing documentation** | |
| HR roadmap (3404 lines) | `docs/backend/HR/2026-08-24-hr-roadmap.md` |
| HR phases 1–7 summary | `docs/backend/HR/2026-08-24-hr-phases-1-7-summary.md` |
| HR source spec (241 sections) | `docs/backend/HR/message (2).txt` |
| Platform plan + progress | `docs/backend/workfloow/{IMPLEMENTATION_PLAN,PROGRESS}.md` |
| Global structured-data policy | `docs/global-rules/STRUCTURED_CLINICAL_DATA_ENTRY_POLICY.md` |

---

## 34. Final architecture summary

**1. How generic is the HR system today?**
On the *request* axis: **not generic at all** — 0 of ~17 request types share an envelope, a form, or a
payload store. On the *approval-routing* axis: **partially generic, twice over** — two independent
configurable engines exist, and between them they serve 2 of ~17 request types.

**2. Which parts are generic?**
Approval routing and approver resolution (`WorkflowRuntimeService`, `WorkflowEngine`); step conditions
(`RuleConditionEvaluator`, `WorkflowConditionSpec`); SLA/escalation; delegation; the platform's
notification channel with published templates; the platform's audit trail; the MediatR behaviour
pipeline; the report output shape (`ReportResultDto`); the shared UI kit (`DataTableComponent`,
`InputComponent`, layouts, pagination).

**3. Which parts are strongly typed?**
Everything else — all 162 HR entities, every request payload, every business quantity, every status
machine, every form, every list page, every command and query.

**4. Where is business logic implemented?**
In HR command handlers and named domain services (`LeavePolicyMatcher`, `LeaveWorkingDaysCalculator`,
`LeaveLedgerPoster`, `AttendanceCalculator`, `AttendanceRecalculationRunner`, `RosterConflictDetector`,
`PayrollCalculationRunner`, `FinalSettlementCalculator`), and in guarded entity transitions. **None of it
lives in metadata.**

**5. How are dynamic fields stored?**
There are no dynamic fields. JSON is used in exactly four places, all orchestration metadata
(`ConditionJson`, `ContextDataJson`, `ActionsJson`, `StepsJson`), none queried by SQL and none indexed.

**6. How easy is adding a simple request?**
Hard relative to expectation: ~45–60 new files, one migration, and edits to ~8 shared files
(`IApplicationDbContext`, `ApplicationDbContext`, `IdentitySeeder`, `app.routes.ts`,
`hr-nav.component.ts`, `ess.page.ts`, `ess.service.ts`, `EssController`). There is no configuration-only
path (§24.1).

**7. How easy is adding a complex request?**
~70–90 files plus new validation services, plus a recurring job if the effect is future-dated (a
capability that **does not exist today**). The generic layers contribute roughly 15–20% of the work
(§24.2).

**8. Is the generic architecture maintainable?**
Each engine, taken alone, yes — both are well factored, well documented and (for the platform) well
tested. **Together, no**: two engines, two condition languages, two delegation models, two notification
stacks, two resolver vocabularies and three approval-history shapes must all be maintained in parallel,
with six hardcoded chains alongside.

**9. Is the generic layer replacing domain modelling anywhere?**
**No.** This is verified and is the architecture's strongest property. `WorkflowEngine` never touches
module data by design; `WorkflowRuntimeService` reads `Employees`/`Positions`/`AppUsers` only to resolve
approvers. Every HR domain model is intact and typed.

**10. Is it ready for centralised workflow integration?**
**It is already integrated — for one entity.** The seam (`Integration/<Module>/Start…` +
`Apply…Outcome`) is proven, tested end to end, and fail-safe. What is missing is *coverage* (16 more
request types), *convergence* (mechanisms A and B still live), and four capability gaps: no
`PendingExternalApproval` state, no `CorrelationId` in HR, no outbox usage in HR, and `IInboxGuard`
uncalled.

**11. The three biggest architectural strengths**
1. **Domain semantics are strongly typed end to end** — no EAV, no JSON payloads, full referential
   integrity, direct SQL reporting.
2. **The generic layer never computes business quantities** — a boundary stated in code and honoured in
   code.
3. **The shared platform is genuinely well engineered** — immutable versioned graphs, publish-time
   validation, duplicate-trigger protection, correlation IDs, durable timers, SoD, delegation with
   effective principal, templated notifications, and a strong test suite.

**12. The three biggest architectural risks**
1. **R-1** — the generic decide endpoint approves a workflow without finalising the request, and the UI
   exposes it on every row. Reachable today; corrupts a compensation request beyond API repair.
2. **R-2** — two complete approval stacks coexist with divergent semantics, so delegation, inboxes and
   notifications are all doubled and inconsistent for the same user.
3. **R-3** — approval history is fragmented across three incompatible schemes, making cross-request
   compliance reporting impossible without a data migration.

---

## 35. Findings classification

Separated as the brief requires, so a subsequent architect can decide what — if anything — to change.
**No rewrite is recommended here, and no irreversible recommendation is made.**

### Current Fact (verified, not opinion)

* No generic request entity, request type, field definition, field value, dynamic form, or handler
  registry exists in HR.
* Request payload storage is 100% typed tables with full referential integrity.
* Three approval mechanisms coexist: 6 hardcoded chains, 1 HR-local configurable engine (1 consumer),
  1 shared platform (1 HR consumer + 3 Inventory).
* `LeaveRequest` runs on two mechanisms simultaneously.
* JSON is used in 4 places, all orchestration metadata, none SQL-queried, none indexed.
* `IWorkflowRuntime.StartAsync` has exactly one production call site.
* HR does not use the outbox; `IInboxGuard` has zero call sites.
* Transfer and promotion have no request entity and no approval step.
* `BusinessRuleDefinition` consumes only its `RequireCredentialType` action type.
* Migration `20260825235404` dropped `hr.CompensationChangeRequestApprovals` — the only chain migrated to
  mechanism B.

### Strength

S-1 typed domain semantics · S-2 engines never compute business quantities · S-3 rich domain models with
append-only ledgers and submission-time snapshots · S-4 uniform behaviour pipeline · S-5 exceptional
in-code documentation · S-6 well-built shared platform · S-7 fail-safe integration seams · S-8 one shared
condition evaluator · S-9 clean transactional/security audit separation.

### Risk

R-1 (High) generic decide performs no finalisation · R-2 (High) duplicated engines/languages/stacks ·
R-3 (High) fragmented approval history · R-4 (Medium→High) unbounded pending-approvals scan with N+1 ·
R-5 (Medium) hardcoded context keys silently disable conditions · R-6 (Medium) unconstrained polymorphic
entity pointer · R-7 (Medium) no versioning in mechanism B · R-8 (Medium) HR engine unseeded, fails
closed · R-9 (Medium, **needs confirmation**) leave reservation possibly not released on reject/cancel ·
R-10 (Medium) permission/pipeline bypass by direct handler `new` · R-11 (Medium) transfer/promotion
unapproved · R-12 (Medium) hand-maintained enum agreement across three representations · R-13 (Low)
condition editor flattens nested groups · R-14 (Low) `IInboxGuard` dead · R-15 (Low) in-memory report
paging · R-16 (Low) business rules 85% unconsumed · R-17 (Low) no submission events for 8 of 9 types ·
R-18 (Low) untemplated, unlocalised HR notifications.

### Missing Capability

* No unified "my requests" or "all pending approvals" query across request types.
* No cross-request-type reporting (turnaround, volume by type, approver workload).
* No request comment threads outside `HrTicket`.
* No multi-attachment support on any request.
* No future-dated effect execution (needed for effective-dated transfers).
* No `PendingExternalApproval` state; no `CorrelationId`/`CausationId` on HR entities.
* No deep-link metadata in mechanism B (the frontend hardcodes `ENTITY_DETAIL_ROUTES`).
* No entity-type catalog for mechanism B (the platform has one).
* No field-level old/new value auditing.
* No CSV/Excel export writer in the backend, despite `ReportColumn.Label` existing "for CSV export".
* No localisation or templating for HR notifications.

### Requires Architectural Decision

These are genuine forks with real trade-offs. Each needs an owner, not a default.

1. **Do mechanisms A, B and C converge — and onto which?** Retiring B in favour of C would remove
   R-2/R-3 at their root, but B has features C lacks (`DepartmentHead` resolution, nested AND/OR
   conditions, `ReturnedForModification` as a first-class outcome) and C has features B lacks (versioning,
   quorum policies, timers, templates, entity-type catalog, deep links). Keeping both permanently is also
   a legitimate decision — it just needs to be a decision.
2. **Should a generic request *envelope* be introduced** (shared status vocabulary, comments,
   attachments, history) **while keeping typed payload tables?** This is the "genericize repeated
   infrastructure, keep domain typed" half that is currently unmet (§28). It would address several
   Missing Capabilities without touching domain modelling — but it is a 17-table migration.
3. **Should transfer and promotion become approvable requests?** (R-11.) They are the highest-impact
   org changes and currently bypass maker–checker; making them requests requires the future-dated
   execution capability that does not exist.
4. **Should `RuleConditionEvaluator` gain a declared context schema per workflow key**, so conditions can
   be validated at authoring time instead of failing silently? (R-5.)
5. **Should permissions leave the JWT?** The 246-code catalog already caused a production 400 incident,
   hotfixed by raising nginx's header buffer to 32 k. Every new request type adds ≥2 codes. The
   structural fix (server-side cached lookup + an `/auth/me`-style endpoint) is documented as outstanding
   in `docs/backend/workfloow/PROGRESS.md`.
6. **Should `BusinessRuleDefinition` gain more consumed action types, or be scoped down** to what it
   actually does? (R-16.) An admin screen that stores rules which never fire is a correctness hazard
   either way.
7. **Should `ess.page.ts` (1844 lines, 17 tabs) be decomposed** before the next self-service request type
   is added?

### Immediate verification recommended (not changes — checks)

* **R-1**: reproduce "Decide Here" on a `CompensationChangeRequest`'s final step and confirm the
  divergence between `hr.WorkflowInstances.Status` and `hr.CompensationChangeRequests.Status`.
* **R-9**: read `RejectLeaveRequestCommandHandler` and `CancelLeaveRequestCommandHandler` and confirm
  whether a ledger reversal is posted.
* **§31.3 gap**: confirm the behaviour of a leave request whose matched policy has
  `RequiresHrApproval = true` while the platform workflow is enabled.

---

*End of document. Compiled from source inspection on 2026-08-28. No source file was modified in the
production of this report.*
