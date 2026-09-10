# Clinical Reference Data Assessment

**Date:** 2026-09-10
**Scope:** EMR, pharmacy and laboratory reference layers
**Baseline:** `main` @ 7253a301
**Method:** source and seeder read. No production database query — no SQL access exists outside the
container host, and `diagnose.yml` only tails logs.

Published summary: https://claude.ai/code/artifact/8ad3c363-8684-4a1d-adac-fbbdaea4a66a

---

## Verdict

The architecture for clinical reference data is good. Five dedicated definition masters, a generic
admin-managed catalog engine, 55 seeded controlled vocabularies, bilingual Ar/En throughout, soft
deactivation instead of deletion, and 49 clinical fields across the EMR bound to catalog identifiers
rather than typed text. The safety knowledge bases are modelled honestly — loaded, never hardcoded,
and every rule must name its source.

The content is a demonstration set, not an operational one. 45 diagnoses, 35 medications, 37 lab
tests. Every clinical knowledge base ships with zero rows, and there is no bulk import path for the
five masters. Coding is a pair of unvalidated free-text strings, so nothing binds to ICD-10, SNOMED,
LOINC, RxNorm or ATC in a machine-resolvable way.

---

## What ships loaded

`ClinicalReferenceSeeder`, `PharmacyReferenceSeeder` and `AnatomicalStructureSeeder` run
unconditionally on API startup in **every** environment (`Program.cs:203-209`), idempotent per code.

| Asset | Rows | Notes |
|---|---:|---|
| Controlled vocabularies | 55 catalogs, ~669 items | 39 EMR (incl. hierarchical `visit-reason`) + 16 pharmacy |
| DiagnosisDefinition | 45 | ICD-10 labelled, version string `"2019"` |
| MedicationDefinition | 35 | generic, form, strength, default route and dose unit |
| LabTestDefinition | 37 | LOINC-coded |
| ProcedureDefinition | 25 | consent / OR / anaesthesia flags + default duration |
| RadiologyStudyDefinition | 21 | modality, region, contrast |
| AnatomicalStructure | 33 | system, region, laterality support |
| Visit reasons | 115 | 19 department parents + 96 reasons |

## What ships empty (import-only, no seeder)

`DrugInteractionRule`, `AllergyCrossReactivityRule`, `MedicationDoseRule`, `GrowthReference`,
`EarlyWarningBand`, and the entire pharmacy drug catalog (`MedicationConcept`, `MedicationProduct`,
`FormularyEntry`).

---

## Findings

### 01 — Terminology is two unvalidated strings (architectural, high)

Every master and catalog item carries `StandardCode` + `CodingSystem` as free text (diagnoses add
`CodingSystemVersion`). Nothing validates the code, constrains the system, or stores a value set.

Leaks into interop: `ClinicalReferenceResolver.cs:104` copies `CodingSystem` verbatim into the
`ClinicalCode` snapshot (falling back to the literal `"local"`), and
`GetConditionFhirQueryHandler.cs:49` passes that straight into `FhirCoding.system` — a field FHIR R4
requires to be a URI. Receivers get `"ICD-10"` where they expect
`http://hl7.org/fhir/sid/icd-10`. Same for AllergyIntolerance, MedicationRequest, Procedure.

`ClinicalCode.cs` already acknowledges "No terminology server is integrated yet".

### 02 — No bulk import for the five definition masters (blocks go-live, high)

`DefinitionAdminCommands` and `CatalogAdminCommands` expose only Create / Update / SetActive, one
row at a time. No CSV/JSON import, no upsert-by-code, no batch. A hospital cannot load a real
ICD-10, a national formulary, or its own lab compendium.

The pattern already exists in the codebase and simply was not applied here —
`ImportDecisionSupportRulesCommand`, `ImportGrowthReferenceCommand` and
`ImportEarlyWarningBandsCommand` all have row-level error reporting and retirable batches.

### 03 — Every clinical knowledge base is empty (clinical, high)

No seeder touches the five knowledge tables. A fresh deployment raises no interaction, cross-
reactivity or dose alerts, plots no growth percentile, and computes no early-warning score — while
the medication, allergy, vitals and paediatric screens are fully built.

The design intent is correct and documented (the system must not invent clinical knowledge; rules
are hospital-owned, sourced reference data; the screens state that silence means an empty knowledge
base). But none of it works until someone licenses and loads a drug knowledge base and the WHO
growth standards.

**Blocked on your decision:** which drug interaction / cross-reactivity source is licensed
(commercial DB vs pharmacy-authored), which growth standard, which early-warning variant, which
triage scale. Procurement and clinical governance, not engineering — flagged, not guessed.

### 04 — Seeded medications carry no therapeutic class (defect, high)

`SeedMedicationsAsync` calls `MedicationDefinition.Create` positionally and stops before the two
trailing optional parameters, leaving `TherapeuticClassItemId` and `TherapeuticClass` null on all 35
medications. The `therapeutic-class` catalog is seeded with 28 classes immediately above in the same
file and goes entirely unused.

Both `DrugInteractionRule` and `AllergyCrossReactivityRule` support class-level matching so a
hospital can write "NSAIDs × anticoagulants" once. Against the seeded catalog, those rules match
nothing. `DecisionSupportCoverageDto` already measures this and would report
`MedicationsWithATherapeuticClass = 0` of `TotalMedications = 35`.

**Fix:** add a class code to each seed row and resolve it against the `therapeutic-class` catalog,
as `MedicationConcept` already does.

### 05 — Morphine seeded as non-controlled; both flags are dead anyway (defect, medium)

The same positional call leaves `isControlled` at its `false` default, so `MED-MORPH10` (Morphine
10 mg) and `MED-TRAMADOL50` are recorded as not controlled. High-alert is set correctly on morphine,
insulin, warfarin, enoxaparin, potassium chloride.

The wider issue: `MedicationDefinition.IsControlled` and `IsHighAlert` are written by the admin
screen, returned in DTOs, rendered as a checkbox and a table column — and read by **no** ordering,
administration or alerting code anywhere in the EMR. Write-only fields.

Real controlled-drug handling lives on the pharmacy side (`MedicationConcept.IsControlled` +
`ControlledCategoryItemId`, feeding the controlled drug register), which is correct. So the EMR pair
is either dead weight to delete or an unfinished integration to complete. Since prescribing happens
in the EMR, a high-alert medication should at minimum mark the order.

### 06 — The API still accepts free text where a catalog id is optional (policy, medium)

All 49 catalog-bound fields use a nullable `…ItemId` plus a text snapshot, and validators make the
text required only when the id is absent:

```csharp
RuleFor(x => x.Allergen).NotEmpty().MaximumLength(300).When(x => x.AllergenItemId is null)
```

The frontend closes this properly (`clinical-lookup.component.ts` sets PrimeNG `forceSelection`, and
only real selections reach the model), but any direct API caller or integration can post
uncontrolled text into an allergen, diagnosis, referral reason or wound type.

The snapshot itself is right and should stay — it preserves historical meaning across renames. What
is missing is a per-field decision on whether the id is mandatory, enforced at the boundary rather
than in the UI. Genuine "other" cases should route to an explicit `OTHER` catalog item plus a
narrative note, which several catalogs already provide.

### 07 — Lab tests are flat: one global range, no panels, no analytes (modelling, medium)

`LabTestDefinition` holds a single `ReferenceRangeLow` / `ReferenceRangeHigh` pair as strings, with
no partition by sex, age band, pregnancy state, specimen or method. The seeded haemoglobin range of
12–17.5 g/dL is the two adult sexes merged into one interval — wrong for a neonate, a child and a
pregnant patient alike.

`RecordLaboratoryResultCommandHandler` copies the definition's range onto the result as a display
string, but nothing compares the numeric result to it: `AbnormalFlag` and `CriticalFlag` arrive as
booleans on the command, asserted by the caller rather than derived.

No panel structure either — `CBC` is a single definition row and `LaboratoryResult.Panel` is a free
string, so a complete blood count cannot be expressed as a parent with haemoglobin, WBC and platelet
components. And there are no critical-value thresholds as reference data, despite a fully
implemented critical-result acknowledgement workflow.

### 08 — Assessment scales exist as names, not instruments (modelling, medium)

The `assessment-type` catalog names seven real instruments (Morse, Braden, Pain NRS, GCS, NEWS2,
MUST, CTAS). `Assessment` then stores `decimal? Score`, free-text `Interpretation` and free-text
`Findings`. No definition of items, per-item options, scoring arithmetic or risk bands.

A nurse types a Braden score rather than answering its six subscales; the system cannot recompute or
validate it; a score of 40 is accepted for a scale whose maximum is 23; the risk band is narrative.
This is the clearest remaining violation of the structured-data policy inside the EMR — a scored
instrument is exactly the "repeating structured section" the policy names.

### 09 — Triage acuity is an unbound integer (modelling, low)

`TriageAssessment.AcuityLevel` is a plain `int`. Presenting complaint and consciousness level are
properly catalog-bound, but the acuity scale is not reference data: no catalog of levels, no name or
colour per level, no target time-to-physician, no way to adopt ESI instead of CTAS. `ed-board.page.ts:80`
hardcodes `acuityLevel <= 2` as the escalation threshold, baking one scale's semantics into the UI.

### 10 — No immunisation schedule; units are labels, not UCUM (modelling, low)

The `vaccine` catalog holds ten vaccines with no CVX codes, no antigen composition, no dose series.
`Immunization.DoseNumber` and `NextDoseDueOn` are typed by hand, so the system cannot say which dose
is due, flag an overdue child, or produce an immunisation card — despite paediatrics being a seeded
department with a "Vaccination" visit reason.

`dose-unit` and `unit-of-measure` are display labels with no UCUM binding and no conversion factors.
`MedicationDoseRule` works around this by only applying to orders written in the same unit — correct,
but a 1 g order escapes a rule written in mg.

---

## What is genuinely strong

- **Bilingual from the schema up.** Every catalog item and definition carries `NameEn` and `NameAr`,
  with real clinical Arabic in the seed data, not machine translation. Descriptions are bilingual too.
- **New vocabularies are configuration.** An administrator creates a catalog and fills it without a
  deployment. Concepts needing real domain fields get a dedicated master, and the boundary between
  the two is stated explicitly in `ClinicalCatalog`'s doc comment.
- **Nothing is hard-deleted.** Catalogs, items and definitions deactivate. System catalogs cannot be
  deactivated at all. Clinical records keep a text snapshot alongside the identifier.
- **Knowledge is sourced and retirable.** Every rule must name where it came from; an unsourced rule
  is rejected at construction. Imports form retirable batches. Coverage is measured and exposed.
- **The pharmacy drug model is excellent.** `MedicationConcept` carries ingredients, routes,
  synonyms, LASA group, controlled category, pregnancy category, renal and hepatic adjustment,
  neonatal and paediatric applicability, antimicrobial restriction level. `FormularyEntry` is
  versioned and effective-dated with supersession. Empty, but the shape is right.
- **Reason codes are taken seriously.** Nine separate reason catalogs (54 items), including alert
  override and break-glass access, so the audit trail records *why* as a code.

---

## Suggested order of work

1. **Fix the seeder** — therapeutic class and controlled flags on all 35 medications. Half a day.
   Turns the 28-class catalog into the join class-level rules need, and stops morphine being
   recorded as uncontrolled.
2. **Decide the fate of `MedicationDefinition.IsHighAlert` / `IsControlled`** — wire high-alert into
   the prescribing preflight and administration screen, or delete both and defer to the pharmacy
   concept. A write-only safety flag is worse than none.
3. **Add bulk import to the five masters and to catalog items** — reuse the row-error and batch
   shape already proven in `ImportDecisionSupportRulesCommand`.
4. **Choose the terminology and knowledge sources** — *needs a product-owner decision.* Which ICD
   edition, which drug knowledge base and its licence, which growth standard, which early-warning
   variant, which triage scale. This is the real blocker on decision support.
5. **Register admitted code systems and emit proper FHIR URIs** — a small name→canonical-URI lookup,
   validated on write, fixes finding 01 without waiting for a terminology server.
6. **Model scored instruments and partitioned lab reference ranges** — the two remaining
   structured-data violations. New modelling work, so after the catalog can actually be loaded.

---

## Notes

- Counts are read from the seeders. Production row counts may be higher where a hospital has added
  its own entries, never lower.
- `his-lab` is a declared foundation shell (`home.page.ts` renders "This module's features are not
  built yet"). Laboratory reference data is consumed by the EMR only.
- No production verification was possible: `diagnose.yml` gives container logs, not database access,
  and the prod API needs credentials this session does not hold.
