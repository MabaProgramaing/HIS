# Phase 16 Blueprint — Specialty Extensions

Source: Master spec PHASE 16 heading ("Build reusable specialty extensions. Do not copy the
entire EMR for each department.") plus the detailed sections it maps to: §65 (Specialty Support —
28 named specialties), §66 (Orthopedic Extensions), §67 (Obstetric/Gynecologic Extensions), §68
(Pediatric Extensions), §69 (Oncology Extensions), §70 (Chronic Disease Management).

## 1. Scope decisions

**§65's own instruction is the whole design brief, repeated three times in slightly different
words: "Use common clinical entities whenever possible," "Do not create isolated patient records
per specialty," "Do not copy the entire EMR for each department."** Building 28 specialty-specific
entity sets (one per named specialty in §65's list) would be the exact anti-pattern the spec
explicitly forbids — and would dwarf every other phase in this build combined for a session
that's already delivered 15 phases tonight. The spec is asking for an *extension mechanism*, not
28 specialty modules.

**That mechanism already exists, built in Phase 5, before this session's own work even started.**
`ClinicalNoteTemplate` (`Name`, `NoteType`, **`Specialty`**, `Department`, `RequiresCosignature`)
→ `ClinicalNoteTemplateVersion` (versioned, immutable `FieldDefinitionsJson` schema) →
`ClinicalNote.TemplateVersionId` + `StructuredDataJson` (the filled-in data for one note,
authored against a specific published schema version). The `Specialty` field and the doc comment
example (`"e.g. \"Cardiology SOAP Note\""`) confirm this was already built with exactly this
purpose in mind — spec §24's "configurable clinical documentation framework." A facility can
define an "Orthopedic Knee Assessment" template with fields for joint/side/ROM/stability/etc.
(§66's list) entirely through the existing API, with zero new entities, zero new code, and zero
new migrations. Same for §68 (Pediatric — growth/development fields on a pediatric-visit
template), §69 (Oncology — diagnosis/stage/treatment-plan fields on an oncology-consult
template), §70 (Chronic Disease — a chronic-disease-visit template tracking indicators/goals over
time). **Verified live, not assumed** (see §3) — this is the whole point of the Phase 10-onward
discipline: confirm a mechanism actually works end-to-end before declaring a phase done on the
strength of "it should work."

**§67 (Obstetric/Gynecologic) is the one deliberate exception**, and the spec is unusually
emphatic about it: *"Pregnancy data must not be forced into ordinary generic encounter fields."*
Unlike the other specialties, pregnancy is a genuinely different *shape* of clinical fact — a
long-running episode (weeks to months) with a small set of fields real workflows need to query
directly (current gravidity/parity, estimated due date, whether a patient is currently pregnant
at all), not just narrative documentation captured per-visit. Forcing that into opaque per-note
JSON would make "which patients are currently pregnant" or "what is this patient's EDD" require
scanning and parsing JSON blobs instead of a normal column query — exactly the failure mode the
spec is warning against. One new small entity: `PregnancyRecord`.

**The antenatal-visit-level detail (§67's "Fetal observations," "Antenatal history") still reuses
existing generic entities** — an antenatal visit is an `Encounter`, fetal heart rate/fundal height
are `Assessment` rows (same reasoning as Phase 9's nursing assessments and Phase 12's triage:
real-world antenatal observation sets vary by protocol, a closed schema would fake precision this
phase doesn't have), and narrative antenatal notes are `ClinicalNote` (optionally authored against
an Obstetric-specialty template, per §65's mechanism). Only the pregnancy *episode itself* —
gravidity/parity, EDD, status, how it concluded — gets the new entity, mirroring the "one small
new concept, everything else composition" shape of Phases 11/12/14.

### `PregnancyRecord` (`AuditableEntity`, schema `emr`)

```
PatientId                Guid (required)
LastMenstrualPeriodDate    DateOnly? (nullable -- not always known/reliable)
EstimatedDueDate             DateOnly (required -- accepted as given, not computed from LMP;
                              ultrasound dating often overrides LMP-based calculation in real
                              practice, so storing a computed value would be dishonest precision)
Gravidity                      int (required -- total pregnancies including this one)
Parity                          int (required -- births at viable gestational age)
Status                            enum: Active, Delivered, MiscarriedOrLost, Terminated
ConcludedDate                      DateOnly? (nullable, set when the pregnancy ends)
Outcome                             string? (free text -- "outcome" varies too much for a clean
                                     enum, same reasoning as MedicationOrder.Frequency)
Notes                                string?
```

Methods: `Create(...)` (Status=Active), `Conclude(status, concludedDate, outcome)` — one method
covering all three terminal paths (Delivered/MiscarriedOrLost/Terminated), matching
`CarePlan.Close`'s "one conclusion method with a status parameter" shape rather than three
separate near-duplicate methods.

## 2. What's explicitly NOT built

No dedicated Orthopedic/Pediatric/Oncology/ChronicDisease entities — per §1's reasoning, the
existing template mechanism covers their documentation needs. No oncology protocol/staging logic
— §69 explicitly says *"Do not attempt to invent oncology protocol logic without trusted clinical
governance,"* same honesty as the drug-interaction and DICOM gaps elsewhere in this build.

## 3. Verification plan

Two independent live walkthroughs against the real API+Postgres:

1. **Prove the existing template mechanism actually serves a specialty use case** (this is the
   real deliverable of this phase — confirming Phase 5's mechanism does what §65 needs, not
   building something new): create a `ClinicalNoteTemplate` named "Orthopedic Knee Assessment"
   with `Specialty = "Orthopedics"`, publish a version with a field schema covering §66's list
   (joint, side, range of motion, stability), author a `ClinicalNote` against that template with
   matching `StructuredDataJson`, and confirm it reads back correctly.
2. **`PregnancyRecord` full lifecycle**: create one (Active), then conclude it (Delivered), and
   confirm the timeline shows both events with the right summary.

Clean up all test data afterward.
