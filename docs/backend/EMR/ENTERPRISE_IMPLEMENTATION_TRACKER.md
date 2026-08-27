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

- **P1 — Reference data foundation** ⏳: entities + configs + migration + seeders (starter
  clinical content incl. common ICD-style diagnoses, routes, frequencies, units, allergens,
  reactions, specialties, reason-code families) + lookup/search APIs + admin CRUD APIs +
  ClinicalLookupComponent + Reference Data admin screens.
- **P2 — Retrofit existing clinical records to structured entry**: allergies, diagnoses,
  medications/prescriptions, lab orders, radiology/imaging, procedures, encounters, referrals —
  FK + snapshot columns, forms switched to lookups, "Structured + Notes" pattern everywhere.
- **P3 — Missing clinical domains (spec coverage)**: problem list §16, ADT §8, chief
  complaint/HPI §9–10, histories §11–14, immunizations §48, devices/implants §51, wounds §53,
  consents §55, documents metadata §54, MAR §32, intake/output §25, care plans §60, order
  lifecycle/order sets §27–28, consultations §41, triage/ED §43–44, discharge summary §57–58,
  follow-ups §59, handover §69 — scoped by what the audit shows is missing.
- **P4 — Chart/UX alignment**: chart tabs per §4, summary dashboard per §5, timeline filters §6,
  patient lists §66, provider/nurse dashboards §67–68.
- **P5 — Platform & safety seams**: domain events §81, workflow-platform seams §90 (record
  correction, co-sign), notifications §91 via shared platform, audit expansion §75, duplicate
  patient detection §3.
- **P6 — Finalize**: full build+lint+test, merge to main, single deploy, production verification.

## Section status (§1–107)

Filled in as the audit lands and work proceeds — see the per-phase commits on the branch.
