# Hospital Pharmacy Management System — Implementation Plan

Source of truth for scope: `Hospital_Pharmacy_Management_System_Requirements_EN_Shared_Platform_Ready.docx`
(same file mirrored under `docs/frontend/his-pharmacy/`). Section references below (`§n`) are that
document's numbering.

## Non-negotiable boundaries

These come from the requirements document's architecture directive and constrain every phase:

| Concern | Owner | What Pharmacy does |
| --- | --- | --- |
| Physical stock ledger, lots, on-hand, movements | **Inventory** | Reads availability, requests issue/return/waste through supported operations, stores the returned transaction id |
| Patient chart, allergies, medication orders as clinical intent, eMAR | **EMR** | Consumes; never creates a competing allergy or administration record |
| Charge master, prices, payer contracts, invoices | **Billing** | Emits structured charge/reversal events; never prices anything |
| Generic approvals, tasks, SLA, delegation, escalation, notification delivery | **Shared Workflow platform** | Stores its own domain state (`PendingExternalApproval`, …), publishes events, applies outcomes idempotently |
| Employee/provider identity, credentials, privileges | **HR / SSO** | References; never duplicates |
| Medication/formulary semantics, verification, dispensing, controlled-drug custody, compounding, clinical pharmacy | **Pharmacy** | Owns |

Two rules that no phase may break:

1. **No second stock ledger.** Pharmacy holds no `QuantityOnHand` column of any kind. Availability is
   a read of Inventory; every physical movement is an Inventory transaction whose id is persisted on
   the pharmacy record.
2. **No pharmacy-local workflow/notification engine.** No module-local approval chains, task inbox,
   delegation, SLA or template/channel infrastructure.

## Structured-data policy

The repo-wide rule in `docs/global-rules/STRUCTURED_CLINICAL_DATA_ENTRY_POLICY.md` applies in full,
and §7 of the requirements restates it for pharmacy. Practical consequences already in force:

- Pharmacy reference values live in the **shared clinical catalog** (`ClinicalCatalog` /
  `ClinicalCatalogItem`), not in pharmacy-private master tables — so a route or dose unit means the
  same thing to the prescriber and to the pharmacist. `PharmacyReferenceSeeder` adds the pharmacy
  vocabularies: `dose-form`, `storage-condition`, `controlled-category`, `lasa-group`,
  `pregnancy-category`, `patient-type`, `medication-ingredient`.
- Units of measure for packaging/dispensing reference the **Inventory** `UnitOfMeasure` master,
  because dispensing draws on stock.
- Free text is limited to genuine narrative: dosing notes, formulary rationale, restriction notes.

## Phase status

| Phase | Scope | Status |
| --- | --- | --- |
| 0 — Foundation | Module skeleton, permissions, pharmacy locations, boundaries documented | **Done** |
| 1 — Medication master & formulary | Concepts, ingredients, routes, synonyms, products, formulary decisions + restrictions, alternatives, structured search | **Done** |
| 2 — Core dispensing | Order intake, pharmacy queue, verification, clarification, prepare/finalize dispense, Inventory issue, Billing events | Not started |
| 3 — Inpatient advanced | Unit dose, partial fills, ward delivery, returns, eMAR/BCMA integration | Not started |
| 4 — Medication safety & clinical pharmacy | CDS integration, interventions, high-alert/LASA, renal/pediatric review, stewardship | Not started |
| 5 — Controlled drugs | Register, reconciliation, discrepancies, witnessed waste/destruction | Not started |
| 6 — Compounding | Non-sterile, sterile/IV admixture, formula versioning, ingredient traceability | Not started |
| 7 — Oncology/TPN | Hazardous and nutrition preparation | Not started |
| 8 — Recalls/shortages/automation | Recall tracing, shortage alternatives, ADC/device adapters | Not started |
| 9 — Analytics | Dashboards, KPIs, read models | Not started |

## Delivered in phases 0–1

### Domain (`GreenLand.Domain/Entities/Pharmacy`)

| Entity | Purpose |
| --- | --- |
| `PharmacyLocation` | Service point over an Inventory warehouse; service type, hours, controlled/hazardous/compounding gates, fulfillment priority (§4) |
| `MedicationConcept` | Clinical definition: form, route, class, controlled/high-alert/LASA/hazardous/cold-chain flags, paediatric and pregnancy metadata, optional link to the EMR prescribing catalog (§5.1) |
| `MedicationConceptIngredient` | Structured ingredient + strength + unit (§5.1) |
| `MedicationConceptRoute` | Permitted routes beyond the default (§5.1) |
| `MedicationSynonym` | Bilingual search aliases (§5, §52.1) |
| `MedicationProduct` | Purchasable pack; the only link to an Inventory item (§5.2) |
| `FormularyEntry` | Effective-dated, versioned governance decision (§6) |
| `FormularyRestriction` | Structured restriction with the reference its type requires (§6) |
| `MedicationAlternative` | Governed substitution relationship (§40) |

Invariants worth knowing:

- A controlled medication cannot be saved without a controlled category — the register and the
  authorized-location gate both key on it.
- A `FormularyRestriction` whose defining reference is missing is rejected at construction. A
  restriction that cannot be evaluated would silently pass every check.
- `FormularyEntry` is append-only. `SupersedeWith` produces the next version and closes the current
  one the day before; status and effective dates are never edited in place, so the status that was in
  force when an earlier order was verified stays readable.
- A therapeutic interchange defaults to requiring prescriber acknowledgement; a generic or brand swap
  does not.

### Application (`GreenLand.Application/Features/Pharmacy`)

Consolidated feature files (the `StockReservationFeature` convention), one per area:
`Locations/PharmacyLocationFeature`, `MedicationCatalog/MedicationConceptFeature`,
`MedicationCatalog/MedicationProductFeature`, `MedicationCatalog/PharmacyInventoryItemLookupFeature`,
`Formulary/FormularyFeature`, `Formulary/MedicationAlternativeFeature`,
`Reference/PharmacyReferenceFeature`.

Cross-module reads are exposed as **pharmacy-permissioned, read-only lookups** rather than by granting
pharmacists an Inventory role (§47): `SearchPharmacyInventoryItemsQuery` (drug-type items available to
back a product) and `SearchPharmacyWarehousesQuery`.

Child rows of a concept (ingredients/routes/synonyms) are rewritten delete-then-insert with a save
between, not by clearing the navigation collections: soft delete turns a removal into an update, so
old and new rows would otherwise collide on the filtered unique indexes inside one batch.

### API

`api/v1/pharmacy/{locations,medications,products,formulary,alternatives,reference}`. All lists are
filtered and capped; medication search is server-side over code, both names and synonyms.

### Permissions

`pharmacy:reference-data:read`, `pharmacy:locations:{read,write}`,
`pharmacy:medications:{read,write}`, `pharmacy:products:{read,write}`,
`pharmacy:formulary:{read,govern}`, `pharmacy:alternatives:{read,write}`. Formulary governance is
deliberately separate from reading the formulary so segregation of duties can be expressed by role.

### Frontend (`frontend/his-pharmacy`)

Dashboard, medication master (list + full form), products, formulary (list, decision dialog, version
history), alternatives, pharmacy locations. Bilingual (en/ar) with a parity test, PrimeNG throughout,
and one shared `his-pharmacy-lookup` autocomplete with `forceSelection` so a reference field can only
ever submit a real catalog id.

## What phase 2 has to establish

Recorded here because these are decisions, not implementation details:

- **Order intake.** `MedicationConcept.MedicationDefinitionId` is the mapping from an EMR
  `MedicationOrder` to a pharmacy concept. Orders arriving without a definition id cannot be resolved
  structurally and must be surfaced for pharmacist mapping rather than name-matched.
- **Stock gateway.** Dispense finalization must go through an Inventory-owned operation that takes an
  idempotency/source key and returns the `InventoryTransactionId`, persisted on the dispense line. The
  existing `PostInventoryTransactionCommand` carries `inventory:ledger:write`, so phase 2 needs an
  Inventory-side gateway service that pharmacy calls under its own permission.
- **Recovery states.** If the stock call is asynchronous or fails, the dispense must sit in an explicit
  `PendingStockCommit` / `FailedStockCommit` state — never "final" without a reconciled movement (§51).
- **Outbox.** `OutboxMessage`/`InboxMessage` already exist; pharmacy events (§49.2) publish through the
  transactional outbox in the same transaction as the business state.
