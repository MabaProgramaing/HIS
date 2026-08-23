# EMR Build — Progress Tracker

Master execution log for the EMR subsystem build, driven by
`docs/backend/EMR/MASTER_EMR_ENGINEERING_SPECIFICATION_AND_EXECUTION_RUNBOOK.md`
(identical copy in `docs/frontend/his-emr/`).

This file is the single source of truth for where the build stands. Update it after
every meaningful unit of work (not every file — every completed slice). If a session
is interrupted, resume by reading this file top to bottom, then jump to the first
`IN PROGRESS` or `NOT STARTED` item.

Working rules for this effort: full autonomy, no stopping between tasks, real
verification (build + test + push) before marking anything done, docs in English,
commit after each completed vertical slice. See working-rules memory for full detail.

---

## Phase Status Overview

| Phase | Name | Status |
|---|---|---|
| 0 | Existing System Discovery | ✅ DONE |
| 1 | EMR Domain Blueprint | ✅ DONE |
| 2 | Patient Clinical Foundation | 🔵 IN PROGRESS |
| 3 | Patient Chart UI | ⬜ NOT STARTED |
| 4 | Anatomical Body Mapping | ⬜ NOT STARTED |
| 5 | Clinical Documentation | ⬜ NOT STARTED |
| 6 | Allergies, Vitals, Assessments | ⬜ NOT STARTED |
| 7 | Orders and Results | ⬜ NOT STARTED |
| 8 | Medications | ⬜ NOT STARTED |
| 9 | Nursing | ⬜ NOT STARTED |
| 10 | Outpatient Complete Workflow | ⬜ NOT STARTED |
| 11 | Inpatient Workflow | ⬜ NOT STARTED |
| 12 | Emergency Workflow | ⬜ NOT STARTED |
| 13 | Surgery and Procedures | ⬜ NOT STARTED |
| 14 | Referrals / Consultations / Follow-Up | ⬜ NOT STARTED |
| 15 | Documents and Clinical Assets | ⬜ NOT STARTED |
| 16 | Specialty Extensions | ⬜ NOT STARTED |
| 17 | Clinical Decision Support | ⬜ NOT STARTED |
| 18 | Interoperability | ⬜ NOT STARTED |
| 19 | Security Hardening | ⬜ NOT STARTED |
| 20 | Performance Engineering | ⬜ NOT STARTED |
| 21 | End-to-End Clinical Testing | ⬜ NOT STARTED |
| 22 | Production Readiness | ⬜ NOT STARTED |

Deliverables for phases 0–1: `PHASE_0_DISCOVERY.md`, `PHASE_1_BLUEPRINT.md` (this folder).

---

## Current Focus

**Phase 2 backend — DONE except the EF migration (blocked, see below). Phase 3 frontend — starting.**

Phase 2 backend delivered:
1. `Entities/Emr/*`: `Patient`, `Encounter`, `Problem`, `Diagnosis`, `PastMedicalHistoryEntry`,
   `FamilyHistoryEntry`, `SocialHistoryEntry`, `ClinicalTimelineEvent` + 11 enums +
   `ValueObjects/ClinicalCode.cs` + 12 domain events.
2. `Configurations/Emr/*` (8 files, `emr` schema) + `IApplicationDbContext`/`ApplicationDbContext`
   updated with the 8 new DbSets.
3. `Features/Emr/{Patients,Encounters,Problems,Diagnoses,MedicalHistory,Timeline}/` — commands,
   validators, handlers, queries, DTOs, specifications, and domain-event handlers that populate
   `ClinicalTimelineEvent` (`ClinicalTimelineEventTypes` constants in `Common/Constants/`).
4. 11 `emr:*` permission codes seeded in `IdentitySeeder.cs` alongside the existing `module:emr` gate.
5. `Controllers/Emr/{Patients,Encounters,Problems,Diagnoses,MedicalHistory,Timeline}Controller.cs`.
6. Tests: 20 new Domain tests (`tests/GreenLand.Domain.Tests/Entities/Emr/`), 8 new Application
   tests (`tests/GreenLand.Application.Tests/Features/Emr/`) — all green. Full-solution build green.

**Blocked**: `dotnet ef migrations add` for the new `emr` schema — held per coordination with a
concurrent session (`greenland-his-dc`) that is mid-way through its own `AddSessions` migration on
the same `ApplicationDbContext`/`ModelSnapshot.cs`. Agreed: they land theirs first and ping this
session; only then do I generate the EMR migration (avoids two concurrent `migrations add` runs
diffing off a stale snapshot). Everything else in Phase 2 backend does not require the DB to exist,
so it proceeded and is verified by build + unit tests. Real end-to-end (API-against-real-Postgres)
verification is deferred until the migration exists and both migrations are applied together.

Gate before Phase 3 UI work ships as "done": migration applied, full solution build+test green,
Patient→Encounter→Problem/Diagnosis→Timeline flow verified against a real running API + Postgres
(not just unit tests), per working-rules real-verification requirement. UI can be built against the
now-stable API contract in the meantime, but won't be marked verified until that live pass runs.

---

## Completed Work Log

### 2026-08-23 — Phase 0: Existing System Discovery
- Read both master spec docs in full (3950 lines each, identical content).
- Backend architecture mapped via Explore agent: Clean Architecture (Domain/Application/
  Persistence/Infrastructure/Identity/API), CQRS+MediatR, Result pattern, PostgreSQL/Npgsql,
  schema-per-module, FluentValidation, permission-code authorization via `IRequirePermission`
  + `AuthorizationBehavior`, generic repository + UoW, Serilog + OpenTelemetry, xUnit + SQLite
  in-memory tests. No clinical entities exist; `module:emr` permission already seeded.
- Frontend architecture mapped via Explore agent: Nx monorepo, Angular 22 standalone + signals,
  hand-rolled UI kit in `his-shared` (button/input/data-table/toast/confirm-dialog), `ApiClient`
  + interceptor chain, JWT-in-memory + httpOnly refresh cookie + CSRF cookie auth, permission
  guards. `his-emr` app already scaffolded (routing/auth/layout wired) but contains only a
  placeholder home page — zero clinical UI exists. No i18n/RTL infra exists yet.
- Deliverable written: `PHASE_0_DISCOVERY.md`.

### 2026-08-23 — Phase 1: EMR Domain Blueprint
- Deliverable written: `PHASE_1_BLUEPRINT.md` — bounded contexts, entity map, aggregate
  boundaries, command/query map, permission map, clinical record ownership model.

### 2026-08-23 — Phase 2: Patient Clinical Foundation (backend)
- Implemented the full backend vertical slice described in "Current Focus" above.
- Found another Claude Code session (`greenland-his-dc`) concurrently refactoring the auth/session
  subsystem in the same repo, touching the same `ApplicationDbContext.cs`/`IApplicationDbContext.cs`
  files. Coordinated via SendMessage: both sessions' non-migration changes proceeded independently
  (no actual file conflict — additions landed in different regions of both files), and we agreed to
  sequence `dotnet ef migrations add` calls rather than run them concurrently. Their session confirmed
  and will ping when their `AddSessions` migration + updated `ModelSnapshot.cs` are committed.
- Real verification caught a real bug before it shipped: initial MRN generation sliced the *leading*
  10 hex chars of the entity's Guid v7 `Id` — but a Guid v7's first 48 bits are a millisecond
  timestamp, so two patients created within ~256ms of each other collided on MRN. A domain unit test
  (`Create_TwoPatients_HaveDifferentMrns`) caught this on the first test run. Fixed by slicing the
  *trailing* 12 hex chars instead (inside the random/counter bits, not the timestamp). This is the
  kind of defect `git commit` without running tests would have shipped straight into a patient-safety
  path (spec §78 patient identity).
- Full solution build: green. `GreenLand.Domain.Tests` (Emr filter): 20/20 passed.
  `GreenLand.Application.Tests` (Emr filter): 8/8 passed. Full-suite run also surfaced 4 pre-existing
  failures in `Features/Auth` (`SessionManagementCommandHandlerTests`,
  `RefreshAccessTokenCommandHandlerTests`) — confirmed unrelated to this work (they belong to the
  other session's in-progress Session refactor: SQLite can't order by `DateTimeOffset`, an FK
  constraint issue, and a tracking conflict, all in code this session never touched). Left alone —
  not this session's code to fix, and touching it would step on concurrent work.

---

## Decisions Log

Architectural decisions made during the build, with rationale. Append-only.

1. **New `emr` Postgres schema**, mirroring the existing `shared`/`inventory` per-module
   schema convention. New `Configurations/Emr/*Configuration.cs`, `Entities/Emr/*`,
   `Features/Emr/<Feature>/...`, `Controllers/Emr/*Controller.cs`.
2. **Reuse `AuditableEntity`** for every EMR entity needing CreatedAt/By, soft-delete,
   optimistic concurrency — no second base-entity framework. Clinical entities that must
   never be truly overwritten (signed notes, finalized results) get explicit
   amendment/correction sub-entities on top, not a bypass of soft-delete.
2a. **EMR write commands do not call `IAuditService.RecordAsync`**, matching the confirmed
    convention: that service is reserved for security-sensitive actions (login, MFA,
    role/permission changes, session revocation) — routine entity creation (Item, AppUser, and
    now Patient/Encounter/Problem/Diagnosis) relies on `CreatedBy`/`UpdatedBy` provenance
    instead. Full "chart viewed / sensitive chart accessed" access-audit logging (spec §86) is
    a distinct, bigger feature (must hook into reads, not just writes; has retention/performance
    implications) — deliberately deferred to Phase 19 Security Hardening rather than partially
    bolted on now, so it can be designed holistically instead of creating a false sense of
    compliance.
2b. **`ClinicalTimelineEvent` is separate from `AuditEvent`/`IAuditService`** — the timeline is
    clinical history for clinicians (spec §10), the audit trail is security history for
    compliance/investigation (spec §86). They share an architectural pattern (append-only,
    domain-event-driven) but are different tables serving different audiences. Timeline rows
    are written by domain-event handlers in `Features/Emr/*/EventHandlers/`, using
    `ClinicalTimelineEventTypes` constants (`Common/Constants/ClinicalTimelineEventTypes.cs`).
3. **Reuse `ICommand`/`IQuery`/`IRequirePermission`, `IApplicationDbContext`,
   `IGenericRepository`/`IUnitOfWork`, `Result`/`Error`, `PagedResult`/`CursorPagedResult`,
   FluentValidation, the full MediatR behavior pipeline** — no parallel infra.
4. **Permission codes** follow `emr:<resource>:<verb>` (module gate `module:emr` already
   seeded in `IdentitySeeder.cs`).
5. **Frontend builds inside the existing `his-emr` Nx app**, using `his-shared`'s `ApiClient`,
   UI kit, layout components, and admin CRUD page pattern (from `his-shell/app/pages/admin/`)
   as the template for clinical list/detail screens.
6. Known pre-existing bug: `GenericRepository.Update()` after `AsNoTracking()` `GetByIdAsync`
   can double-track in the same DbContext scope (documented in Inventory tests via
   `ChangeTracker.Clear()`). EMR write handlers with complex aggregate graphs should either
   route around the generic repository (direct `IApplicationDbContext` + explicit tracking,
   as query handlers already do) or apply the same `ChangeTracker.Clear()` workaround —
   evaluate per-handler, do not silently inherit the bug into new aggregates.

---

## Blocked / Deferred Decisions (money, legal, external secrets, product scope)

None yet. Will be logged here per working-rules protocol (§1 Full Autonomy) if encountered —
documented, left unresolved, work continues elsewhere.

## Known Conflicts With Spec (documented per working-rules §17 / spec §136)

None yet.
