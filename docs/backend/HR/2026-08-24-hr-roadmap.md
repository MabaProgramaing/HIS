# Hospital HRMS — Implementation Roadmap

Date: 2026-08-24
Source spec: `docs/backend/HR/message (2).txt` (identical copy at `docs/frontend/his-hr/message (2).txt`) — a 241-section master
architecture prompt describing a complete enterprise Hospital HRMS/HCM/Clinical Workforce platform (Workday/SAP
SuccessFactors-scale). Section 240 of that spec asks for a full blueprint (domain model, DB, APIs, permissions,
workflows, notifications, audit, reports) per module; this roadmap is the execution backlog derived from it, phased
so the module can be built and verified incrementally instead of as one undifferentiated task.

At the time this roadmap was written, `his-hr` (frontend) and the HR area of the backend were both greenfield — no
HR entities, features, or controllers existed yet. Everything below is built on the existing conventions already
established by the EMR and Inventory modules (Clean Architecture, MediatR CQRS, FluentValidation, EF Core/PostgreSQL,
generic repository + UnitOfWork, `IRequirePermission`, cursor/offset pagination, Angular standalone components with
signals, the PrimeNG-based `@greenland/his-shared` UI kit).

## Phasing

Each phase is built backend-first (entities → EF config → migration → CQRS features → controller → permission seed),
verified with a real `dotnet build`/test run, then the matching frontend pages, verified with a real Angular build,
then committed and pushed. Phases are ordered by dependency — later phases assume earlier ones exist.

1. **Foundation** — Organization Management (§3: Organization/Facility/OrgUnit/CostCenter), Job Architecture (§4),
   Position Management + Workforce Establishment (§5–6), Employee Core (§7–9: Employee Master Profile, History,
   Types). Nothing else in the spec is buildable without this.
2. **Employment lifecycle setup** — Contract Management (§19), Probation (§20), Onboarding (§18), Document
   Management (§93), HR Letter Generation (§94).
3. **Recruitment/ATS** — Requisitions, Candidates, Pipeline, Interviews, Offer Management, Pre-Employment (§10–17).
4. **Credentialing & Clinical Privileging** — Credentials, Primary Source Verification, Expiry Engine, Clinical
   Privileging, OPPE, FPPE, Competency Management (§21–31). Hospital-specific and non-negotiable per §238.
5. **Attendance & Time** — Raw Attendance, Attendance Engine, Adjustments, Shift Management, Biometric device
   abstraction (§32–36, §134).
6. **Rostering** — Advanced E-Rostering, Roster Requirements/Rules/Conflict Detection/Lifecycle, Shift Marketplace,
   On-Call, Call-Back, Overtime, Safe Staffing (§37–45).
7. **Leave & Absence** — Leave types, Policy Engine, Balances/Ledger, Absence Management (§46–49).
8. **Payroll Engine** — Earnings, Deductions, Formula Engine, Processing lifecycle, Payslips, Bank Payment,
   Accounting Integration (§50–58). Business-record immutability (§128) applies from day one here.
9. **Compensation & Benefits** — Salary Structures, Compensation Management, Benefits, Insurance, Loans/Advances,
   Expenses/Claims (§59–64).
10. **Performance & Talent** — Performance Management, Goals/KPI, Calibration, PIP, Training/LMS, Training Matrix,
    Career Development, Succession Planning, Talent Management, Promotions, Transfers (§65–78).
11. **Employee Relations & Occupational Health** — Case Management, Disciplinary, Grievance, Occupational Health,
    Vaccination, Exposure Incidents, Workplace Safety (§79–85).
12. **Workforce Planning & Analytics** — Workforce Planning, Workload-Based Staffing, Headcount Budgeting, Workforce
    Costing, Reporting, Executive/Clinical/Payroll Dashboards, Predictive Analytics (§86–89, §106–119).
13. **ESS/MSS & Service Desk** — Employee/Manager Self-Service, HR Service Desk, Asset Assignment, Access Management
    integration (§90–96).
14. **Offboarding** — Offboarding workflow, Final Settlement, Rehire, Service Breaks (§97–99, §186–187).
15. **Cross-cutting engines** — Generic Workflow Engine, Business Rules Engine, Notification Engine, Escalation
    Engine, HR Calendar, Public Holiday Engine (§100–105). Needed by name from phase 3 onward, so the engines
    themselves get built as soon as a second consumer needs one — not deferred to the end.
16. **Security & compliance hardening** — Data Scope, Field-Level Security, Sensitive Data Segregation, Maker-Checker,
    Data Masking, Segregation of Duties, Effective-Dated Records, Business Record Immutability (§121–128, §174–184).
    Applied incrementally per module as each is built, then swept for gaps here.
17. **Integration** — HIS/EMR/Finance/Identity integration, event-driven integration, Integration Hub, API-first
    polish (§131–138).
18. **Multi-hospital & Localization** — Multi-facility policy variance, Arabic/English/RTL, configurable country
    rules (§129–130).
19. **Remaining hospital-life features** — Work Permits/Visas, Travel, Uniform, Badge, Parking, Transport, Housing,
    Canteen, Wellbeing, Surveys, Exit Interview, Turnover/Retention Analytics, Committee Management (§190–209).
20. **Advanced/optional** — AI capabilities, Roster Optimization, Predictive analytics extensions (§160–163) — spec
    marks these "optionally," built after the core platform is stable.
21. **Non-functional hardening** — Performance/scalability passes, HA/DR runbooks, observability, automated test
    suites (payroll, roster, security), admin workspace, data-quality/integration-health dashboards (§155–159,
    §218–235).

## Working conventions for this build

- New backend code lives under `Entities/Hr`, `Features/Hr/<SubModule>`, `Controllers/Hr` — mirrors `Emr`/`Inventory`.
- Every HR command/query implements `IRequirePermission` (the stricter EMR convention, not Inventory's looser one) —
  HR data includes salary, national ID, medical, and disciplinary records, so this is not optional.
- Permission codes follow `hr:<submodule>:<read|write>` (plus finer-grained codes like `hr:employees:salary:read`
  once compensation data exists), matching the existing `emr:*`/`admin:*` catalog in `IdentitySeeder`.
- Master-data entities (Organization, Facility, OrgUnit, Job, Position, CostCenter, ...) follow the existing
  Item/Warehouse pattern: soft delete + `CreatedBy`/`UpdatedBy` audit fields, Activate/Deactivate, no bespoke
  version history.
- Entities the spec explicitly calls out for historical/ledger tracking (Employee's position/salary/manager/contract
  over time, leave balances, payroll results) get dedicated append-only history/ledger entities — never destructive
  overwrites — per §8, §48, §127, §128.
- Deep, variable hierarchies (Campus/Building/Floor/Division/Department/Section/Unit/Ward/Team) are modeled as one
  self-referencing `OrgUnit` entity with an `OrgUnitType` enum rather than one table per level — avoids a rigid
  fixed-depth schema while staying faithful to §142's entity list.
- Progress notes and any escalations (money/legal/external-secret decisions) get logged as dated files in this
  directory as phases complete.

## Progress log

### 2026-08-24 — Phase 1a: Organization Management (Organization / Facility / OrgUnit / CostCenter) — done

Backend: entities, EF configs + migration (`AddHrOrganizationManagement`), full CQRS (create/update/
set-active + move for OrgUnit), controllers, permission seeds. Frontend: list + create/edit pages for
all four, wired into `his-hr` routing, `module:hr`-gated.

Verified for real, not assumed:
- `dotnet build` + `dotnet test` (154 tests) clean; migration applied to the local Postgres and the
  `hr.*` tables confirmed to exist via `psql`.
- Full CRUD + list/filter/conflict/cycle-detection exercised over real HTTP against the running API
  (login as the seeded dev admin, create/list/get/move, then cleaned up every row created).
- Frontend: `nx build`/`nx lint` clean; a real headless-Chromium (Playwright) walkthrough through the
  documented SSO dev-proxy flow (`localhost:8080`) — logged in, created an Organization, a Facility,
  and a root Org Unit through the actual forms, confirmed each appeared in its list, cleaned up after.

Bugs caught and fixed during that verification (would not have been caught by a code-only review):
1. **OrgUnit cycle-detection didn't actually reject cycles.** The visited-set guard in
   `MoveOrgUnitCommandHandler` was pre-seeded with the org unit's own id, so the exact case it was
   built to catch (parent → its own child) made the loop exit early via the "already visited" branch
   before ever reaching the check that was supposed to reject it. Rewrote the walk to check the cycle
   condition first and use a plain depth counter as the infinite-loop safety net instead.
2. **`ListFacilitiesQuery`/`ListCostCentersQuery` 500'd.** Both built the paged query as
   `.Join(...).Select(new XyzDto(...)).OrderBy(dto => dto.Name)` — EF Core can't translate an
   `ORDER BY` that references a property of an already-constructed DTO record. Fixed by ordering on
   the joined entity's raw property first, then projecting into the DTO only in the final `Select`
   (after `Skip`/`Take`) — the same shape `ListOrgUnitsQuery`'s query-syntax version already used
   correctly, and the shape `ListItemsQueryHandler`/`GetItemByIdQueryHandler` already establish
   elsewhere in the codebase.
3. **Org Units list forgot the selected facility across navigation.** Returning from the create/edit
   form (or refreshing) reset to "pick a facility," which also hid a just-created unit until the
   facility was re-selected. Fixed by round-tripping `facilityId` through the route's query params.

Non-blocking findings noted along the way, not fixed here (out of scope for this module):
- `nx test` fails for **every** frontend app in the workspace (his-emr included, not just his-hr) on a
  pre-existing `jest.config.cts` / ts-node type-resolution error (`Cannot find name 'module'`) —
  predates this work; blocks unit-test verification repo-wide until someone fixes the shared jest/ts
  config.
- Inventory's controllers (`ItemsController` and siblings) have no `[Authorize]` attribute, unlike
  every EMR/Shared/new HR controller — worth a look given HR's controllers were deliberately built
  stricter than Inventory's existing convention.
- The app shows an "Invalid PrimeUI License" badge in dev — pre-existing, unrelated to HR.

### 2026-08-24 — Phase 1b: Job Architecture, Position Management, Employee Core — done

**Phase 1 (the entire HR foundation) is now complete.** Job/JobFamily/JobGrade, WorkforceEstablishment,
Position, Employee, and the EmploymentAssignment history ledger are all built, backend and frontend.

Backend: `JobFamily`/`JobGrade` are lean lookups (Create + SetActive + List only, matching the existing
ItemCategory/UnitOfMeasure precedent for simple reference data — no Update/GetById). `Job` carries the
spec's descriptive fields (required skills/education/qualifications, working conditions, risk
classification) as plain text for now, not links to Competency/Credential catalogs that don't exist yet
— those become real relationships once Competency Management (§30) and Credentialing (§21) land.
`WorkforceEstablishment` (approved headcount plan) and `Position` (one budgeted seat, vacant/filled/
frozen/abolished) are separate entities per spec §142. Creating a `Position` enforces the approved-
headcount cap from §6 ("prevent unauthorized hiring beyond approved workforce establishment"). `Employee`
keeps current position/manager/FTE on the entity for query convenience; every change is also recorded as
a closed-and-reopened `EmploymentAssignment` period (§8, §127). Hiring requires the position to be
Vacant; transferring vacates the old position and fills the new one; setting status to Terminated
auto-vacates the current position.

Frontend: Job Master Data (tabbed Job Families + Job Grades, matching Inventory's item-master-data
pattern), Jobs, Workforce Plan, Positions, and Employees — each with list/create/manage screens and
cascading Facility → OrgUnit → Position/CostCenter/JobGrade selects. HR nav is now grouped
(Organization / Workforce) now that it holds 9 links.

Verified for real, not assumed:
- `dotnet build` + `dotnet test` (154 tests) clean both before and after; migration applied to Postgres,
  all 11 `hr.*` tables confirmed via `psql`.
- Full chain exercised over real HTTP: org/facility/org-unit/cost-center → job family/grade/job →
  workforce establishment → position → hire → transfer → terminate — including the headcount-cap
  rejection (created a 2nd position over the approved cap, got a clean 409) and the
  `EmploymentAssignment` ledger inspected directly in Postgres (two non-overlapping periods after a real
  hire + transfer, `EffectiveTo` on the closed period landing exactly one day before the new period's
  `EffectiveFrom`).
- `nx build`/`nx lint` clean. A real headless-Chromium walkthrough through the SSO dev-proxy closed the
  full loop from the actual UI too: Job Family → Job Grade → Job → Organization → Facility → Org Unit →
  Workforce Establishment → Position → Hire an employee, with every cascading dropdown populating
  correctly and the employee landing in the list with the right position/job/status.

Bugs caught and fixed during that verification:
1. **Same-day transfer would have thrown instead of failing cleanly.** `TransferEmployeeCommandHandler`
   closes the current `EmploymentAssignment` period one day before the new one's effective date; if the
   new date wasn't strictly after the current period's start, that subtraction produced an end date
   before the start date, which `EmploymentAssignment.Close` rejects by throwing rather than returning a
   `Result.Failure` (caught by review, not by a failed test — this is the one case in this phase where
   reading the code closely mattered more than exercising it).
2. **Position's "reporting/functional-manager" dropdown loader requested `pageSize=500`.** Every other
   HR list call in the frontend already matched its endpoint's actual FluentValidation cap (200, except
   OrgUnits at 500); this one didn't, and the real browser walkthrough caught the resulting 400 the
   moment it tried to open the Position form. Fixed to 200.

Non-blocking findings noted along the way, not fixed here (still out of scope):
- `nx test` still broken repo-wide on the pre-existing jest/ts-node config issue (see Phase 1a entry).
- Inventory's controllers still lack `[Authorize]` (see Phase 1a entry).

### Next up: Phase 2 — Contract Management, Onboarding, Probation, Document Management, HR Letter
Generation (§18–20, §93–94). First layer on top of the now-complete foundation.
