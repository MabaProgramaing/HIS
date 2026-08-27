# Phase 7 Blueprint — Orders and Results

Source: Master spec §33 (Physician Order Entry), §34 (Order Life Cycle), §35-37 (Laboratory
Results/Trends/Critical Values), §38-40 (Radiology/Medical Imaging/External Images), §41
(Pathology). Also listed as four separate bounded domains in §5 (Physician Orders, Laboratory
Results, Radiology/Medical Imaging, Pathology Results) — confirms these are four entities, not
one giant "orders" blob (spec §5 explicitly: "Avoid giant service classes or giant entities
covering all domains").

## 1. Scope decisions

**Result viewing, not a LIS/PACS.** §35 is explicit: "The EMR is not required to duplicate the
internal operation of a separate Laboratory Information System unless explicitly requested" and
§7/Phase 7 itself says "Do not build unnecessary LIS/PACS internals." This phase builds clinical
order tracking and result *recording/viewing* inside the EMR's own data model — not lab
instrument interfaces, not a DICOM/PACS server.

**DICOM/PACS (§39) is deferred, not built.** §39 itself hedges with "Evaluate support for...
according to actual integration requirements" — there is no real PACS to integrate with here.
`ImagingStudy` stores the report/impression/findings as EMR-native text plus an optional
`ExternalImageReference` string for a URL/accession number a real PACS viewer could resolve
later; it does not model DICOM Study/Series/Instance hierarchy. Documented gap, matching how
Phase 5 deferred RepeatingSection/CalculatedValue template fields.

**Critical lab values (§37): tracked, not a rule engine.** §37 asks for "configurable critical-
value rules" triggering "clinical alert / acknowledgement workflow / notification / escalation."
A configurable rule engine is Clinical Decision Support (Phase 17), deliberately deferred there
project-wide (see Phase 6 blueprint's identical reasoning for vitals abnormal flags). What this
phase builds honestly: `LaboratoryResult.CriticalFlag` is a field the recorder sets (matches
spec's literal field list — "Critical flag" is listed as a field to *support*, not to derive from
rules), plus acknowledgement tracking (`CriticalAcknowledgedBy`/`CriticalAcknowledgedAt`) and a
command to acknowledge it — the concrete, non-rule-engine form of §37's "acknowledgement
workflow" tracking.

**Medication orders**: `ClinicalOrder.OrderType` includes `Medication` per spec §33's literal
list (so the generic order shell is complete), but medication-specific fulfillment/reconciliation
(§42-44) is explicitly Phase 8's scope — this phase only tracks the order shell, not dispensing or
administration.

## 2. Entities (all `AuditableEntity`, schema `emr`)

### `ClinicalOrder`

The generic CPOE (computerized physician order entry) shell — one shape for every order type per
spec §33, since the fields listed (patient, encounter, ordering provider, type, priority, dates,
indication, instructions, status, cancellation reason, related diagnosis) are identical across
order types. Type-specific detail lives in the result entities below (`LaboratoryResult`/
`ImagingStudy`/`PathologyReport`), each referencing back via `ClinicalOrderId`.

```
PatientId            Guid (required)
EncounterId          Guid (required -- an order is always placed during a specific encounter)
OrderType            enum (Laboratory, Imaging, Medication, Procedure, Consultation, Diet,
                     Activity, Monitoring, Nursing, RespiratoryTherapy, Other) -- spec §33
Priority              enum (Routine, Urgent, Stat)
OrderingProviderId    Guid (FK -> AppUsers)
OrderedAt              DateTimeOffset
RequestedAt            DateTimeOffset? (when the order should be carried out, if different from
                       OrderedAt)
ClinicalIndication     string (required)
Instructions           string?
Status                 enum (Draft, Placed, Accepted, Scheduled, InProgress, Completed, Resulted,
                       Cancelled, Discontinued) -- spec §34's exact state list
CancellationReason     string? (required when Status becomes Cancelled/Discontinued)
RelatedDiagnosisId     Guid? (FK -> Diagnoses, optional)
```

Domain methods: `Create` (raises `ClinicalOrderPlacedDomainEvent`), `Accept`/`Schedule`/
`StartProgress`/`Complete` (straightforward forward transitions), `Cancel(reason)`/
`Discontinue(reason)` (require a reason, raise `ClinicalOrderStatusChangedDomainEvent`) --
mirrors `Encounter`'s existing forward-only status-transition style, not `ClinicalNote`'s heavier
sign/amend lifecycle, since an order isn't a legal attestation document.

### `LaboratoryResult`

```
PatientId              Guid (required)
ClinicalOrderId         Guid (required -- spec §35 lists "Laboratory order" as a result field)
Domain                  enum (Hematology, Chemistry, Microbiology, Serology, Immunology,
                        BloodBank, Cytology, MolecularDiagnostics, Other) -- spec §35
TestName                 string (required)
Panel                    string?
SpecimenInfo              string?
CollectedAt               DateTimeOffset?
ResultedAt                DateTimeOffset?
NumericResult             decimal?
TextResult                string?
Unit                      string?
ReferenceRange            string? (kept as display text, not two decimal bounds -- lab reference
                          ranges are often non-numeric, e.g. "Negative" or "<5", so a free-text
                          range matches real lab reports better than forcing a numeric pair)
AbnormalFlag              bool (recorded, not derived -- spec lists it as a field to support)
CriticalFlag              bool (recorded; see §1 "Critical lab values" above)
Interpretation            string?
Status                    enum (Preliminary, Final, Corrected, Cancelled, EnteredInError)
PerformingLaboratory       string?
VerifiedBy                 Guid? (FK -> AppUsers)
VerifiedAt                 DateTimeOffset?
Comments                   string?
CorrectsResultId            Guid? (FK -> LaboratoryResults, self-referencing -- spec's "Corrected
                            result" field: a Corrected-status result points back at the result it
                            replaces, the original is never overwritten, matching the codebase's
                            established never-silently-rewrite-history principle)
CriticalAcknowledgedBy       Guid?
CriticalAcknowledgedAt       DateTimeOffset?
```

Domain methods: `Create` (raises `LaboratoryResultRecordedDomainEvent`), `Verify` (Preliminary ->
Final), `Correct` (creates a new `LaboratoryResult` via a static factory referencing the original
via `CorrectsResultId`, rather than mutating -- same non-destructive-correction pattern as
`ClinicalNoteAmendment`, just modeled as a linked new row instead of a child entity since a
"corrected result" is itself a first-class result), `AcknowledgeCritical` (only valid when
`CriticalFlag` is true, raises `CriticalLabResultAcknowledgedDomainEvent`).

### `ImagingStudy`

```
PatientId              Guid (required)
EncounterId             Guid? (optional -- some studies, especially external ones, aren't tied to
                        a specific internal encounter)
ClinicalOrderId          Guid? (optional for the same reason as EncounterId -- an external/
                         imported study per spec §40 may have no internal order behind it)
Modality                  enum (XRay, CT, MRI, Ultrasound, Mammography, Fluoroscopy,
                          NuclearMedicine, PET, Other) -- spec §38
BodyPart                  string (required)
Laterality                 enum (reuses the existing Laterality enum from AnatomicalFinding --
                           Left/Right/Bilateral/NotApplicable, same real-world concept)
RequestedAt                 DateTimeOffset?
PerformedAt                 DateTimeOffset?
OrderingProviderId           Guid (FK -> AppUsers)
Indication                   string (required)
Status                       enum (Ordered, Scheduled, InProgress, Completed, Reported, Cancelled)
RadiologistId                 Guid? (FK -> AppUsers)
Report                        string?
Impression                    string?
Findings                      string?
RelatedDiagnosisId              Guid? (FK -> Diagnoses)
ExternalImageReference           string? (URL/accession-number placeholder for a real PACS
                                 viewer -- see §1 "DICOM/PACS is deferred")
IsExternal                       bool (spec §40 -- true for studies performed outside the
                                 hospital and imported/referenced rather than internally ordered)
SourceFacility                    string? (required when IsExternal, spec §40's "Source facility")
```

Domain methods: `Create` (raises `ImagingStudyOrderedDomainEvent`), `RecordReport` (Completed ->
Reported, sets Report/Impression/Findings/RadiologistId, raises
`ImagingStudyReportedDomainEvent`), `ChangeStatus` (forward transitions + Cancel).

### `PathologyReport` + `PathologyReportAmendment`

```
PathologyReport:
PatientId               Guid (required)
ClinicalOrderId          Guid? (optional -- some specimens are collected during a procedure
                         without a standalone pathology order)
SpecimenDescription       string (required)
CollectedAt                DateTimeOffset?
GrossDescription            string?
MicroscopicDescription       string?
Diagnosis                     string?
FinalInterpretation            string?
PathologistId                   Guid? (FK -> AppUsers)
Status                          enum (Preliminary, Final, Amended)
ReportedAt                       DateTimeOffset?

PathologyReportAmendment (child entity, additive-only -- mirrors ClinicalNoteAmendment exactly,
same spec §41 "maintain version history for corrected pathology reports" requirement):
PathologyReportId    Guid (FK -> PathologyReports)
AmendedText            string
Reason                  string
AmendedBy                 Guid (FK -> AppUsers)
AmendedAt                  DateTimeOffset
```

Domain methods on `PathologyReport`: `Create` (raises `PathologyReportRecordedDomainEvent`),
`Finalize` (Preliminary -> Final), `Amend` (Final -> Amended, appends a
`PathologyReportAmendment`, raises `PathologyReportAmendedDomainEvent`) -- same pattern as
`ClinicalNote.Amend`.

## 3. Timeline integration

New `ClinicalTimelineEventTypes` constants: `OrderPlaced`, `OrderStatusChanged`,
`LaboratoryResultRecorded`, `CriticalLabResultAcknowledged`, `ImagingStudyReported`,
`PathologyReportRecorded`, `PathologyReportAmended`.

## 4. Permissions

`emr:orders:read`/`emr:orders:write`, `emr:lab-results:read`/`emr:lab-results:write`,
`emr:imaging:read`/`emr:imaging:write`, `emr:pathology:read`/`emr:pathology:write` -- no separate
"sign" tier for any of these (unlike `emr:clinical-notes:sign`); verification/finalization is
gated by the ordinary `:write` permission, consistent with how Phase 6's Allergy/VitalSigns/
Assessment entities work (only `ClinicalNote` earned a distinct sign-tier permission, because it
is specifically a legal attestation document).

## 5. Frontend

Four new chart tabs (Orders, Lab Results, Imaging, Pathology) following the Phase 2-6 pattern,
built with PrimeNG from the start per the current EMR-frontend direction (PROGRESS.md Decision
#8): `p-select` for enum dropdowns, `p-table` for lists, `p-inputnumber` for the lab numeric
result field, `inputId`+`for` label pairing. Orders tab doubles as the entry point for
Lab/Imaging/Pathology results (an order must exist before most results can be recorded, matching
the real clinical workflow spec §25's outpatient workflow describes).
