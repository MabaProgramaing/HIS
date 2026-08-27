# Phase 9 Blueprint — Nursing

Source: Master spec §29 (Nursing Module), §30 (Care Plans), §31 (Intake and Output), §32 (Wound
Documentation).

## 1. Scope decisions

**Reuse before building new.** This phase has more overlap with earlier phases than any before
it -- §29's own list of nursing assessment types is:

> Fall risk, Pressure injury risk, Pain assessment, Mobility, Nutrition, Skin assessment,
> Activities of daily living, Neurological observations, Respiratory observations

Every one of these is a named, scored, free-text-typed clinical assessment -- exactly what the
generic `Assessment` entity (Phase 6) already models (`AssessmentType`/`Score`/`Interpretation`/
`Findings`). Building separate `FallRiskAssessment`, `PressureInjuryAssessment`, etc. entities
would duplicate `Assessment` for no gain and violate spec §5's "avoid giant entities" principle
in the other direction (needless entity proliferation). **No new entity for these** — the
Assessments tab and `Assessment` entity already handle them; `COMMON_ASSESSMENT_TYPES` in the
frontend already lists several of them as suggestions.

Similarly, §29's "Nursing progress notes" and "shift handover" are narrative documentation tied
to an encounter -- exactly `ClinicalNote` with `NoteType = NursingNote` (already in the Phase 5
enum). **No new entity for these** either.

**What's genuinely new**: §30 (Care Plans), §31 (Intake/Output), §32 (Wound Documentation) each
describe a field shape with no existing analog.

**Deferred, not built**: §29 also lists "Nursing tasks", "Shift handover" (as a discrete
workflow, beyond the narrative note), and "Escalation". These map onto Clinical Tasks (spec §63)
and Clinical Communications (spec §64) — separate bounded domains in spec §5's list of 50, not
named as one of the 22 phases covered so far in this runbook. Building a task-queue/assignment/
escalation-notification system here would be scope creep beyond what Phase 9 actually asks for;
documented as a gap, to be picked up if/when a phase or explicit request targets Clinical Tasks/
Communications directly.

**Device/tube/catheter tracking** (§29) is also deferred — it's one line in the spec with no
field list given, and modeling it well (insertion site, type, size, insertion/removal dates,
line-associated-infection tracking) deserves its own pass rather than a guessed-at add-on to this
phase. Documented as a gap.

## 2. Entities (all `AuditableEntity`, schema `emr`)

### `CarePlan`

```
PatientId            Guid (required)
EncounterId           Guid? (optional -- care plans can span multiple encounters, e.g. a
                      standing plan for a chronic wound followed across visits)
ProblemDescription     string (required) -- spec §30's "Identified problem"
Goal                    string (required)
Target                   string? (measurable target, e.g. "Wound closure within 6 weeks")
Intervention              string (required)
ResponsiblePersonId        Guid? (FK -> AppUsers -- an individual)
ResponsibleTeam              string? (free text -- spec allows either a person or a team;
                              multidisciplinary plans often name a team, not one person)
PlannedDate                    DateOnly?
ReviewDate                       DateOnly?
Progress                          string?
Outcome                            string?
Status                              enum (Active, Achieved, NotAchieved, Discontinued) --
                                    reasonable closed set for a plan's own lifecycle
CreatedByUserId                      Guid (FK -> AppUsers, required)
```

Domain methods: `Create` (raises `CarePlanCreatedDomainEvent`), `RecordProgress(progress, notes)`
(mutable -- a care plan is a living document, unlike a signed note), `Close(status, outcome)`
(Active -> Achieved/NotAchieved/Discontinued, raises `CarePlanClosedDomainEvent`).

### `IntakeOutputRecord`

```
PatientId       Guid (required)
EncounterId      Guid (required -- always tied to a specific encounter/shift)
Type              enum (Intake, Output) -- spec §31
Category            string (required, free text -- spec lists Oral/IV/Enteral/Other for intake
                    and Urine/Drain/Stool/Vomit/Other for output; a single closed enum covering
                    both would either collide on the shared "Other" value or need an awkward
                    Intake-vs-Output-prefixed enum, so Category stays free text validated by the
                    frontend's Type-scoped dropdown instead)
AmountMl           decimal (required)
RecordedAt          DateTimeOffset (required)
RecordedBy            Guid (FK -> AppUsers, required)
Notes                  string?
```

Domain methods: `Create` only (raises `IntakeOutputRecordedDomainEvent`) -- append-only
observational data, same rationale as `VitalSigns`/`Assessment` for the "no artificial lifecycle"
choice, except this one has no `Update` either since a logged fluid measurement isn't corrected
in place in real nursing workflow (a wrong entry gets a new corrected entry, matching how the
paper/flowsheet convention already works) — simpler than `VitalSigns.UpdateReading` since there's
no realistic "typo in a vitals field" scenario driving the need for correction here.

Shift/daily totals (spec §31 "Provide shift totals and daily totals where required") are
**computed in the list query, not stored** — summing already-recorded amounts server-side per
requested date range, avoiding a separate stored-aggregate entity that could drift from the
underlying records.

### `WoundAssessment`

```
PatientId              Guid (required)
EncounterId             Guid? (optional -- wound care often continues across encounters)
AnatomicalStructureId     Guid? (FK -> AnatomicalStructures, optional -- spec §32 "use body-map
                          integration where appropriate"; reuses Phase 4's catalog rather than
                          inventing new anatomy modeling)
Laterality                 enum (reuses the existing Laterality enum, same as
                            ImagingStudy/AnatomicalFinding)
Location                     string (required -- free-text description alongside the optional
                             structured link, since not every wound site maps cleanly onto the
                             Phase 4 catalog, e.g. "left heel, lateral aspect")
WoundType                     string (required, free text -- pressure injury/surgical/venous/
                              arterial/diabetic/traumatic/other; too many classification systems
                              in real use to force into one closed enum honestly)
LengthCm                        decimal?
WidthCm                          decimal?
DepthCm                           decimal?
Stage                              string? (free text -- pressure injury staging (I-IV,
                                   Unstageable, Deep Tissue Injury) doesn't apply to all wound
                                   types, e.g. burns use degree classification instead)
Appearance                          string?
Exudate                              string?
Odor                                  string?
SurroundingSkin                        string?
Pain                                    int? (0-10, reuses the same scale as VitalSigns.PainScore)
Treatment                                string?
Dressing                                  string?
FollowUpDate                               DateOnly?
AssessedBy                                  Guid (FK -> AppUsers, required)
AssessedAt                                   DateTimeOffset (required)
```

Domain methods: `Create` (raises `WoundAssessmentRecordedDomainEvent`) -- each assessment is its
own row (longitudinal wound tracking per spec §32 means a *series* of assessments over time, not
one mutable wound record), so no `Update` method; a correction is a new assessment, same
philosophy as `IntakeOutputRecord`.

**Clinical images** (spec §32) are explicitly deferred — this codebase has no file-storage/
attachment infrastructure anywhere yet (that's Phase 15, Documents and Clinical Assets); faking
an image upload field with nothing behind it would be worse than admitting the gap.

## 3. Timeline integration

New `ClinicalTimelineEventTypes` constants: `CarePlanCreated`, `CarePlanClosed`,
`IntakeOutputRecorded`, `WoundAssessmentRecorded`.

## 4. Permissions

`emr:care-plans:read`/`emr:care-plans:write`, `emr:intake-output:read`/`emr:intake-output:write`,
`emr:wound-assessments:read`/`emr:wound-assessments:write`.

## 5. Frontend

Three new chart tabs (Care Plans, Intake/Output, Wound Assessments), PrimeNG throughout. The
Intake/Output tab shows computed shift/daily totals per spec §31. The Wound Assessments tab's
location picker offers the Phase 4 structure catalog as a dropdown fallback alongside free-text
location, same pattern the Anatomical Map tab already established for structures without a
clickable body-map position.
