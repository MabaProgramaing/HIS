# Phase 5 — Clinical Documentation Blueprint

Design deliverable for Master EMR Spec §22–24 (Clinical Documentation Engine, Clinical Note Life
Cycle, Clinical Template Engine), plus §81 (Data Correction / Entered-in-Error) and §82 (Digital
Signature / Attestation) which this phase is the first to make load-bearing. Written before
implementation per the phase-gate rule established in Phases 1 and 4.

This phase is a bigger design jump than Phase 4: it introduces the first entity in the EMR whose
content becomes legally immutable once signed (spec §23 "never silently rewrite signed
documentation"), and the first genuinely configurable schema (the template engine, spec §24).

## 1. Core Design Tension and How It's Resolved

Spec §23 requires signed content to be immutable, but also requires amendments/corrections to be
possible and fully traceable. Two ways to model this were considered:

- **Full note-versioning chain** (each edit creates a new `ClinicalNote` row, linked via a
  `PreviousNoteId` self-FK, old rows marked superseded) — rejected as more machinery than the
  spec asks for; spec §23's wording ("Preserve: Original content, Amendments...") describes one
  canonical note plus a layered amendment history, not a chain of full-content snapshots.
- **One immutable `ClinicalNote` + child `ClinicalNoteAmendment` rows** (adopted) — the original
  note's `NoteText`/`StructuredDataJson` never change after signing; every amendment or
  correction is a separate, additive child row carrying its own text, reason, author, and
  timestamp. The UI renders the original followed by its amendment history in order. This
  matches spec §23's wording directly and spec §81's "Original, Corrected value, Reason, User,
  Time" fields exactly.

## 2. Entities

### `ClinicalNoteTemplate` (reference/config data, table `ClinicalNoteTemplates`)

The named template (e.g. "Cardiology SOAP Note"), not the versioned schema itself — see next
entity. Unlike `AnatomicalStructure`/`Permission`, this one **is** creatable through the API
(admin-managed), since clinical templates genuinely vary per facility/specialty in ways a fixed
seed catalog can't anticipate (spec §24 "templates may vary by specialty, department, provider,
facility, encounter type").

```
Id                  Guid (v7)
Name                string (e.g. "Cardiology SOAP Note")
NoteType            enum (see ClinicalNote.NoteType below — the category this template applies to)
Specialty           string?
Department          string?
RequiresCosignature bool  (the "configurable signing policy" hook from spec §82 — deliberately
                     simple: one boolean per template, not a generalized policy-rule engine.
                     If a note isn't using a template, cosignature is never required — a stated
                     v1 limitation, not a silent gap)
IsActive            bool
```

### `ClinicalNoteTemplateVersion` (table `ClinicalNoteTemplateVersions`)

Templates must be versioned, and historical notes must keep referencing the version they were
authored under (spec §24) — so the versioned, immutable schema lives here, separate from the
mutable template header above.

```
Id                      Guid (v7)
ClinicalNoteTemplateId  Guid (FK → ClinicalNoteTemplate)
VersionNumber           int (1, 2, 3... per template)
FieldDefinitionsJson    string — a JSON array of field definitions: [{ id, label, type, required,
                        options? }], type ∈ the spec §24 control list (Text, Numeric, Date, Time,
                        Dropdown, MultiSelect, Checkbox, Radio, CodedConcept, DiagnosisSearch,
                        BodyLocation, Medication, LaboratoryObservation, RepeatingSection,
                        CalculatedValue, Signature). JSON, not a relational field-definition
                        table — see §7 below for the rationale.
PublishedAt             DateTimeOffset
IsActive                bool (only one version is offered for *new* notes; every prior version
                        stays in the table forever, immutable, for historical notes to reference —
                        never deleted, per spec §72's terminology-versioning principle applied
                        here to templates)
```

### `ClinicalNote` (the clinical record, its own aggregate root, table `ClinicalNotes`)

```
Id                    Guid (v7)
PatientId             Guid (required)
EncounterId           Guid (required — unlike Problem/Diagnosis, a clinical note is always
                      authored during a specific encounter; there is no "imported historical
                      note" concept in this phase)
NoteType              enum (SOAPNote, HistoryAndPhysical, ProgressNote, ConsultationNote,
                      FollowUpNote, NursingNote, ProcedureNote, OperativeNote, EmergencyNote,
                      DischargeSummary, TransferNote, AdmissionNote, SpecialistNote) — spec §22's
                      exact category list
TemplateVersionId     Guid? (FK → ClinicalNoteTemplateVersion, nullable — free-text notes without
                      a template stay valid, per spec §2.3 "narrative documentation" coexisting
                      with structured data)
Title                 string (short label, e.g. "Progress Note – 2026-08-23")
NoteText              string (required — narrative content; for a templated note this is the
                      rendered/human-readable form of the structured answers, kept in sync at
                      write time so the note is always readable without re-interpreting JSON)
StructuredDataJson     string? (nullable — present only when TemplateVersionId is set; field-id
                      keyed answers matching that version's FieldDefinitionsJson)
Status                enum (Draft, Completed, Signed, Cosigned, Amended, Corrected,
                      EnteredInError) — spec §23's exact state list
Author                Guid (required, FK → AppUsers)
AuthoredAt            DateTimeOffset
SignedBy              Guid? (FK → AppUsers)
SignedAt              DateTimeOffset?
CosignedBy            Guid? (FK → AppUsers)
CosignedAt            DateTimeOffset?
EnteredInErrorReason  string?
```

Domain methods enforce the lifecycle, not the API layer:
- `UpdateDraftContent(...)` — throws unless `Status == Draft`. This is the *only* way `NoteText`/
  `StructuredDataJson` ever change after creation; there is no `Update` method usable post-sign.
- `Complete()` — `Draft → Completed`.
- `Sign(signedBy)` — `Completed → Signed`. This is the immutability boundary; raises
  `ClinicalNoteSignedDomainEvent` (spec §91 names this exact event).
- `Cosign(cosignedBy)` — `Signed → Cosigned`; only meaningful when the originating template's
  `RequiresCosignature` was true, enforced in the application handler (which knows the template),
  not the entity itself (the entity doesn't need to know about templates to stay correct).
- `MarkEnteredInError(reason)` — any state → `EnteredInError`; never deletes the row (spec §81).

### `ClinicalNoteAmendment` (child of `ClinicalNote`, table `ClinicalNoteAmendments`)

```
Id              Guid (v7)
ClinicalNoteId  Guid (FK → ClinicalNote, required)
AmendmentType   enum (Addendum, Correction) — drives which of the two spec §23 post-sign states
                the parent note transitions to (Addendum → Amended, Correction → Corrected)
AmendedText     string (required — the additional/corrected content, never overwrites NoteText)
Reason          string (required — spec §81 "Reason" is mandatory, not optional, for a correction)
AmendedBy       Guid (required, FK → AppUsers)
AmendedAt       DateTimeOffset
```

Creating an amendment is the *only* way a signed note's displayed content changes over time —
enforced by there being no other write path once `ClinicalNote.Status` leaves `Draft`.

## 3. Aggregate Boundaries

`ClinicalNoteTemplate` and `ClinicalNoteTemplateVersion` are their own aggregate roots (config
data, admin-managed, independent lifecycle from any patient). `ClinicalNote` is its own aggregate
root keyed by `PatientId`/`EncounterId`, same pattern as every Phase 2/4 clinical entity — no
`Patient.ClinicalNotes` navigation collection. `ClinicalNoteAmendment` is a genuine child of
`ClinicalNote` (it has no independent meaning without its parent note, unlike
`AnatomicalAnnotation`'s relationship to `AnatomicalFinding` which is presentation-only) — still
modeled as its own table/aggregate for the same performance reason (spec §98: don't force-load a
note's full amendment history just to show a note list), but always queried scoped to a
`ClinicalNoteId`.

## 4. Command/Query Map

`Features/Emr/ClinicalNoteTemplates/`:
- Commands: `CreateClinicalNoteTemplate`, `PublishClinicalNoteTemplateVersion` (creates a new
  `ClinicalNoteTemplateVersion` row from a submitted `FieldDefinitionsJson`, deactivates the
  previous active version for *new* notes only — never touches notes already referencing it).
- Queries: `ListClinicalNoteTemplates` (filterable by `NoteType`), `GetActiveTemplateVersion`
  (the version new notes should use for a given template).

`Features/Emr/ClinicalNotes/`:
- Commands: `CreateClinicalNoteDraft`, `UpdateClinicalNoteDraft`, `CompleteClinicalNote`,
  `SignClinicalNote`, `CosignClinicalNote`, `AmendClinicalNote`, `MarkClinicalNoteEnteredInError`.
  Deliberately one command per lifecycle transition (spec §90 "avoid building enormous
  handlers") rather than one generic `UpdateClinicalNoteStatus` — each transition has genuinely
  different authorization/validation needs (signing requires the signer to *be* the author or an
  authorized cosigner role; amending requires a reason; entering-in-error needs its own
  permission tier, see §5).
- Queries: `GetClinicalNoteById` (includes its amendment history), `ListClinicalNotesForPatient`
  (filterable by `NoteType`/`Status`), `ListClinicalNotesForEncounter`.

## 5. Permission Map

`emr:clinical-note-templates:read`, `emr:clinical-note-templates:write` (admin-tier — template
authoring is a governance action, not routine clinical work). `emr:clinical-notes:read`,
`emr:clinical-notes:write` (draft/complete/amend — the everyday clinical documentation actions),
`emr:clinical-notes:sign` (**separate from write** — spec §82's signature-integrity emphasis
means the ability to legally finalize a note is a distinct, higher-trust grant from the ability to
draft one; a trainee might have `write` but not `sign`, matching the real clinical workflow where
trainee notes require attending cosignature).

## 6. Timeline Integration

`ClinicalNoteSignedDomainEvent` (spec §91's named example) gets a `ClinicalTimelineEvent`-writing
handler (`emr.clinical_note.signed`), same pattern as every Phase 2/4 domain event.
`ClinicalNoteAmendedDomainEvent` similarly writes `emr.clinical_note.amended`. Draft
creation/updates do **not** hit the timeline — an in-progress draft is not yet a clinical fact
worth surfacing on the longitudinal record; only the signing (and later amendment) of a note is.

## 7. Why JSON for Template Field Definitions, Not a Relational Schema

A fully relational field-definition model (a `TemplateField` table with `FieldType`,
`Options`, `Order`, etc., plus a matching `NoteFieldValue` table for answers) was considered and
rejected for this phase: it's a legitimate design, but it's meaningfully more machinery than a
first working template engine needs, and the spec doesn't demand queryable individual field
values across notes (that would matter for population-health reporting — explicitly out of scope
per spec §103, "avoid running uncontrolled analytical scans against high-volume production
clinical tables" for exactly this kind of cross-note structured query). JSON-schema-in-a-column
for both the template definition and the answers is a well-established, proportionate pattern
here: it keeps the template engine genuinely configurable (spec §24's actual requirement) without
prematurely building a reporting-grade structured-data warehouse inside the operational schema.
If cross-note structured querying becomes a real requirement later (e.g. for Phase 17 Clinical
Decision Support rules that need to read specific field values), that's the trigger to introduce
a proper field-value table — not guessed at now.

## 8. Gate

Blueprint is coherent: the immutability-after-signing requirement has a concrete, enforced
mechanism (domain methods gated by `Status`, amendments as additive child rows), every spec §23
state is accounted for with an explicit transition, the template-versioning requirement is met
without inventing unneeded relational complexity, and the permission model reflects the real
distinction between drafting and legally signing a clinical document. Proceeding to
implementation.
