# Phase 8 Blueprint — Medications

Source: Master spec §42 (Medication Management), §43 (Medication Reconciliation), §44 (Medication
Safety). Also listed as three separate bounded domains in §5 (Medications, Medication
Reconciliation -- "Physician Orders" already covered Phase 7).

## 1. Scope decisions

**Dedicated `MedicationOrder` entity, not routed through the generic `ClinicalOrder` shell.**
Phase 7's `ClinicalOrder.OrderType` enum already includes a `Medication` value, but §42's field
list (generic name, brand, strength, dose, unit, route, frequency, timing, duration, start/end
date) is entirely different from `ClinicalOrder`'s generic shape and has no overlap beyond
"patient/encounter/prescriber/indication/status" — forcing it into `ClinicalOrder` would mean
either a giant entity with dozens of nullable medication-only columns, or a
`StructuredDataJson`-style bag, both worse than a dedicated entity. This matches how Lab/Imaging/
Pathology got their own entities in Phase 7 despite `ClinicalOrder` existing — spec §5's "avoid
giant entities" principle applies here too. The `Medication` value stays on `OrderType` for
schema completeness (a generic order can still reference medication intent before detail is
captured) but `MedicationOrder` does not require a `ClinicalOrder` row to exist.

**No drug knowledge base -- §44 is explicit that this must not be faked.** Spec §44 literally
says "Do NOT fabricate pharmacological knowledge" and "if an approved drug knowledge base is
unavailable, build the integration architecture and clearly identify which checks require a
trusted external knowledge source." This project has no licensed drug database (RxNorm/FDB/First
Databank or similar), so duplicate-therapeutic-class checks, drug-drug interaction, dose-limit
validation, and renal/hepatic/pregnancy/pediatric considerations are **entirely out of scope for
this phase** — not stubbed, not represented by a placeholder interface with no real
implementation (a speculative `IMedicationSafetyChecker` with nothing behind it would be exactly
the kind of dead-looking scaffolding the working rules warn against). Documented as a gap here;
building it for real requires procuring/integrating a licensed terminology service first, which
is a product/licensing decision outside this session's scope. The one safety-adjacent thing that
needs zero external knowledge -- noticing the patient already has another *active* medication
order with the same name -- is deliberately also not built as backend validation; the frontend
naturally shows the active medication list beside the prescribing form, giving the clinician the
same visibility without inventing a "duplicate detector" feature nobody asked for.

## 2. Entities (all `AuditableEntity`, schema `emr`)

### `MedicationOrder`

```
PatientId            Guid (required)
EncounterId          Guid (required, same rationale as ClinicalOrder/VitalSigns -- prescribing
                     happens during a specific encounter)
MedicationName        string (required)
GenericName            string?
Brand                   string?
Strength                 string? (free text, e.g. "500mg" or "500mg/5mL" -- real-world strength
                         notation varies too much for a numeric+unit pair to cover honestly)
Dose                      string (required, free text, e.g. "1 tablet", "10 mL")
Route                     enum (Oral, IV, IM, Subcutaneous, Topical, Inhalation, Rectal,
                         Sublingual, Ophthalmic, Otic, Nasal, Other) -- spec §42
Frequency                 string (required, free text, e.g. "Twice daily", "Every 8 hours" --
                         real frequency vocabularies (BID/TID/Q4H/PRN/...) are numerous and
                         institution-specific; a closed enum would either be incomplete or fake
                         precision this phase doesn't have)
Duration                   string?
Timing                      string? (e.g. "With food", "At bedtime")
StartDate                    DateOnly (required)
EndDate                       DateOnly?
Indication                    string?
PrescriberId                   Guid (required, FK -> AppUsers)
Status                          enum (Active, Completed, Discontinued, OnHold, Cancelled)
Source                           enum (Inpatient, Outpatient, Home) -- captures spec §42's
                                 "home medications" / "inpatient medications" distinction, which
                                 is about care setting, not lifecycle state
Instructions                     string?
DiscontinuationReason              string? (required when Status becomes Discontinued/Cancelled)
```

Domain methods: `Create` (raises `MedicationOrderPrescribedDomainEvent`), `Discontinue(reason)`,
`Hold`/`Resume` (Active <-> OnHold), `Complete` -- mirrors `ClinicalOrder`'s forward/terminal
transition style, not `ClinicalNote`'s sign/amend lifecycle (a medication order isn't a legal
attestation document).

### `MedicationReconciliation`

An immutable record of a reconciliation decision at a care transition (spec §43) -- create-only,
no update method, matching the "preserve who performed reconciliation" requirement (this is a
record of what was decided, not an editable draft).

```
PatientId          Guid (required)
EncounterId         Guid (required)
MedicationOrderId    Guid (required, FK -> MedicationOrders -- reconciliation always classifies
                     a specific medication)
TransitionType        enum (Admission, Transfer, Discharge, OutpatientReview) -- spec §43
Classification          enum (Continue, Stop, Modify, Hold, Replace, Unknown) -- spec §43's exact
                        list
Notes                    string?
PerformedBy                Guid (required, FK -> AppUsers)
PerformedAt                  DateTimeOffset
```

Domain methods: `Create` only (raises `MedicationReconciliationPerformedDomainEvent`).

## 3. Timeline integration

New `ClinicalTimelineEventTypes` constants: `MedicationPrescribed`, `MedicationStatusChanged`,
`MedicationReconciliationPerformed`.

## 4. Permissions

`emr:medications:read`/`emr:medications:write`, `emr:medication-reconciliation:read`/
`emr:medication-reconciliation:write` -- separate from `medications:*` since reconciliation is
its own numbered spec section with its own workflow, matching how `clinical-note-templates` got
permissions separate from `clinical-notes` despite being related.

## 5. Frontend

Two new chart tabs (Medications, Medication Reconciliation) following the Phase 2-7 pattern,
PrimeNG throughout. The Medications tab's active-list-beside-the-prescribing-form layout is the
concrete (non-fabricated) form of duplicate-awareness described in §1 above.
