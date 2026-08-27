# Phase 18 — Interoperability — Blueprint

Runbook heading (terse): "Implement required adapters for: FHIR, HL7, DICOM, Terminology — based
on actual integration priorities." Per Decision #15, read the detailed numbered spec sections
before assuming scope: §71 (Clinical Terminology Strategy), §72 (Terminology Versioning), §73
(Interoperability architecture principles), §74 (FHIR Readiness), §75 (FHIR Version Strategy), §76
(Legacy HL7), §77 (DICOM).

## 1. Scope decision

This phase names four adapter categories. Evaluated each against "is there a real integration
target, or would building this be fabricating infrastructure with nothing real to prove it
against?" — the same test used for every prior honest-scope decision this build has made (Phase 8
drug interactions, Phase 15 malware scanning, Phase 16 oncology protocols, Phase 17's 7 undone
alert rules).

1. **Terminology (§71/§72) — already fully built, since before this session started.** Checked
   before assuming anything needed building (Decision #17's discipline): `ClinicalCode` (`Domain/
   ValueObjects/ClinicalCode.cs`) already captures `System`/`Code`/`Display`/`SystemVersion` —
   exactly §71's "Store terminology metadata: System, Code, Display, Version" — and its own
   doc-comment already cites §72's "don't silently remap historical clinical meaning" reasoning.
   Already used by 5 entities: `Diagnosis`, `Problem`, `AnatomicalFinding`,
   `PastMedicalHistoryEntry`, `FamilyHistoryEntry`. Nothing to build here. **Known, considered,
   NOT closed gap**: `Allergy.Allergen` and `MedicationOrder.MedicationName`/`GenericName` are
   plain strings, not `ClinicalCode` — key clinical concepts §71 says shouldn't be free-text-only.
   Not retrofitted in this phase: both entities are already shipped and tested across multiple
   phases (6 and 8), retrofitting a value object onto them is a bigger, riskier change than
   "Interoperability adapter" scope should cover, and doing it here (a phase that isn't really
   about allergy/medication modeling) risks exactly the kind of scope creep this build avoids.
   Flagged for whoever revisits Allergy/Medications modeling directly, not silently dropped.
2. **FHIR (§73/§74/§75) — real, bounded, read-only export mapping layer.** Builds genuine,
   testable "deliberate mapping/adaptation" (§74's own words) from real internal data to FHIR R4
   JSON shape for a curated subset of resources, not a full FHIR RESTful server. Scope:
   - **Built**: `Patient`, `Encounter`, `Condition` (from `Diagnosis`), `AllergyIntolerance` (from
     `Allergy`), `MedicationRequest` (from `MedicationOrder`) — the classic continuity-of-care
     minimum data set (problem list, allergy list, medication list, patient/encounter context),
     the same "always needed first" set real interoperability initiatives start with (C-CDA/CCD
     parity).
   - **Not built (documented gap, not silently dropped)**: `Observation`, `DiagnosticReport`,
     `ImagingStudy`, `Procedure`, `CarePlan`, `DocumentReference`, and the rest of §74's
     "resources such as" list — real candidates for a later pass once there's an actual FHIR
     consumer to validate the mapping against; mapping all ~25 listed resources speculatively,
     with no real external system ever consuming any of them, would be exactly the disproportionate
     scaffolding this build's discipline avoids.
   - **Read-only / export-only** — no endpoint accepts an incoming FHIR resource and translates it
     into a command. There is no real external FHIR client sending data into this system to build
     an import path against; building one anyway would be fabricated, untestable infrastructure.
   - **No FHIR SDK dependency.** Hand-rolled POCOs producing spec-correct FHIR R4 JSON, not the
     Firely `Hl7.Fhir.R4` SDK (a large validation/terminology engine, disproportionate for a
     5-resource read-only mapping demonstration) — same "small settings-driven implementation, not
     a bespoke heavy framework" call as Decision #16 (file storage).
   - **Explicit versioning (§75)**: routes live under `/emr/fhir/r4/...` (not bare `/emr/fhir/...`)
     so an R5 (or later) adapter can be added alongside without breaking this one or coupling the
     internal domain to one release.
3. **Legacy HL7 v2 (§76) — explicitly not built.** The spec's own words: *"Only implement actual
   message types when integration requirements are known."* No real lab/radiology/device/legacy
   hospital system is named anywhere in this entire build as an actual integration target. Building
   an ADT/ORM/ORU parser with no real message source to parse or consume its output would be
   fabricated infrastructure with nothing to prove it against — a spec-sanctioned gap, not a
   corner cut.
4. **DICOM (§77) — small, honest, additive fix.** `ImagingStudy` (Phase 7) already documents this
   exact gap in its own doc-comment ("deliberately does not model DICOM Study/Series/Instance") and
   already has `Modality` + `PatientId` (patient linkage) + `ExternalImageReference` (a PACS-URL/
   accession-number placeholder). §77 asks to "preserve Study/Series/Instance identifiers... where
   relevant" — add three new nullable string fields (`StudyInstanceUid`, `SeriesInstanceUid`,
   `SopInstanceUid`) so the schema has somewhere to put these values when a real PACS/DICOM source
   provides them, without building a fake DICOMweb client or duplicating PACS functionality (§77's
   explicit warning). Settable only on the existing external-study path (`IsExternal=true`), since
   that's the only realistic route these values would arrive through today.

## 2. What gets built

- `ImagingStudy`: 3 new nullable fields + constructor params, EF config, DTO, query projection,
  command + validator threading. Migration.
- New `Features/Emr/Interoperability/` (mapping functions + queries, no commands — nothing here
  writes):
  - `FhirR4/` POCOs: `FhirPatient`, `FhirEncounter`, `FhirCondition`, `FhirAllergyIntolerance`,
    `FhirMedicationRequest` (+ shared `FhirCoding`/`FhirCodeableConcept`/`FhirReference`/
    `FhirIdentifier` building blocks) — minimal fields, not full FHIR R4 fidelity, but
    spec-shaped and correctly populated from real data (including real `ClinicalCode` → `Coding`
    mapping, which is the "Terminology" adapter surfacing in practice).
  - One query per resource (`GetPatientFhirQuery`, `GetEncounterFhirQuery`,
    `GetConditionFhirQuery`, `GetAllergyIntoleranceFhirQuery`, `GetMedicationRequestFhirQuery`),
    each `Result<T>` over its FHIR POCO, gated by the existing resource's own read permission
    (`emr:patients:read`, `emr:encounters:read`, `emr:diagnoses:read`, `emr:allergies:read`,
    `emr:medications:read`) — no new permission codes, since exporting a resource is the same
    trust level as reading it internally.
  - `InteroperabilityController` (`GET /emr/fhir/r4/Patient/{id}`, `.../Encounter/{id}`,
    `.../Condition/{diagnosisId}`, `.../AllergyIntolerance/{id}`, `.../MedicationRequest/{id}`).
- No frontend UI — this is a machine-to-machine export API, not a clinician-facing screen (no
  chart tab; nothing analogous exists for any prior phase's read-only export capability either).
- Tests: Domain tests for the 3 new `ImagingStudy` fields; Application tests for each FHIR mapping
  query asserting the produced JSON-shape POCO's fields against known input data.

## 3. What does not get built (explicit gap summary)

| Item | Status | Why |
|---|---|---|
| `Allergy`/`MedicationOrder` → `ClinicalCode` | Not done | Retrofit risk to shipped features, out of proportion for this phase |
| FHIR resources beyond the 5 core ones | Not done | No real consumer to validate against; the 5 built cover the CCD minimum data set |
| FHIR write/import endpoints | Not done | No real external FHIR client to receive from |
| Full FHIR RESTful conformance (`_search`, `Bundle`, `CapabilityStatement`) | Not done | Disproportionate without a real conformance requirement |
| HL7 v2 (ADT/ORM/ORU) | Not done | Spec explicitly defers this until integration requirements are known |
| DICOMweb retrieval / PACS viewer integration | Not done | No real PACS to integrate against; §77 explicitly warns against duplicating PACS functions |
