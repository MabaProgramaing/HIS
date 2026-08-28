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
| 2 — Core dispensing | Order intake, pharmacy queue, verification, clarification, finalize dispense, Inventory issue, Billing events | **Done** |
| 3 — Inpatient advanced | Partial fills, ward delivery, returns/waste, eMAR reconciliation | **Done** (unit-dose cycle fill deferred — see gaps) |
| 4 — Medication safety & clinical pharmacy | CDS integration, interventions, high-alert/LASA double check, stewardship visibility | **Done** |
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

## Delivered in phase 2

### Domain

| Entity | Purpose |
| --- | --- |
| `PharmacyOrder` | Pharmacy's working record for one clinical order: queue status, version, quantities (§15, §48) |
| `PharmacyVerification` | A pharmacist's decision on one *version* of an order (§16) |
| `VerificationIssue` | Structured finding + severity + governed override (§16, §17) |
| `PrescriberClarification` | The question/answer lifecycle with the prescriber (§16) |
| `Dispense` / `DispenseLine` | The fulfilment document and its product/lot/transaction traceability (§10, §24) |

The decisions worth knowing:

- **Fulfilment status and clinical decision are separate.** `PharmacyOrderStatus` says where the order
  is in the pipeline; `VerificationOutcome` says what the pharmacist decided. An order can be verified
  and still be waiting for stock, and conflating the two would make "verified" mean two things.
- **A verification belongs to an order version.** `PharmacyOrder.OrderVersion` bumps on any
  clinically significant amendment, and both the verify command and the dispense guard check it — so a
  changed order cannot inherit a review of its earlier text (§15, §53.5).
- **A dispense is never final without a reconciled movement.** `Dispense` goes Draft →
  PendingStockCommit → Finalized, with `FailedStockCommit` as an explicit recovery state (§51). If any
  Inventory issue fails, the whole command fails and nothing commits.
- **Every dispense line carries its own idempotency key.** `DispenseLine.StockSourceKey` is derived
  from the line id, and `InventoryStockGateway` returns the already-posted movement when it sees the
  key again — at-least-once transport never becomes at-least-once stock movement (§51, §53.5).
- **Intake never name-matches.** An EMR order resolves to a pharmacy concept only through
  `MedicationConcept.MedicationDefinitionId`. An order that cannot be resolved enters the queue
  *unresolved* and a pharmacist maps it explicitly; it cannot be verified or dispensed until then.

### The Inventory stock gateway

`IInventoryStockGateway` (in `Features/Inventory/Common`) is the supported cross-module port: Inventory
keeps ownership of the ledger, and Pharmacy initiates movements under its own permission (§8.1, §47).
It enforces the rules that must not be re-implemented per caller — no negative stock, no expired lot,
no recall-blocked lot, FEFO ordering for eligible lots — and returns the transaction id the caller
persists.

### Guards on finalizing a dispense

Refused, each with its own error code, when: the order is not in a dispensable status; the medication
is unmapped; there is no verification for the current order version; a clarification is still open; the
quantity exceeds the remainder; the product is not a form of the ordered medication; or the location is
not authorized for a controlled or hazardous medication.

### Permissions

`pharmacy:orders:{read,manage}`, `pharmacy:verification:{read,perform}`,
`pharmacy:dispensing:{read,dispense,deliver}`, `pharmacy:returns:{read,record}`,
`pharmacy:interventions:{read,record}`. Dispensing and recording a return are separate from reading,
because both move stock.

### Frontend

Order queue (STAT-first, with unmapped/awaiting-verification filters) and a single order-review screen
carrying the safety context, the verification form with structured findings and governed overrides, the
prescriber conversation, and the dispense panel with FEFO-suggested lots. The dispense panel only
renders once the order is actually dispensable, so the UI never offers an action the server refuses.

## Delivered in phase 3

### Integration events through the outbox

`PharmacyEventTypes` names the versioned contract (§49.2) and the handlers in
`Features/Pharmacy/Integration` stage an outbox row in the *same transaction* as the business change,
so a charge can never be lost because Billing was down (§24, §49.3). Published today:

| Event | Purpose |
| --- | --- |
| `Pharmacy.Medication.Verified.v1` | The pharmacist's decision |
| `Pharmacy.Medication.ClarificationRequested.v1` / `.ClarificationResolved.v1` | The prescriber conversation — the shared platform turns the first into the prescriber's task |
| `Pharmacy.Dispense.Finalized.v1` | Header-level fulfilment fact |
| `Pharmacy.DispenseLine.Charged.v1` | **The charge Billing consumes** — one per line, keyed by line id so Billing dedupes on source identity (§41) |
| `Pharmacy.Dispense.Delivered.v1` | Ward hand-off |
| `Pharmacy.Medication.Returned.v1` | **The credit Billing consumes** — references the original dispense line |
| `Pharmacy.Medication.Wasted.v1` | Destruction, with its witness |

Payloads carry identifiers and quantities only: no clinical narrative, no chart, no pharmacist notes.

### Returns, waste and destruction (§28)

`PharmacyReturn` / `PharmacyReturnLine`, append-only against the dispense they reference — the original
dispense is never edited, because the doses did leave the shelf.

- **Restock and waste take different Inventory paths.** A restock returns quantity to available stock
  through the gateway; waste and quarantine post no return, so "returned" never quietly means "back on
  the shelf". Only restocked quantity frees the order's remainder.
- **An expired or recalled lot may come back but never into available stock.** The screen shows the
  reason rather than hiding the option.
- **A witness is required** for any controlled medication and for any destruction, and cannot be the
  pharmacist recording the return.
- Returning more than is still outstanding on the line is refused, including across several returns.

### Ward delivery (§12) and eMAR reconciliation (§27)

`Dispense.MarkDelivered` records the hand-off and who took it — the fact, not a courier engine. The
fulfilment view puts **dispensed / returned / wasted / administered** side by side, reading the MAR
from the EMR. It is deliberately not reconciled into one number: the three come from three owners, and
pharmacy does not get to overwrite Nursing's record of what was actually given.

### Two correctness fixes found while building this

- **Queue priority was sorting alphabetically.** `OrderPriority` persists as its name, so
  `OrderByDescending(o => o.Priority)` put *Urgent* ahead of *STAT*. Now ranked explicitly via a CASE
  expression, with a regression test.
- **`ORDER BY` on `DateTimeOffset` does not translate on SQLite** (the test provider), so several
  pharmacy reads would have thrown under test while working on Postgres. Those now order after
  materializing, matching the existing convention in `GetIssuesListQueryHandler`.

## Delivered in phase 4

### Decision support: consumed, not re-implemented

The EMR already owns a governed knowledge base (drug interactions, allergy cross-reactivity, dose
rules) and raises `ClinicalAlert` rows at prescribing time. Pharmacy **reads those alerts** and maps
them onto its own finding vocabulary rather than running the rules a second time — a second
implementation of a clinical rule is a second opinion, and the spec wants one governed source (§17).

- EMR grades alerts on three levels, pharmacy on four. `Critical → Contraindicated` and
  `Warning → Significant`, so an imported finding still lands in the band that requires a **coded
  override reason**.
- Accepting a finding copies it into the pharmacist's own findings. It is never applied on their
  behalf: consuming an alert is a clinical act.
- `DecisionSupportUnavailable` is surfaced when the knowledge base holds no active rules at all.
  "No findings" and "nothing could be checked" are different answers, and the spec forbids implying
  the second is the first (§17).

### High-alert, controlled and hazardous: independent double check

Finalizing a dispense of a high-alert, controlled or hazardous medication is refused without a second
pharmacist (`Dispense.DoubleCheckRequired`), and a self-check is refused separately
(`Dispense.SelfCheck`) — the entity already forbade it, and the command now says so with a clear
error instead of throwing. The UI mirrors the rule so the field appears before submitting.

### LASA (§21)

The verification context names the **other medications in the same look-alike/sound-alike group**. A
LASA warning that does not say what the medication could be confused with is an icon, not a warning.

### Clinical pharmacy interventions (§32)

`ClinicalPharmacyIntervention` with typed category, severity and outcome; recommendation and
prescriber response stay narrative because that is what they are.

- **Pending is the honest default.** An unanswered recommendation is not an accepted one.
- **A rejection must carry the prescriber's reason** — a rejection that says nothing teaches the
  pharmacy nothing.
- **The acceptance rate cannot be inflated.** Only interventions that reached a clinical decision
  (accepted / accepted-with-modification / rejected) are in the numerator *or* denominator; pending,
  withdrawn and not-applicable are in neither. With nothing decided the rate is `null`, not `0` — an
  empty denominator is not a rejection, and the UI shows a dash.
- **No cost-avoidance field.** The spec forbids claiming financial savings without a defined
  methodology, so there is nowhere to put an invented number.

### Stewardship visibility (§23)

`AntimicrobialLevel` is surfaced on the verification screen for monitored, restricted and
approval-required antimicrobials. Enforcement of restricted-antimicrobial authorization belongs with
the shared workflow platform and is not implemented as a pharmacy-local approval chain.

## Known gaps and deferrals

- **Unit-dose cycle fill (§25).** Partial fills work, but there is no "propose the doses due in the
  next N hours" fill-window helper yet. It needs the eMAR schedule, which is now readable through the
  fulfilment view — so the data is in place, the workflow is not.
- **Labels and barcodes (§26).** No label template or print path yet; `DispenseLine` already carries
  everything a label needs (patient, medication, lot, expiry, dispense id).
- **Order priority.** The EMR `MedicationOrder` carries no priority field, so orders arrive Routine and
  the pharmacy re-grades them (`SetOrderPriorityCommand`). Prescriber-set urgency needs an EMR change.
- **Requested quantity.** `MedicationOrder` expresses dose and frequency but not a dispense quantity,
  so inpatient orders arrive with `RequestedQuantity = null` and are treated as continuing supply —
  every dispense is a partial fill. Outpatient prescriptions need a quantity on the clinical order
  before "fully dispensed" can mean anything for them.
- **Dispense reversal.** Returns are implemented; reversing a whole dispense as a correction
  (`Dispense.MarkReversed`) exists on the entity but has no command yet — a return covers the real
  clinical case, and a full reversal is a correction path that needs its own audit rules.
- **Renal and paediatric dosing review (§20).** The concept carries `RequiresRenalAdjustment` /
  `RequiresHepaticAdjustment` and the EMR's dose rules support weight-based limits, but pharmacy does
  not yet pull the patient's weight and renal function into the verification screen. Until it does,
  those flags are a prompt to the pharmacist, not a calculation.
- **Restricted-antimicrobial authorization (§23).** The level is visible; routing the authorization
  through the shared workflow platform is not wired yet.

## What the next phases have to establish

- **Controlled-drug register.** Phase 5 adds the custody layer on top of the Inventory movement — the
  physical quantity stays reconciled to Inventory while pharmacy keeps the legally required register,
  reconciliation and witnessed-waste records (§22).
