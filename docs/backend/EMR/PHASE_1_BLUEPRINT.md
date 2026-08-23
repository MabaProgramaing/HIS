# Phase 1 — EMR Domain Blueprint

Deliverable for Master EMR Spec §"PHASE 1 — EMR DOMAIN BLUEPRINT". Defines bounded contexts,
entity/aggregate design, command/query map, permission map, and clinical record ownership
model for the whole EMR build. Phase 2 implements the first slice of this (marked below);
later phases extend the same shape without redesigning it.

## 1. Bounded Contexts → Execution Phases

The spec's 50 domains (§5) collapse into these bounded contexts, each owned by one or more
execution phases (§ Master Execution Strategy). One context = one `Features/Emr/<Context>/`
folder family, mirroring the `Features/Inventory/` precedent.

| Bounded Context | Spec Domains Covered | Phase |
|---|---|---|
| **Patient** | Patient identity, demographics | 2 |
| **Encounter** | Clinical Encounters, Encounter Model | 2 |
| **ClinicalTimeline** | Clinical Timeline (materialized, cross-context) | 2 |
| **MedicalHistory** | Problem List, Diagnoses, Past Medical/Surgical/Family/Social History | 2 |
| **AnatomicalMapping** | Anatomical Findings / Body Mapping | 4 |
| **ClinicalDocumentation** | Clinical Documentation, Clinical Templates | 5 |
| **ClinicalSafety** | Allergies, Adverse Reactions, Vital Signs, Assessments | 6 |
| **Orders** | Physician Orders, Lab, Radiology, Pathology (viewing only) | 7 |
| **Medications** | Medications, Medication Reconciliation | 8 |
| **Nursing** | Nursing Documentation/Assessments, Care Plans, I/O, Wounds, Clinical Tasks | 9 |
| **InpatientCare** | Inpatient Clinical Care | 11 |
| **EmergencyCare** | Emergency Clinical Care, Triage | 12 |
| **Procedures** | Procedures, Surgical History, Operative Records | 13 |
| **ContinuityOfCare** | Follow-Up, Referrals, Consultations, Discharge | 14 |
| **ClinicalAssets** | Documents, Attachments, Consents | 15 |
| **SpecialtyExtensions** | Orthopedic/OB-GYN/Pediatric/Oncology extension points | 16 |
| **ClinicalDecisionSupport** | Alerts, CDS rules | 17 |
| **Interoperability** | FHIR/HL7/DICOM adapters | 18 |

`ClinicalCoding` (spec §71–72) and `ClinicalAudit` (spec §86, already partially covered by the
existing `AuditEvent` infra) are cross-cutting, not standalone phases — see §4/§5 below.

## 2. Entity Map — Phase 2 Scope (Patient Clinical Foundation)

New Postgres schema: **`emr`**. New Domain folder: `Entities/Emr/`. New value object:
`ValueObjects/ClinicalCode.cs` (shared across every future codeable field — diagnoses,
allergies, procedures, etc., not just Phase 2).

### `ClinicalCode` (value object, `ValueObjects/ClinicalCode.cs`)

Reusable owned type for every terminology-coded clinical field (spec §71 "never use
uncontrolled free-text strings... for key clinical concepts").

```
System          string   e.g. "ICD-10", "ICD-11", "SNOMED-CT", "LOINC"  (required)
Code            string   the coded value                                (required)
Display         string   human-readable label at time of coding         (required)
SystemVersion   string?  terminology version, when known                (optional)
```

No terminology *server* integration in Phase 2 (no license/API decided — flagged in
`PHASE_0_DISCOVERY.md` §4, not fabricated). Free-text clinical description always sits
alongside the code (spec §2.3: structured + narrative coexist), never replaced by it.

### `Patient` (aggregate root, table `Patients`)

```
Id                  Guid (v7)
Mrn                 string, unique, generated (MRN-<sequence> or facility-assigned — decision
                     needed at implementation time whether generation is sequential or
                     external; default to an internal sequential generator for Phase 2, kept
                     swappable)
Name                PersonName (owned; REUSED from GreenLand.Domain.ValueObjects — fits as-is)
DateOfBirth         DateOnly
BiologicalSex        enum (Male, Female, Other, Unknown) — distinct from Gender per spec §7
Gender              string? (free text / future codeable field, optional, jurisdiction-varying)
BloodType           enum? (A+, A-, B+, B-, AB+, AB-, O+, O-, Unknown) nullable
PhoneNumber         string?
Email               string?  (NOT the shared ContactInfo VO — that type mandates email, which
                     doesn't fit clinical reality where phone is primary and email is rare;
                     plain nullable fields used instead, avoiding a forced-fit reuse)
AddressLine         string?
City                string?
NationalId          string?  (optional external identifier, unique when present)
IsActive            bool     (distinct from soft-delete — an inactive/merged patient record
                     stays queryable for historical encounters; deletion is never how patient
                     merge is represented — see §6 below)
```

Domain events: `PatientCreated`, `PatientDemographicsUpdated`.

Deliberately **out of scope for Phase 2**: patient merge/unmerge (spec §78 — "high-risk
operation", needs its own designed workflow, not bundled into basic CRUD), external identifier
cross-referencing beyond `NationalId`, profile image (spec §7 — needs the storage abstraction
from Phase 15 first, not a premature ad hoc upload path).

### `Encounter` (aggregate root, table `Encounters`)

```
Id                  Guid (v7)
PatientId           Guid (FK → Patients)
EncounterType       enum (Outpatient, Emergency, Inpatient, Observation, DaySurgery,
                     Telemedicine, HomeCare, Other)
Status              enum (Planned, InProgress, Completed, Cancelled)
Reason              string
ChiefComplaint      string?
StartedAt            DateTimeOffset
EndedAt              DateTimeOffset?
Facility            string   (free text now — FK to a Facility entity only if/when a
                     facility-management module exists elsewhere in the HIS; not fabricated
                     here per spec §4 "do not prematurely couple to unfinished subsystems")
Department          string?
ProviderId          Guid?    (FK → AppUsers — the clinician responsible; nullable because not
                     every encounter has an assigned provider at creation time)
Location             string?  (ward/room/bed free text for Phase 2; structured
                     ward/room/bed + transfer history is Phase 11 Inpatient scope)
```

Domain events: `EncounterOpened`, `EncounterCompleted`, `EncounterCancelled` — each is what
populates `ClinicalTimelineEvent` (see below), not a query-time join.

### `Problem` (aggregate root, table `Problems`)

```
Id                  Guid (v7)
PatientId           Guid (FK → Patients)
EncounterId         Guid?  (FK → Encounters, nullable — a problem can be identified outside
                     any single encounter, e.g. imported history)
Description         string
Code                ClinicalCode? (owned, nullable — narrative-only problems are valid)
Status              enum (Active, Inactive, Resolved, Recurrence, Remission, Unknown)
Chronicity          enum (Acute, Chronic, Unknown)
Certainty           enum (Confirmed, Suspected, RuleOut)
OnsetDate           DateOnly?
ResolvedDate        DateOnly?
Notes               string?
```

Never hard-deleted or overwritten to "update" — status transitions are recorded via domain
events (`ProblemStatusChanged`) and the row's own `UpdatedAt/By` from `AuditableEntity`; the
row itself persists (spec §18 "never simply erase resolved problems").

### `Diagnosis` (aggregate root, table `Diagnoses`)

```
Id                  Guid (v7)
PatientId           Guid (FK → Patients)
EncounterId         Guid   (FK → Encounters, required — a diagnosis is always encounter-scoped)
ProblemId           Guid?  (FK → Problems, nullable — not every diagnosis links to a
                     longstanding problem, e.g. an acute self-limited diagnosis)
Code                ClinicalCode  (owned, required — diagnoses must be coded, unlike problems)
ClinicalText        string   (free-text clinical description alongside the code)
DiagnosisType       enum (Working, Differential, Provisional, Confirmed, RuledOut, Final,
                     Admission, Discharge, Primary, Secondary, Complication, Comorbidity)
Status              enum (Active, Resolved, RuledOut)
ProviderId          Guid?  (FK → AppUsers)
DiagnosedAt         DateTimeOffset
```

### Medical History items (three small entities, table each — deliberately NOT one generic
"HistoryItem" table, per spec §5 "avoid giant entities covering all domains" and because each
has genuinely different fields):

`PastMedicalHistoryEntry` (table `PastMedicalHistoryEntries`): `PatientId`, `Condition`
(string), `Code` (ClinicalCode?), `OnsetDate` (DateOnly?), `Notes` (string?), `Status` (enum:
Active/Resolved/Unknown).

`FamilyHistoryEntry` (table `FamilyHistoryEntries`): `PatientId`, `Relationship` (string),
`Condition` (string), `Code` (ClinicalCode?), `AgeOfOnset` (int?), `Notes` (string?).

`SocialHistoryEntry` (table `SocialHistoryEntries`): `PatientId`, `Category` (enum: Smoking,
Alcohol, SubstanceUse, Occupation, LivingSituation, PhysicalActivity, Diet, Other), `Detail`
(string), `RecordedAt` (DateTimeOffset). Configurable-fields requirement (spec §17) is
satisfied by `Category` being an open enum reviewed per jurisdiction later, not a rigid schema
per field — avoids both a premature EAV model and an inflexible fixed-column table.

Past surgical history is **not** duplicated here — spec §46 explicitly separates "historical
external surgeries" (lightweight) from internal operative records (Phase 13's `Procedures`
context). Phase 2 does not touch surgical history; it lands in Phase 13 alongside the full
`Procedure`/`OperativeRecord` model so it isn't designed twice.

### `ClinicalTimelineEvent` (append-only, table `ClinicalTimelineEvents`)

Materialized cross-context timeline, populated by domain-event handlers in each context (the
same architectural pattern the codebase already uses for `AuditEvent` — a purpose-built
append-only table fed by handlers, not a live UNION query across a dozen clinical tables at
read time). This directly satisfies spec §98 ("must remain performant... do not query without
limits") — the timeline is one indexed table, not N joins.

```
Id                  Guid (v7)
PatientId           Guid (FK → Patients, indexed)
EncounterId         Guid?  (FK → Encounters)
EventType           string  ("emr.encounter.opened", "emr.problem.identified",
                     "emr.diagnosis.confirmed", ... — same dot-separated convention as
                     AuditEventTypes, own constants class `ClinicalTimelineEventTypes`)
EventTime           DateTimeOffset  (clinical event time — distinct from CreatedAt, per spec
                     §95 "do not treat all timestamps as equivalent")
Summary             string   (short description, e.g. "Diagnosis confirmed: Type 2 Diabetes")
SourceEntityType    string   (e.g. "Problem", "Diagnosis", "Encounter")
SourceEntityId       Guid    (drill-down target)
ProviderId          Guid?
Facility             string?
Department           string?
```

Indexes: `(PatientId, EventTime DESC)` as the primary access path (matches spec §94's
"PatientId + ClinicalDate" high-value combination), `(PatientId, EventType)` for filtered
views, `(EncounterId)` for encounter-scoped drill-down.

This entity is **append-only by convention** (like `AuditEvent`) — not soft-deletable in the
normal sense, since it's a derived projection; if a source record is later corrected/entered-in-
error, a new timeline event is appended reflecting that correction rather than mutating history
(spec §81).

## 3. Aggregate Boundaries

- **Patient** is its own aggregate root — demographics only. Nothing clinical is a child
  collection of `Patient` in EF terms (no `Patient.Problems` navigation loaded by default) to
  avoid the exact anti-pattern spec §98 warns against ("opening the chart must not query tens
  of thousands of rows"). All clinical data references `PatientId` as a plain FK, queried
  independently per tab/endpoint (spec §8 "lazy loading and efficient APIs").
- **Encounter** is its own aggregate root, referencing `PatientId`. `Diagnosis` always
  references an `EncounterId` (required) but is its own aggregate root too — not a child
  collection on `Encounter` — for the same performance reason.
- **Problem** is its own aggregate root, optionally linked to an `EncounterId`.
- Medical history entries (`PastMedicalHistoryEntry`, `FamilyHistoryEntry`,
  `SocialHistoryEntry`) are independent aggregate roots referencing `PatientId`.
- **`ClinicalTimelineEvent`** is a derived/materialized aggregate, never written to directly by
  user commands — only by domain-event handlers reacting to other aggregates' events.

Rationale for "everything is its own aggregate root keyed by PatientId/EncounterId, no deep
entity graphs": this is what makes the `IApplicationDbContext`-direct-query pattern (already
the codebase's query convention) scale to a chart with years of history, and it sidesteps the
`GenericRepository` tracking bug (`PHASE_0_DISCOVERY.md` §4) for anything beyond simple
single-entity writes.

## 4. Command/Query Map — Phase 2

`Features/Emr/Patients/`:
- Commands: `CreatePatient`, `UpdatePatientDemographics`.
- Queries: `GetPatientById`, `SearchPatients` (by name/MRN/DOB — cursor-paginated,
  spec §97 search requirement scoped to demographics only in Phase 2; full clinical search
  is Phase 21+ once more contexts exist).

`Features/Emr/Encounters/`:
- Commands: `OpenEncounter`, `CompleteEncounter`, `CancelEncounter`.
- Queries: `GetEncounterById`, `ListEncountersForPatient` (cursor-paginated, date-range
  filterable).

`Features/Emr/Problems/`:
- Commands: `AddProblem`, `UpdateProblemStatus`.
- Queries: `ListProblemsForPatient` (filterable by Status/Chronicity).

`Features/Emr/Diagnoses/`:
- Commands: `AddDiagnosis`, `UpdateDiagnosisStatus`.
- Queries: `ListDiagnosesForEncounter`, `ListDiagnosesForPatient`.

`Features/Emr/MedicalHistory/`:
- Commands: `AddPastMedicalHistoryEntry`, `AddFamilyHistoryEntry`, `AddSocialHistoryEntry`
  (each with its own validator; no generic "AddHistoryEntry" command, per spec §5 anti-giant-
  handler guidance and §90 "avoid building enormous handlers").
- Queries: `GetMedicalHistoryForPatient` (one summary query returning all three lists — this
  one *is* a combined read model, because the Overview/Medical-History tab needs all three at
  once and it's a cheap read, not a write).

`Features/Emr/Timeline/`:
- Queries only: `GetPatientTimeline` (cursor-paginated, date-range + event-type filterable,
  spec §10). No commands — timeline rows are never written directly by a user action.

Every command implements `IRequirePermission`; every handler follows the existing
Inventory-module shape (validator → handler using `IUnitOfWork`/`IApplicationDbContext` →
domain factory method → `Result`).

## 5. Permission Map

Following the existing `<scope>:<resource>:<verb>` convention, gated behind the already-seeded
`module:emr`:

| Code | Grants |
|---|---|
| `emr:patients:read` | View patient demographics, search patients |
| `emr:patients:write` | Create/update patient demographics |
| `emr:encounters:read` | View encounters |
| `emr:encounters:write` | Open/complete/cancel encounters |
| `emr:problems:read` | View problem list |
| `emr:problems:write` | Add/update problems |
| `emr:diagnoses:read` | View diagnoses |
| `emr:diagnoses:write` | Add/update diagnoses |
| `emr:history:read` | View medical/family/social history |
| `emr:history:write` | Add history entries |
| `emr:timeline:read` | View patient timeline |

Reserved namespaces for later phases (not seeded yet, listed here so the codebase and this
blueprint agree on the eventual shape): `emr:anatomical-findings:*` (Phase 4),
`emr:clinical-notes:*` (Phase 5), `emr:allergies:*`/`emr:vitals:*` (Phase 6),
`emr:orders:*`/`emr:lab-results:*`/`emr:imaging:*` (Phase 7), `emr:medications:*` (Phase 8),
`emr:nursing:*` (Phase 9), `emr:procedures:*` (Phase 13), `emr:documents:*` (Phase 15).

Seeded in `IdentitySeeder.cs` alongside the existing permission catalog, in the same
`AuthorizationBehavior`-checked style as every other module — no new authorization mechanism.

## 6. Clinical Record Ownership Model

Direct application of spec §2.1 (Patient-Centered Architecture) and §2.4 (Traceability) to
Phase 2's entities:

- Every clinical row traces to `PatientId` (always) and, where clinically meaningful,
  `EncounterId` (Diagnosis: always; Problem: optional; history entries: never — they're
  patient-level, not encounter-scoped).
- `CreatedAt/By`, `UpdatedAt/By` come free from `AuditableEntity` on every entity above.
- `ProviderId` (responsible clinician) is captured on `Encounter` and `Diagnosis` explicitly —
  not inferred from `CreatedBy`, because the recording clinician and the responsible/ordering
  clinician are not always the same person (spec §2.4 distinguishes `Author`/`EnteredBy` from
  `VerifiedBy`/`ApprovedBy` — Phase 2 only needs the single-author case; the
  Author-vs-Verifier-vs-Signer distinction becomes load-bearing starting Phase 5's signed
  clinical notes, and is deliberately not bolted onto Problem/Diagnosis prematurely).
- **No physical deletion anywhere in this phase.** Soft-delete via `AuditableEntity` covers
  "this row was entered in error" only for genuinely erroneous rows; normal clinical state
  change (problem resolves, diagnosis is ruled out) is a `Status` transition, not a delete —
  matching spec §18/§81.
- Patient identity stability (spec §78) for Phase 2: `Patient.Id` is the only identifier
  clinical rows reference. Patient merge/unmerge is explicitly deferred (see §2 above) rather
  than half-built; until it exists, duplicate-patient risk is a known, documented limitation
  (see `PROGRESS.md` decisions log), not silently ignored.

## 7. ERD — Phase 2

```mermaid
erDiagram
    Patient ||--o{ Encounter : "has"
    Patient ||--o{ Problem : "has"
    Patient ||--o{ Diagnosis : "has"
    Patient ||--o{ PastMedicalHistoryEntry : "has"
    Patient ||--o{ FamilyHistoryEntry : "has"
    Patient ||--o{ SocialHistoryEntry : "has"
    Patient ||--o{ ClinicalTimelineEvent : "has"
    Encounter ||--o{ Diagnosis : "scopes"
    Encounter |o--o{ Problem : "identified during (optional)"
    Problem |o--o{ Diagnosis : "supports (optional)"
    Encounter ||--o{ ClinicalTimelineEvent : "sources"

    Patient {
        guid Id PK
        string Mrn UK
        string FirstName
        string LastName
        date DateOfBirth
        enum BiologicalSex
        enum BloodType
        bool IsActive
    }
    Encounter {
        guid Id PK
        guid PatientId FK
        enum EncounterType
        enum Status
        datetimeoffset StartedAt
        datetimeoffset EndedAt
        guid ProviderId FK
    }
    Problem {
        guid Id PK
        guid PatientId FK
        guid EncounterId FK
        string Description
        enum Status
        enum Chronicity
    }
    Diagnosis {
        guid Id PK
        guid PatientId FK
        guid EncounterId FK
        guid ProblemId FK
        string CodeSystem
        string Code
        enum DiagnosisType
        enum Status
    }
    ClinicalTimelineEvent {
        guid Id PK
        guid PatientId FK
        guid EncounterId FK
        string EventType
        datetimeoffset EventTime
        string SourceEntityType
        guid SourceEntityId
    }
```

## 8. Gate

Blueprint is coherent: every Phase 2 entity has a clear owner (aggregate root), every relation
is FK-only (no deep graphs), every write path has a command, every read path a query, every
command a permission code, and every entity a defined provenance/traceability story. Proceeding
to Phase 2 implementation.
