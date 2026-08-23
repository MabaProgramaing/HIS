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
