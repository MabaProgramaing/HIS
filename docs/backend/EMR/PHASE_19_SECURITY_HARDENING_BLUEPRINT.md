# Phase 19 — Security Hardening — Blueprint

Runbook heading: "Perform: Permission review, Record-level authorization tests, File security,
Break-glass verification, Audit verification, Sensitive data review." Per Decision #15, read the
detailed numbered spec sections first: §83 (Role-Based Clinical Access), §84 (Break-Glass Access),
§85 (Sensitive Record Segmentation), §86 (Audit Trail), §87 (Privacy), §88 (Security).

## 1. What kind of phase this is

Unlike Phases 10-18, this phase's runbook verbs are "review," "verification," "tests" — it is
substantially a **review of what already exists across 18 phases**, plus a small number of
genuinely new, real, bounded mechanisms the review reveals are actually missing (not decorative
scaffolding — each one below has a concrete trigger and a concrete consequence).

## 2. Findings from the review (before writing any code)

- **§86 Audit Trail**: `IAuditService`/`AuditEvent` exist and are used consistently for identity/
  auth events (login, MFA, password, session, role changes — `AuditEventTypes.cs` is 100%
  auth-shaped). **Confirmed the exact gap Decision #2a named 8 phases ago**: zero clinical
  "chart viewed" / "sensitive chart accessed" events exist anywhere, and `AuditEvent` itself has no
  `PatientId`/`EntityType`/`EntityId`/`Facility` fields at all (spec §86's own "Track:" list) — only
  identity-shaped fields (`ActorUserId`, `SubjectUserId`). This is real, closeable work.
- **§85 Sensitive Record Segmentation**: `ClinicalDocument.DocumentConfidentialityLevel`
  (Phase 15) is the one existing instance of this pattern, but it's per-document, not per-patient —
  there is no patient-level classification anywhere, and nothing reads
  `DocumentConfidentialityLevel` to actually restrict access (it's stored, not enforced). §85 says
  "architecture should allow" classification + restricted access + additional audit — readiness,
  not a mandate to invent real jurisdiction-specific access rules (§85's own words: "do not
  hard-code one country's rules").
- **§84 Break-Glass Access**: nothing like this exists anywhere in the codebase.
- **§83 Role-Based Clinical Access**: every command/query in this build has consistently used
  `IRequirePermission` — verified this claim with a real sweep (§3 below) rather than trusting
  8 phases of memory. The spec's other authorization dimensions (Department, Facility, Patient
  relationship) have **no backing data model anywhere** — no staff roster, no department
  assignment, no facility-scoping entity. Building real department/facility-scoped authorization
  would mean inventing an organizational data model this session has no real information about
  (which departments exist, how staff are assigned) — an honest gap, not built, same class of
  decision as Phase 8's drug interactions.
- **§88 Security**: SQL injection is structurally prevented (100% EF Core parameterized queries,
  swept for `FromSqlRaw`/`ExecuteSqlRaw` — see §3 below), every command has FluentValidation
  (server-side validation), every controller has `[Authorize]`. TLS, encryption-at-rest, secrets
  management, key rotation, rate limiting, and security headers are deployment/platform concerns
  that apply to the *whole* platform (billing/pharmacy/lab/inventory/hr modules too, not just EMR)
  — an EMR-scoped worktree unilaterally adding global `Program.cs` middleware for the entire
  platform is out of proportion and out of this session's real authority; documented as a gap for a
  platform-wide security pass, not built here.

## 3. What gets built

1. **Extend `AuditEvent`/`IAuditService`** with new optional fields: `PatientId` (Guid?),
   `EntityType` (string?), `EntityId` (Guid?), `Facility` (string?) — optional params on
   `RecordAsync`/`Create` so every existing call site (all auth/identity handlers) keeps compiling
   unchanged, matching this build's established "extend with optional params" convention (Decision
   pattern from `Encounter.Complete`). Migration adds 4 nullable columns to `AuditEvents`.
2. **New audit event types**: `PatientChartViewed`, `SensitivePatientChartAccessed`,
   `BreakGlassAccessRequested` added to `AuditEventTypes.cs`.
3. **`Patient.ConfidentialityLevel`** (new enum `PatientConfidentialityLevel`: Normal/Sensitive/
   Restricted, default Normal) — a new, separate, patient-level classification distinct from
   `ClinicalDocument`'s per-document one (different grain: a whole chart being sensitive, e.g. a
   staff member as a patient, is a different fact from one specific document being sensitive).
   Settable at `Create` (optional, default Normal) and via a new
   `ClassifyPatientConfidentialityCommand` for later reclassification. Migration adds the column.
4. **`GetPatientByIdQueryHandler` writes an audit event on every fetch** — `PatientChartViewed`
   normally, `SensitivePatientChartAccessed` when `ConfidentialityLevel != Normal` — the first
   query handler in this codebase to call `IAuditService` (every prior caller was a command
   handler). This is the concrete trigger for §86's "Patient chart viewed / Sensitive chart
   accessed" list items.
5. **`RecordBreakGlassAccessCommand(patientId, reason)`** — a new, explicit, standalone action
   (satisfying §84's "Explicit action" requirement literally) a clinician invokes when accessing a
   record outside their normal workflow and wants it on the record with a reason. Writes a strong
   `BreakGlassAccessRequested` audit event (actor, patient, reason in `Metadata`, timestamp — all
   now capturable after step 1's extension). Gated by a new, narrower permission
   `emr:patients:break-glass` (distinct from ordinary `emr:patients:read`), satisfying §84's "never
   implement break-glass as a hidden admin bypass" — it's a permissioned, explicit, always-audited
   action, not silent escalation. **Honest scope note**: this does not gate normal reads behind a
   bypassable block (see §2's finding that no record-level authorization exists to break through)
   — it is the audit/accountability half of break-glass. Wiring a real access-control gate into the
   shared `AuthorizationBehavior` pipeline that every module (not just EMR) depends on is
   deliberately out of scope for an autonomous, EMR-scoped session — too high a blast radius for a
   security-critical cross-cutting change to make unreviewed.
6. **Permission and injection-safety sweep** (§83/§88, verification not assumption): grep every
   `ICommand`/`IQuery` implementer for `IRequirePermission`; grep for `FromSqlRaw`/`ExecuteSqlRaw`;
   grep every controller for `[Authorize]`. Fix anything found, log the sweep's clean result if
   nothing is found (a clean sweep is itself the deliverable for a review phase).
7. **Dependency vulnerability check** (§88): investigate the `SQLitePCLRaw.lib.e_sqlite3` NU1903
   warning surfaced repeatedly during this session's test runs; upgrade if a safe fix exists
   (test-only dependency, not reachable in production, which uses Npgsql).
8. Frontend: small confidentiality badge + a "Break-glass access" action on the patient header,
   shown/available the same way any other permission-gated action already is.

## 4. What does not get built (explicit gap summary)

| Item | Status | Why |
|---|---|---|
| Department/facility/patient-relationship-scoped authorization | Not done | No staff roster/assignment data model exists anywhere to drive it |
| Hard access-block for Restricted patients (a real gate break-glass bypasses) | Not done | Would require touching the shared cross-module `AuthorizationBehavior` pipeline; too high a blast radius for an autonomous, EMR-scoped session |
| Jurisdiction-specific sensitive-data legal rules | Not done | No real jurisdiction specified for this deployment; only classification readiness is built |
| TLS / encryption at rest / secrets management / key rotation | Not done | Deployment/infrastructure concerns, not application code |
| Rate limiting / security headers | Not done | Platform-wide (all modules), not an EMR-worktree-scoped decision |
