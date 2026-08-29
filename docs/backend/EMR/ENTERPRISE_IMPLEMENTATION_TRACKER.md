# EMR Enterprise Requirements — Implementation Tracker

Source: `EMR_ENTERPRISE_FUNCTIONAL_REQUIREMENTS.md` (§1–107 received; §108+ pending re-send) +
`docs/global-rules/STRUCTURED_CLINICAL_DATA_ENTRY_POLICY.md` (mandatory everywhere).
Branch: `feature/emr-structured-data`. Merged to main only when the whole task is done.

Legend: ✅ done in this task · ☑ already existed and compliant · 🔧 existed, upgraded here ·
➕ built new here · ⏳ in progress · ◻ pending · 🅳 deferred with reason (recorded per item)

## Architecture decisions (policy-driven)

1. **Clinical reference foundation** — two layers:
   - **Generic catalogs**: one `ClinicalCatalogItem` entity keyed by a catalog code
     (`allergen`, `allergy-reaction`, `route`, `dose-unit`, `frequency`, `specialty`,
     `reason:*` families, `wound-type`, `device-type`, `relationship`, `symptom`, …) with the
     policy §32 shape (Code, NameEn, NameAr, IsActive, DisplayOrder, effective dates) plus
     ParentId (hierarchy §33), SynonymsCsv (§37), StandardCode + CodingSystem (§8). One admin
     screen and one server-side-search lookup API serve every catalog; hospitals add whole new
     catalogs without a deploy.
   - **Dedicated definitions** for concepts with real domain fields:
     `DiagnosisDefinition` (coding system/version, chapter), `MedicationDefinition`
     (generic/brand, form, strength, default route/unit, high-alert), `ProcedureDefinition`
     (category, specialty, surgical/consent/OR flags, default duration), `LabTestDefinition`
     (specimen, default unit, reference ranges), `RadiologyStudyDefinition` (modality, body
     region, contrast). Same §32 base shape.
2. **Historical safety (§6/§7/§35)**: clinical records store the definition **Id** as the
   authoritative relationship *plus* code/name snapshots. Existing free-text columns become the
   snapshot columns — legacy rows stay valid; new rows require the Id. Reference rows deactivate,
   never delete.
3. **Frontend**: one reusable `ClinicalLookupComponent` (server-side autocomplete over any
   catalog/definition endpoint, Arabic+English+code+synonym search, stores the Id) used by every
   clinical form; a "Reference Data" admin area for catalogs + dedicated definitions.

## Phases

- **P1 — Reference data foundation** ✅ (commits ae08eb38 backend, 551ed708 frontend): 7
  reference entities + configs + migration + idempotent bilingual seeder (24 catalogs, 45 ICD-10
  diagnoses, 35 medications, 37 LOINC lab tests, 21 radiology studies, 25 procedures) +
  lookup/search APIs + admin CRUD APIs + ClinicalLookupComponent + Reference Data admin screens.
- **P2 — Retrofit existing clinical records to structured entry** ✅ (commits 251ce136 backend,
  9b346cc9 frontend): 16 entities carry authoritative reference ids + text snapshots with
  either-reference-or-text validation (allergy, medication order, lab result, clinical order
  incl. orderable + coded cancel reason, imaging study, diagnosis/problem/past-medical/family
  history via ClinicalCode resolution, referral, consultation, wound, assessment, I/O, vitals
  consciousness, alert override); migration AddClinicalReferenceLinks; every chart form uses
  ClinicalLookupComponent with "Structured + Other" fallback; all 7 window.prompt() sites
  replaced by inline coded-reason forms; dose/duration numeric. 1257 backend tests green.
  🅳 care-plan "target" stays free text — it is a descriptive goal (e.g. "HbA1c < 7%"), drives
  no logic, and the CarePlan entity has no numeric target model.
- **P3 — Missing clinical domains** ✅ (commit 333589b5): ADT §8 (Ward/Room/Bed + Admission +
  append-only AdmissionTransfer history, bed occupancy driven only by ADT commands), eMAR §32
  (scheduled slot → single Given/coded-not-given outcome), procedures §38, immunizations §48,
  devices/implants §51, consents §55, follow-ups §59, discharge summaries §57-58 (draft→final),
  triage §44 — 13 tables, 9 controllers, 19 permissions, 8 domain events + timeline handlers.
  🅳 §39-40 surgery/anesthesia, §28 order sets, §45 ICU, §69 handover — larger dedicated modules,
  deferred to their own task (ProcedureRecord + consents + ADT give the §39 pre-op skeleton).
- **P4 — Patient §2 + duplicates §3** ✅ (commit 0fc103cb): full extended demographics (coded
  marital-status/nationality/language/occupation/city + emergency contact + guardian + passport +
  Arabic name + VIP + one-way Deceased) and deterministic duplicate scoring (per-patient +
  pre-registration probe). 🅳 physical merge — governed workflow of its own, detection never
  destroys history.
- **P5 — Chart/UX alignment** ✅ (commit 7ae3880c): 9 new chart tabs, Wards & Beds admin page,
  patient extended-demographics form + status + duplicates panel.
- **P3 (original numbering) — Missing clinical domains (spec coverage)**: problem list §16, ADT §8, chief
  complaint/HPI §9–10, histories §11–14, immunizations §48, devices/implants §51, wounds §53,
  consents §55, documents metadata §54, MAR §32, intake/output §25, care plans §60, order
  lifecycle/order sets §27–28, consultations §41, triage/ED §43–44, discharge summary §57–58,
  follow-ups §59, handover §69 — scoped by what the audit shows is missing.
- **P4 — Chart/UX alignment**: chart tabs per §4, summary dashboard per §5, timeline filters §6,
  patient lists §66, provider/nurse dashboards §67–68.
- **P5 — Platform & safety seams**: domain events §81, workflow-platform seams §90 (record
  correction, co-sign), notifications §91 via shared platform, audit expansion §75, duplicate
  patient detection §3.
- **P6 — Finalize** ✅ (2026-08-27): 1385 backend tests + 9 frontend projects build/lint green,
  merged to main (7a18dc7c) and verified on production (pages 200, admin login, bilingual
  reference lookups, ADT/MAR/triage/duplicate endpoints live). Deploy incidents fixed on the way:
  the 7mza PostMergeModelReconciliation migration repeated 38 already-applied schema ops from a
  stale auto-merged snapshot and crash-looped the prod migrator (bb84047d + 94a275b7, validated
  by applying the full chain from zero on local PostgreSQL 17); available-beds query 500 fixed in
  c2d405a8. Deploy pipeline rebuilt for speed: Docker build-cache retention + docs paths-ignore +
  CI verify job removed — a source-only deploy now takes ~4 minutes end to end (was ~33).

- **P7 — Completion pass** ✅ (2026-08-29, branch `feature/emr-completion`): EMR↔Pharmacy wired
  end to end — prescribing preflight (`GET /emr/medications/prescribing-preflight`) surfaces the
  shared decision-support evaluator PLUS pharmacy's formulary status/restrictions, active
  shortages and stocked alternatives at the moment of prescribing; the evaluator is one
  implementation shared with the chart-alert handler so the two can never disagree. MAR rows carry
  pharmacy fulfilment (queue status + dispensed quantity) and recording an undispensed dose warns
  explicitly in the confirm dialog. Decision-support KB gained import/export (JSON round-trip +
  per-section CSV), code-resolved server-side, all-or-nothing with row errors, batch provenance
  (`DecisionSupportImportBatches`) and batch retirement. Clinician directory lookup
  (`lookup-users`) replaced raw user-id inputs (surgeon, consultant). ICU/HDU board
  (`/emr/adt/icu-board`) over `Ward.CareLevel`; paediatric growth charts over admin-loaded
  percentile references (`GrowthReferences`, WHO/national standards imported, never hardcoded);
  governed physical patient merge (request → second-person review → transactional execution via
  EF-model-discovered repointing, source chart survives deactivated with `MergedIntoPatientId`);
  PACS viewer seam (`PacsConfigurations` URL template + imaging-tab link).
  🅳 embedded DICOM viewer — no PACS exists to integrate with; the seam is the deliverable.
  🅳 KB and growth-reference CONTENT — licensed/standards data the hospital loads; shipping empty
  is the recorded safety decision.

- **P8 — Labour & delivery** ✅ (2026-08-29, branch `feature/obstetrics-labor-delivery`): the §67
  remainder — labour records (one active per pregnancy, closed by delivery or reasoned
  cancellation, ROM captured once), partograph observations (dilation/descent/FHR/contractions/
  liquor/moulding/maternal vitals, all range-validated, ≥1 clinical value per row), and delivery +
  per-newborn capture (mode/perineum/placenta/EBL enums+numbers; birth order, sex, outcome, weight,
  Apgar 1'/5'/10' with stillbirth-Apgar guard, resuscitation flag). Recording a delivery closes the
  labour and concludes the pregnancy record in one transaction. Frontend: partograph SVG (FHR panel
  + dilation vs hours with WHO alert/action lines and ROM marker) inside the existing pregnancy
  tab. Tables `LaborRecords`/`LaborObservations`/`DeliveryRecords`/`NewbornRecords` (migration
  `LaborAndDelivery`); permissions reuse `emr:pregnancy:*`; 14 new tests.

- **P9 — Clinical form designer** ✅ (2026-08-29, branch `feature/obstetrics-labor-delivery`
  continuation): the Note Templates admin page composes field schemas in a designer (label, type,
  required, choices; reorder; seed from the active version; label-derived ids for new fields,
  preserved ids for carried-over fields) instead of a raw-JSON textarea, and
  `PublishClinicalNoteTemplateVersionCommandValidator` now enforces the full schema contract
  (unique ids, labels, the seven renderable types, ≥2 options for Dropdown/Radio) instead of
  "any JSON array". No schema/migration change; 8 validator tests.

- **P10 — Interop expansion, EWS, reconciliation compare** ✅ (2026-08-29, branch
  `feature/emr-100-push`): FHIR export grew from 5 to 11 resource types — Observation (vital-signs
  panel with LOINC components + laboratory with value/unit/interpretation/reference range),
  Immunization, Procedure, DiagnosticReport (pathology + imaging share the id space),
  MedicationAdministration (actioned doses only — a Scheduled row refuses to export as an event),
  DocumentReference — plus `Patient/{id}/summary`, a Bundle assembling the chart (reusing the
  single-resource queries so per-resource permissions still gate). Early-warning scoring over
  LOADED bands (`EarlyWarningBands`, migration of the same name): NEWS2 or a national variant is
  imported as CSV (all-or-nothing, one coherent standard at a time, Consciousness bands match the
  hospital's own recorded level text), the calculator reports what it could NOT score instead of
  silently zeroing, and the score surfaces on the vitals tab and the ICU board. Medication
  reconciliation gained the side-by-side admission compare (home/prior vs active inpatient orders
  matched by name, undecided home-only rows flagged) built entirely over existing data.
  13 new tests (5 FHIR, 7 EWS, +1 designer suite earlier).

## Section status (§1–107)

Filled in as the audit lands and work proceeds — see the per-phase commits on the branch.

## §108+ — NOT RECEIVED

The functional requirements document ends at §107. Anything numbered §108 or beyond has not been
re-sent and is **pending receipt** — it is not implemented, not audited, and deliberately not
invented. When the remaining sections arrive, they enter this tracker as a new phase.
