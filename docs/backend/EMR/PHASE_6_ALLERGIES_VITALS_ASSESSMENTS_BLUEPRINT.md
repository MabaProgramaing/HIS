# Phase 6 Blueprint — Allergies, Vitals, and Assessments

Source: Master spec Phase 6 title (§ "PHASE 6 — ALLERGIES, VITALS AND ASSESSMENTS"), fleshed out
by §20 (Allergies and Intolerances), §21 (Vital Signs), and the Patient Summary/Timeline
requirements in §9-10 that list allergy and vitals data as first-class summary/timeline content.

## 1. Scope decisions

**Allergies and Vitals** are directly and concretely specified (§20, §21) — built as described.

**Assessments** is only named in the Phase 6 title and never elaborated with its own numbered
section elsewhere in the spec. Rather than invent a rule engine or hard-code specific assessment
instruments (fall-risk, Braden, GCS, etc. — real hospitals use dozens of different standardized
tools, and guessing a fixed set would violate the "never introduce incompatible infrastructure
without justification" rule), this phase implements **one generic, coded structured-assessment
entity**: a named assessment type (free-text/coded, not an enum — matches how `ClinicalNoteType`
is a closed enum but a full instrument catalog is not, since new instruments get adopted by
hospitals over time), an optional numeric score, an interpretation, and narrative findings. This
mirrors how Phase 5 handled note types (a closed enum for genuinely fixed categories) vs. Phase 4
handled internal organs (an open catalog) — pick the closed/open model per field based on whether
the real-world vocabulary is actually fixed. A specific scored-instrument framework (structured
per-question forms, calculated composite scores) is deferred; document as a stated gap here,
matching how the Clinical Note Template engine's `RepeatingSection`/`CalculatedValue` field types
were deferred in Phase 5. **Update 2026-10-23:** the rehabilitation instruments (FIM, Berg, Barthel, TUG) are now built on a
scored-instrument framework, `OutcomeInstruments` / `OutcomeMeasure`; see `docs/PRODUCT_IMPROVEMENT_PROGRESS.md`.

**"Clinical warning integration"** (Phase 6 title) is scoped to what Phase 6's own data can
support honestly: a `Criticality`/`Severity` field on `Allergy` for critical-allergy prominence
(rendered in the UI, not a rule engine), and computed (not persisted) reference-range abnormal
flags on `VitalSignsDto` for common adult vitals. A full rule engine with acknowledgement/
override workflows is explicitly Phase 17 (Clinical Decision Support), gated in the spec on "only
after the underlying clinical data is trustworthy" — building it now would be exactly the kind of
premature complexity the working rules warn against.

## 2. Entities (all `AuditableEntity`, schema `emr`)

### `Allergy`

```
PatientId            Guid (required)
Category              enum (Medication, Food, Environmental, Contrast, Other) -- spec §20
Allergen              string (required, e.g. "Penicillin", "Peanuts")
ReactionDescription   string (required)
Severity              enum (Mild, Moderate, Severe, LifeThreatening)
Criticality           enum (Low, High, UnableToAssess) -- spec §20's exact field
VerificationStatus    enum (Unconfirmed, Confirmed, Refuted, EnteredInError)
Status                enum (Active, Inactive, Resolved)
OnsetDate             DateOnly?
Notes                 string?
RecordedBy            Guid (FK -> AppUsers)
RecordedAt            DateTimeOffset
```

Simpler lifecycle than `ClinicalNote` — no sign/cosign, since an allergy record is not a legal
attestation document, just a safety-critical fact the system must never silently overwrite.
Domain methods: `Create` (raises `AllergyRecordedDomainEvent`), `UpdateClinicalDetails` (reaction/
severity/notes editable any time — allergy details commonly get refined after the initial entry,
unlike a signed note), `ChangeStatus` (raises `AllergyStatusChangedDomainEvent`), `MarkEnteredInError`
(keeps the row visible with a reason rather than a hard delete, consistent with `ClinicalNote`'s
approach to correcting mistakes without erasing history).

### `VitalSigns`

One row per vitals-taking occasion (a clinician/nurse records a set of readings together), not
one row per individual metric — matches real clinical workflow and spec §21's field list, which
describes a single recording event carrying several measurements.

```
PatientId            Guid (required)
EncounterId           Guid (required -- vitals are always tied to a specific encounter, same
                      rationale as ClinicalNote.EncounterId)
RecordedAt             DateTimeOffset
TemperatureCelsius     decimal?
SystolicBloodPressure  int?
DiastolicBloodPressure int?
HeartRate              int? (bpm)
RespiratoryRate        int? (breaths/min)
OxygenSaturation       decimal? (SpO2 %)
WeightKg               decimal?
HeightCm               decimal?
PainScore              int? (0-10)
BloodGlucose           decimal? (mg/dL, "where applicable" per spec)
ConsciousnessScore     string? ("where applicable" per spec -- kept as free text since GCS/AVPU
                       are both in real-world use and a closed enum would force one)
Notes                  string?
RecordedBy             Guid (FK -> AppUsers)
```

BMI is **computed, not stored** (from WeightKg/HeightCm at read time) — avoids a stale derived
value if either input is corrected later. All measurement fields are individually nullable
because not every vitals-taking event records every metric (spec doesn't mandate all-or-nothing).
Domain methods: `Create` (raises `VitalSignsRecordedDomainEvent`), `UpdateReading` (a mutable
correction, same rationale as Allergy — vitals are observational data, not a signed document).

Abnormal-range flagging is computed in the DTO layer from fixed adult reference ranges (documented
inline as `VitalSignsReferenceRanges` constants) — intentionally simple threshold comparisons, not
age/condition-adjusted clinical rules, which belong to Phase 17.

### `Assessment`

```
PatientId       Guid (required)
EncounterId      Guid? (optional -- some assessments are done outside a specific encounter,
                 e.g. periodic screening)
AssessmentType   string (required, e.g. "Fall Risk", "Nutritional Screening", "Pain Assessment")
Score            decimal?
Interpretation   string? (e.g. "High Risk", "Low Risk")
Findings         string (required narrative)
Notes            string?
AssessedBy       Guid (FK -> AppUsers)
AssessedAt       DateTimeOffset
```

Domain methods: `Create` (raises `AssessmentRecordedDomainEvent`), `UpdateFindings` (mutable,
same rationale as above).

## 3. Timeline integration

New `ClinicalTimelineEventTypes` constants: `AllergyRecorded`, `AllergyStatusChanged`,
`VitalSignsRecorded`, `AssessmentRecorded`. Written by domain-event handlers exactly like every
prior phase — never by commands directly.

## 4. Permissions

`emr:allergies:read` / `emr:allergies:write`, `emr:vitals:read` / `emr:vitals:write`,
`emr:assessments:read` / `emr:assessments:write` — no separate "sign" tier needed for any of the
three (unlike `emr:clinical-notes:sign`), since none of them are legal attestation documents.

## 5. Frontend

Three new chart tabs (Allergies, Vitals, Assessments) following the established Phase 2-5
pattern: models+service pair per feature, a record-form + list per tab, wired into
`patient-chart.page.ts`. Built with PrimeNG per the current EMR-frontend direction (see
PROGRESS.md Decision #8) — `p-select` for enum dropdowns, `p-table` for lists, `p-inputnumber`
for the numeric vitals fields, `inputId`+`for` label pairing for the a11y linter.

Allergy criticality/severity gets a visible badge in the list (and ideally the patient header,
for critical-allergy prominence per spec §20) — the concrete, honest form "clinical warning
integration" takes in this phase.
