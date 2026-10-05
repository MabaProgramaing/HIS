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
| 5 — Controlled drugs | Perpetual register, shift reconciliation, discrepancies, witnessed waste/destruction | **Done** |
| 6 — Compounding | Non-sterile, sterile/IV admixture, formula versioning, ingredient traceability | **Done** |
| 7 — Oncology/TPN | Hazardous and nutrition preparation | **Done** |
| 8 — Recalls/shortages/automation | Recall tracing, shortage alternatives, ADC/device adapters | **Done** (device adapters deferred — see gaps) |
| 9 — Analytics | Dashboards, KPIs, read models | **Done** |
| Pharmacy depth before the UI phase (HIS-052…059) | Days of cover on the shortage board, GS1 dispense labels, unit-dose cycle fill, the patient-parameters card with a staleness policy, dispense reversal, pharmacy alerts through the shared rules, the role model and orphaned-permission guard, and integration events enveloped inside the transaction | **Done** |
| 14 — Cross-module UI/UX (HIS-061…070) | The queue board with SLA timers and bulk actions, global search and command palette, patient medication profile v2, the notification centre, handheld pick/deliver/count by scan, the reports hub, and dark mode with density preferences | **Done** |
| 15 — Spec completion (HIS-071…100) | The spec sections phases 0–9 left shallow: catalogue depth, queue/board, cycle fill, floor stock, kits, cold chain, labels, order amendment, outpatient, pickup/counselling, authorization workflow, LASA/high-alert, CDS, dose safety, stewardship, controlled custody, routing/after-hours, attachments, return eligibility, dose disposition, reconciliation/discharge, recall closure, substitution rules, credential gating, SoD/break-glass/concurrency, and the §46 report set | **Done** |
| 16 — Spec completion, second pass (HIS-103…132) | What phases 0–15 left shallow or decorative: label templates that decide the label, per-day dose limits, multi-lot dispense lines, the policy and floor-stock screens managers could not reach, quantities that say what they count, IV-room and chemotherapy controls, a regulator-checkable controlled statement, patient leaflets, first-dose tracking, consumption/turnaround/alert-fatigue analytics, destruction that leaves the ledger, shortage projection, theatre case supply, profile provenance and the admission delta, the §51 write-path proof, query-count bounds, the accessibility primitives, and demonstration data | **Done** |
| 17 — Defects, custody and the gates that were never gates (HIS-143…226) | Delivered so far: the reservation number that overflowed `varchar(32)` and broke stock claiming on every verified order against PostgreSQL (HIS-143); per-lot controlled custody, so a drug dispensed from N lots has N entries, with a guard refusing a dispense line that names a lot without saying which (HIS-144); the model/migration drift check moved into CI (HIS-145); and `his-pharmacy` joining CI lint and test, which it had never been in (HIS-146). Since then: the first-dose sweep declares how it is authorised instead of relying on an absent caller (HIS-174), and an EMR alert type that no pharmacy rule governs is named as such rather than counted as unrule-governed noise (HIS-175). Since then the label’s beyond-use date is chosen by preparation time rather than by a UUID whose resolution is one millisecond (HIS-188). Since then a pharmacist is told to reload only for an actual concurrency conflict, not for the 172 business conflicts that share the same 409 (HIS-191). Since then a reviewer can send an authorization request back for more information, the outcome the entity, the resubmission path and the open-requests query all already supported and no command could produce (HIS-196). Since then the two paediatric dose ceilings the calculator has always read — the cumulative-daily and the body-surface-area one — can actually be set, their setter having had no caller outside a test (HIS-200). Since then HIS-080's three storage rules can be set through the medication-concept command, so a cold-chain transit breach can be flagged and a pickup instruction can mention light protection (HIS-201). Since then after-hours routing can actually be switched on — the fallback, the weekly hours, the override-reason flag and the supplying store were read in production and settable only from a test (HIS-198). Since then a product can be declared non-returnable and a narrow-therapeutic-index one un-substitutable, two fields production read while nothing could write them (HIS-199). Since then a guard requires every command dispatched from an integration-event handler — three of the five are pharmacy projectors — to be system-dispatched, so the rule is a property of the design rather than a fact about one handler (HIS-206). Since then a pharmacy authorization can be withdrawn by the person who raised it, recording who and why — the one member of a twenty-entity cancel convention that had no handler (HIS-209). Since then an outpatient prescription whose validity window has closed leaves the active list, through a daily sweep and a date-bounded read — dispensing was never affected, because the refill gate already read the date rather than the status (HIS-210). Since then the pharmacy-locations list and detail screens load at all: they share a projection that did not translate, so both endpoints returned a 500 on every request, and nothing had ever executed either query — the cause was a member access on a positional-record projection, not the join the report named (HIS-214). Since then seventeen pharmacy controllers answer under the version segment their clients actually call: they were routed `api/pharmacy/...` with no `v{version}`, while all eight frontend environment files send `api/v1` and nginx proxies `/api/` with no rewrite, so 126 endpoints 404’d — with a reflection convention test so the next controller cannot inherit the wrong template (HIS-221). Since then the two HR-sourced pharmacy inbox consumers label their rows with HR's own event vocabulary instead of two re-declared string literals — a reporting fix rather than a delivery one, because the HR publisher and the pharmacy consumer are siblings on one in-process domain event and a rename could never have unsubscribed pharmacy from anything (HIS-226). Since then the keyboard-access guard derives every pharmacy page from the routes — all 67 — instead of checking a hand-written list of ten, and keeps only the exceptions by hand, each with a reason (HIS-232). The remainder is queued in `.control/TASKS.md`. | **In progress** |

**On the numbering.** The table jumps from 9 to 14 because phases 10–13 were cross-module efforts
planned outside this document; the rows above name the task ranges rather than invent phase numbers
for them. `PharmacyPlanCoverageTests` checks that every pharmacy task in `CHANGELOG.md` is accounted
for by some row here — it is what found the two missing ranges, which had been absent since the UI
phase landed, and it is what added the phase 17 row: HIS-146's own entry named a pharmacy path, the
table did not yet cover it, and the guard refused the push. A phase row goes in when its first task
ships, not when the phase ends.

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
`pharmacy:interventions:{read,record}`, `pharmacy:controlled:{read,reconcile,investigate}`.
Dispensing and recording a return are separate from reading because both move stock; investigating a
controlled discrepancy is separate from counting so the counter cannot close their own variance.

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

## Delivered in phase 5

### The register is custody, not stock

`ControlledDrugRegisterEntry` is an accountability layer **on top of** Inventory, not a second stock
ledger (spec §2, §22). Every entry that corresponds to a real movement carries that movement's
`InventoryTransactionId`, so the register and the ledger reconcile to the same events instead of
drifting. Entries are posted from inside the dispense and return transactions — a register that could
lag behind the shelf would be worse than no register.

Design decisions worth knowing:

- **Direction lives in the entry type, not in the sign of the quantity.** `Quantity` is always
  positive; `SignedQuantity` is derived. A sign error cannot hide in the data.
- **There is no edit.** No mutator changes a posted entry. A mistake is corrected with a
  `ReversalAdjustment` that *must* name the entry it reverses — that is what makes it a correction
  rather than a new event (spec §22 "no silent editing of finalized controlled-drug transactions").
- **Witness and reason are enforced by entry type.** Waste, destruction and both adjustment types
  require a witness who is not the performer, plus a coded reason. `CountAdjustment` is in that list
  deliberately: it is the one entry a single person could otherwise use to make a shortfall disappear.
- **Nothing is posted for an uncontrolled medication.** The register is a legal layer for one class of
  medication, not a second audit log for everything.
- **Quarantine is not destruction.** A quarantined controlled return posts as a transfer out: the
  quantity still exists, it has just left the dispensable holding. Recording it as destroyed would be
  a lie in a legal register.

### Shift reconciliation

`ControlledDrugReconciliation` computes the expected closing balance **from the register** — opening
plus the signed custody events in the period. The counter supplies only what they physically found.
Letting one person type both numbers would make a variance impossible to have, which is the opposite
of the point.

- A count is a two-person event; the witness cannot be the counter.
- A surplus is a discrepancy too. It means something was not recorded.
- **A discrepant count cannot be closed until its discrepancy is resolved.** Closing it would bury the
  variance.

### Discrepancy investigation

A variance raises a `ControlledDrugDiscrepancy` **immediately**, in the same transaction as the count.
Leaving it to a later manual step is how a shortfall goes unexplained.

Resolving requires a coded reason *and* the findings: "resolved" with nothing behind it is exactly the
outcome the register exists to prevent. Escalation marks the variance for compliance/security review;
the routing itself belongs to the shared workflow platform, not to a pharmacy-local approval chain.

Investigating is a **separate permission** from counting (`pharmacy:controlled:investigate` vs
`pharmacy:controlled:reconcile`), so the person who counted cannot close their own variance (spec §47
segregation of duties).

### Reference data

`reason-controlled-discrepancy` is seeded with the resolutions a real register needs, including
`THEFT-SUSPECTED` — the system does not pretend diversion never happens.

## Delivered in phase 6

### The recipe is versioned, and a published version never moves

`CompoundingFormula` is the stable identity ("our 1% hydrocortisone cream"); what it contains and how
it is made lives in `CompoundingFormulaVersion` (spec §33). Only the `Draft` state is editable, and
only a `Published` one can be produced from. Publishing a new version retires the one it replaces, so
there is never a question of which recipe to follow — and a batch made a year ago still resolves to
the exact text it was made from.

- **A version cannot be published without ingredients.** The entity refuses it; the application layer
  supplies the fact, since it is the side that holds them.
- **At most one base solution per version.** An admixture has one vehicle; two would be a recipe
  nobody can follow.
- **Ingredients are rewritten delete-then-insert with a save between**, the same shape as
  `MedicationConcept`'s children: soft delete turns a removal into an update, so old and new rows
  would otherwise collide inside one batch.

### Making a batch is one write, and it moves real stock

`RecordPreparationCommand` creates the `CompoundedPreparation`, records every
`CompoundingIngredientUse`, and issues each ingredient lot through `IInventoryStockGateway` — the same
port dispensing uses. Pharmacy still holds no ledger of its own. If any issue fails, the whole command
fails and nothing is written: a preparation record whose ingredients were never taken off the shelf
would be a lie about both (spec §51).

- Each use carries the `InventoryTransactionId` that consumed it, plus the lot number and expiry
  snapshotted **after** the issue, from the lots the gateway actually drew on.
- `PlannedQuantity` is the scaled recipe quantity, kept beside what was actually used so a deviation
  stays visible instead of being absorbed into the number.
- `CompoundingIngredientUse` is indexed by `StockLotId` for the same reason `DispenseLine` is: a recall
  on an ingredient lot has to reach the finished preparations, and from there the patients (§39).
- Every ingredient the formula calls for must be recorded. A silently missing one is a different
  preparation than the formula describes.
- **Yield variance is surfaced, not blocked.** A yield outside the published tolerance needs an
  explicit acknowledgement from the preparer; either way the variance is stored (§33).

### Nobody checks their own work

A batch is created `AwaitingCheck`. `CompoundedPreparation.Release` refuses a checker who is the
preparer outright — a self-check on an IV admixture is not a check (spec §34). Releasing completes the
compounding order; rejecting returns it to the queue and **keeps** the failed batch, because a rejected
batch is part of the quality history. Rejection, quarantine and destruction all require a coded reason
from `reason-preparation-rejection`.

`IsDispensableOn` is the single answer to "may this go out": released, and not past its beyond-use
date, which is computed from the version's stability rule at preparation time.

### Location gating

A compounding order is refused at a location that is not set up for compounding, and a hazardous
formula is refused at one not licensed for hazardous handling (§34, §35) — nothing downstream would
catch it otherwise.

### Reference data

`reason-preparation-rejection` is seeded. Inventory units of measure are readable through
`/pharmacy/reference/units-of-measure`: an ingredient is consumed from stock, so its quantity has to be
expressed in the unit Inventory holds it in rather than in a pharmacy-local list.

## Delivered in phase 7

### The system does not calculate a dose

The requirement is explicit that treatment protocols, dose formulas and safety thresholds belong to
qualified clinical leadership, not to a vendor (spec §35). So body surface area is **recorded, not
computed**: `PreparationClinicalContext` holds the value together with the governed formula that
produced it, named from the `bsa-formula` catalog, and refuses a BSA that does not name one — a number
nobody can check is worse than no number.

The same principle shapes the nutrition side (§36). `NutritionComponentProfile` is admin-managed
configuration: kilocalories, milliosmoles and millilitres contributed by one unit of one component.
`NutritionCalculator` does nothing but multiply an amount by a configured factor and add up. No
constant about dextrose or amino acids exists anywhere in the code.

And when the configuration cannot answer, the system says so. A component with no active profile for
the unit it was ordered in suppresses **every** figure and is named back to the caller. A partial total
would read as the whole bag.

### Patient parameters are imported, not retyped

`GetChartParametersQuery` reads the latest height/weight from `VitalSigns` and recent final results
from `LaboratoryResult`; the import carries the time each reading was **taken**, not the time it was
copied. A chemotherapy dose calculated against last month's weight is the failure this record exists
to make visible.

- The parameters are then verified by a pharmacist as a separate, attributed act.
- **Recording new parameters clears the verification.** A pharmacist verified the numbers they saw.
- A hazardous batch cannot be recorded until the parameters exist *and* are verified.

### The containment checklist is structured

`PreparationSafetyCheck` gives each hazardous order a row per configured checklist item
(`preparation-safety-check` catalog), attached when the order is requested so it is in front of the
preparer rather than produced afterwards as paperwork (§35). "Not applicable" is a real answer and is
recorded as one — but on a mandatory item it has to say why, because that is how a containment control
gets skipped quietly. No mandatory item may still be pending when the batch is recorded.

### Six checks, not one flag

Release of a hazardous preparation writes a `PreparationVerificationCheck` row per dimension the
requirement names — drug, dose, patient, diluent, concentration, calculated volume (§35). The command
refuses release unless all six are confirmed. Recording them individually is the point: afterwards it
is visible what the second pharmacist actually checked, and the checker still can never be the
preparer.

### Admixture and nutrition detail on the order

`CompoundingOrder` gained the patient-specific administration parameters §34 asks for — total volume,
infusion rate or duration, and the time it is to be administered, which is what the beyond-use date
has to cover. `NutritionOrderComponent` holds this patient's structured components with coded units;
the formula version still supplies the procedure, packaging and stability rule.

A nutrition batch snapshots its calculated total volume, kilocalories and osmolarity onto the
`CompoundedPreparation` at record time, so the batch record stays readable after the configuration
moves on.

### Reference data

`preparation-safety-check`, `bsa-formula` and `nutrition-component-type` are seeded bilingually and
allow-listed on the pharmacy lookup endpoint.

## Delivered in phase 8

### Pharmacy does not own the recall

Inventory already has `ProductRecall`: the record, the classification, the lot blocking, and the impact
read over `PatientConsumption`. Building a second recall in pharmacy would have been the exact mistake
the boundaries exist to prevent, so phase 8 adds only the half Inventory cannot reach — what already
**left** the pharmacy.

`RecallFollowUp` is one row per dispense line or compounded batch that carried a recalled lot. The
trace reads `DispenseLine.StockLotId` and `CompoundingIngredientUse.StockLotId` — both indexed by lot
since the phases that created them, for exactly this. It is idempotent by construction (unique per
recall and per thing chased), so re-running it after more of the lot goes out adds the new rows without
disturbing the chase already done.

Closing a follow-up demands the evidence:

- **Returned or destroyed** needs the document that proves it — a return number, a destruction
  certificate. "Destroyed" with nothing to point at is the claim a reconciliation exists to test.
- **Not retrievable** needs an explanation. It is a real outcome — an administered dose cannot come
  back — but without one it becomes the drawer everything unresolved gets swept into.
- **Acknowledged** and **patient contacted** are progress, not closure. A recall whose follow-ups are
  merely acknowledged has not been reconciled, and `GetRecallReconciliationQuery` says so.

The reconciliation is **reported, not enforced**: the recall record belongs to Inventory, so pharmacy
states whether its side is accounted for rather than reaching across to close someone else's document.

### A shortage is a decision, not a stock reading

Inventory knows how many units are on the shelf. What it cannot know is that the supplier has stopped
shipping, that the constraint applies only to one site, or that the pharmacy has decided to restrict
the medication until it eases. `MedicationShortage` holds that decision (spec §40), scoped to a
concept and optionally narrowed to one product and one location — "no stock of this brand at the
outpatient pharmacy" and "this molecule is unobtainable anywhere" are different facts.

The board reads on-hand **live through the stock gateway** and shows it beside the declaration rather
than in place of it, along with the open orders the shortage will bite and the patients behind them.
The alternatives column is the one that matters: **an alternative that is itself short is shown as
unusable**, because a board offering a substitute nobody can dispense is worse than one offering none.

### Substitution finally closes

Phase 2 refused a product whose medication differed from the order with the message "record a
substitution instead" — and there was no way to record one. There is now (spec §40).

`DispenseLine` keeps **both** medications: what was ordered and what went out, with the relationship
type, a coded reason and — where the governance row demands it — the prescriber who agreed. The rules
live in the data, not the code:

- The swap must travel an active `MedicationAlternative` from the ordered medication. Anything else is
  not a substitution, it is a different medication.
- `RequiresPrescriberApproval` on that row, not a hard-coded rule about therapeutic interchange,
  decides whether the prescriber's agreement is required.
- A substitution without its type and reason is refused by the entity itself.

### Reference data and permissions

`reason-medication-shortage` and `reason-medication-substitution` are seeded bilingually.
`pharmacy:shortages:{read,manage}` and `pharmacy:recalls:{read,manage}` separate reading a board from
declaring a shortage or chasing a recall.

## Delivered in phase 9

### No separate analytics store

Every figure is computed from the records the earlier phases already keep — orders, verifications,
dispense lines, returns, interventions, preparations, discrepancies, shortages, recall follow-ups.
Nothing is copied into a reporting table, so nothing can fall out of step with the operational data it
claims to describe (spec §46).

### The dashboards count work, not scores

`GetOperationalDashboardQuery` (§46.1) answers "what has to be picked up": orders awaiting
verification and how long the oldest urgent one has waited, clarifications pending, batches awaiting
their independent check, dispenses awaiting delivery, the compounding queue and how much of it is
overdue, live shortages, and open recall follow-ups. A tile that cannot be acted on is furniture.

`GetSafetyDashboardQuery` (§46.2) reports overrides of contraindicated and significant alerts,
intervention acceptance, open and escalated controlled discrepancies, high-alert dispensing volume,
and the verifications made while decision support was degraded. The acceptance rate is **null, not
zero**, when nothing has been decided: an empty denominator is not a rejection.

### Turnaround is reported as a median

`GetTurnaroundReportQuery` (§46.4) measures from `PharmacyOrder.ReceivedAt` to the **first**
verification and the **first** dispense — a re-verification after an amendment is a new clock, not part
of this order's turnaround. The median is shown beside the mean because that is what a target is
actually judged against: a handful of orders stuck behind a clarification drags an average somewhere no
individual order ever was.

### Consumption keeps returns visible

`GetConsumptionReportQuery` (§46.3) reports dispensed, returned and wasted side by side rather than
netting them away. "We issued 400" and "we issued 400 and 90 came back" describe very different months,
and only the second is actionable. Returns are read through `PharmacyReturnLine.DispenseLineId`, which
is what makes the question answerable at all.

### A real bug the analytics found

Counting dispenses as `Finalized` only would have silently omitted **every inpatient supply**: an order
with no requested quantity never completes, so its dispenses land in `PartiallyFinalized` by design
(§25). `DispenseStatus.IsDispensed()` now names the distinction once, and the dashboards, turnaround,
consumption and workload reads all use it.

### Workload

`GetWorkloadReportQuery` groups by location by default and by staff member only when explicitly asked
for — a per-person breakdown is a management view, not the accidental default of a workload screen.
Interventions carry no location (they are raised against a patient, not a counter), so the period total
is reported once rather than divided between locations on a guess.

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
  not yet pull the patient's weight and renal function into the *verification* screen. Phase 7 built
  exactly that import for compounding (`GetChartParametersQuery`), so wiring it into verification is
  now a screen change rather than a new capability.
- **Oncology protocol and cycle context (§35).** A preparation can name the pharmacy order it fulfils,
  but there is no regimen/protocol library and no cycle/day context — the requirement asks for the link
  "where available", and building an approved-protocol catalogue is a clinical-governance project in
  its own right rather than a pharmacy screen.
- **Parameter staleness policy (§35).** `PreparationClinicalContext.IsFreshAt` exists and takes the
  maximum age from its caller, but no configured policy supplies one yet, so a stale weight is visible
  (its measurement time is shown) rather than refused.
- **Expiry and waste *value* (§46.3).** Quantities are reported; costing them needs prices, and
  pharmacy does not own prices (§41). The figures belong in a Finance report over the same events.
- **Stock cover in days (§46.3).** Needs consumption rate and lead time, both of which are Inventory
  planning concerns; the shortage board reports on-hand and the orders it will bite instead.
- **Device and automation adapters (§43).** Barcode scanners, label printers, ADCs, carousels and
  packaging robots are named as integrations "through adapter contracts where deployed". No adapter is
  built, because an adapter without a device contract is a guess about someone else's protocol — the
  data every such device needs (patient, medication, lot, expiry, batch, beyond-use date) is already on
  the dispense line and the preparation.
- **Recall notification routing (§39).** Follow-ups are created and tracked, but raising tasks for the
  responsible wards and clinicians belongs to the shared workflow platform and is not wired yet.
- **Environmental monitoring and clean-room records (§34).** The work area is captured on the
  preparation and the containment checklist is structured, but §34 explicitly allows a dedicated
  quality system to own environmental monitoring; nothing is integrated.
- **Restricted-antimicrobial authorization (§23).** The level is visible; routing the authorization
  through the shared workflow platform is not wired yet.

## Delivered in phase 15 (HIS-071…100)

Thirty tasks, each one spec section deep rather than one screen wide. What is worth carrying forward
rather than re-deriving:

### The gates are static, and that was a decision

`PharmacyAuthorizationGate`, `HighAlertEnforcement`, `LasaGate`, `DoseCalculationService`,
`AntimicrobialStewardshipGate`, `ControlledAuthorizationGate`, `AfterHoursStamp`,
`ReturnEligibilityReader`, `SubstitutionGate`, `PharmacyCredentialGate` and `BreakGlassGate` are all
static entry points taking `IApplicationDbContext` rather than injected services. The dispense and
verification pipelines already take a long list of collaborators, and every test call site that a new
constructor parameter would break is a test about something else. Follow the pattern.

### Defaults ship permissive; the strict setting is what a facility opts into

HIS-093 learned this the hard way: `RequirePackagingIntact` started `true` and failed five existing
tests, because the returns flow has never asked about packaging — every restock would have been
refused on the morning it deployed. The same rule shaped HIS-097 (with no substitution rule written,
the alternative row's own flag still decides) and HIS-098 (a user with no HR record, or no licence on
file, is not blocked). **A new policy's built-in default must leave existing flows working.**

The exception, taken deliberately, is where the loose behaviour was a hole rather than a working
flow: HIS-097 stopped accepting a user id in the dispense request as proof of the prescriber's
agreement, and HIS-099 stopped letting a requester approve their own request or a counter close their
own discrepancy. Each of those broke existing tests whose fixtures used one person for every role,
and in each case the fixture was what was wrong.

### Two findings that changed what the tasks could be

- **HIS-098: there is no patient coverage or prior-authorization model anywhere in this codebase.**
  Billing is a general ledger; the only `Insurance*` entities are HR's *employee benefits*. The payer
  half of §41/§42 was not built and must not be faked from those. It is a module, not a task.
- **HIS-099: there were never per-feature inboxes.** One shared `inbox.InboxMessages` and one
  `IInboxGuard` serve every pharmacy subscription, keyed on (messageId, source) with sources `emr`,
  `hr` and `workflow`. What was missing was visibility, not consolidation.

### Concurrency (HIS-099)

Every table in the `pharmacy` schema now carries an optimistic-concurrency token, and
`PharmacyConcurrencyTokenTests` is a reflection guard rather than a list — three tables had been
missed in HIS-095/097/098 precisely because a list goes stale. `GlobalExceptionHandler` maps
`DbUpdateConcurrencyException` to a 409; **nothing yet proves that under parallel load.**

### The §46 report set (HIS-100)

The audit found §46.1 was eight tiles of nine (near-expiry/recalled lots was missing) and §46.2 six
figures of eight (reconciliation completion was missing; near-miss records are not a thing pharmacy
owns). §46.4's dispense register and returns/waste/destruction report did not exist and now do; the
narcotic register is the dispense register narrowed rather than a second report that could disagree
with it. Localised CSV export was never the gap — `CsvExportResultFilter` already turns any
`/pharmacy/` list into one — the gap was that every pharmacy catalogue entry had `exportPath: null`.

## Delivered in phase 16 (HIS-103…132)

Phase 16 was thirty tasks against the spec sections phases 0–9 and 15 had touched but not finished.
Ten of them were follow-ups this module's own LOG had banked, which is why several read as
corrections rather than features.

- **Things that were decorative and now decide something.** The label template now determines what
  the label says (HIS-103); the per-day dose limit can fire because frequency is structured
  (HIS-105); a TPN number nobody acted on now refuses the bag (HIS-114); a chemotherapy dose has a
  protocol to be measured against (HIS-113).
- **Screens for policies that were API-level.** Pharmacy settings (HIS-107) and the ward floor-stock
  list (HIS-108) — both named in the phase-15 gaps as API-level with no screen.
- **Correctness found by building on it.** A child line handed to a tracked parent used to fail
  silently and now fails loudly (HIS-104, swept repo-wide); a dispense line can draw on more than one
  lot (HIS-106); verification says what it did to the stock (HIS-109); a quantity says what it counts
  (HIS-110); dispatched is not done (HIS-115); destroyed stock actually leaves the ledger (HIS-124).
- **Analytics with their provenance.** Consumption cut four ways (HIS-121), turnaround at the tail
  rather than the mean (HIS-122), which CDS rules are earning their interruption (HIS-123), and what
  will run out and when (HIS-125).
- **The clinical records the module lacked.** Patient leaflets as a versioned handout (HIS-119),
  first-dose tracking with an SLA sweep (HIS-120), theatre case supply reconciled at close (HIS-126),
  and profile completeness with an admission delta (HIS-127).
- **Proof rather than assertion.** The §51 concurrency demonstration across twelve commands
  (HIS-128), query-count bounds on three endpoints (HIS-129), accessibility primitives in
  `his-shared` (HIS-130), and demonstration activity so the boards show a day (HIS-131).
- **The migration history, three times.** HIS-134 squashed it and moved the guard somewhere that
  runs, HIS-135 set the 600,000-line budget, and HIS-141 squashed again to a single `Baseline3`.

## What the next phases have to establish

Phases 0–9 and 15 are delivered. What remains is listed under **Known gaps and deferrals** above and
in the phase-15 notes — each one is a deliberate stop, not an oversight, and most wait on something
outside pharmacy: an EMR field, a device contract, a workflow routing decision, a payer model that
does not exist, or a clinical-governance project.

Still open after phase 15, in the order they block something:

- **Patient coverage / prior authorization (§41).** No model exists. Blocks the payer half of §41/§42.
- ~~**A 409 proof under parallel load (§51).**~~ **Closed by HIS-128**, and it found something worse
  on the way. The proof exists: twelve of the most collision-prone commands now run twice against the
  same row through the real handlers, interleaved rather than thread-raced so the collision is
  constructed every time rather than won by luck. What it exposed is that the **client half was
  broken, not merely unfinished** — `errorInterceptor` produces an `AppError` with no `message`
  property, every page reads `error?.message`, so the server's "changed by someone else, reload"
  sentence has never reached a user. Twelve write paths were fixed; **roughly 114 call sites across 41
  files still show a generic fallback instead of any server message**. That remainder is the live
  item, not the proof.
- **Near-miss / medication-error records (§46.2).** The dashboard figure still has no source, and
  pharmacy still owns no such record type. One refinement from reading the code: the platform is not
  starting from nothing — `Domain/Entities/Hr/SafetyIncidentType` exists. Whoever takes this should
  decide whether a medication error belongs in that incident model or in a pharmacy-owned record,
  because building the second one without asking is how a hospital ends up with two incident
  registers that disagree.
- **Expiry and waste *value* (§46.3).** Still open, and still for the stated reason: it needs prices
  pharmacy does not own. **The other half of this item was wrong and is now removed** — *stock cover
  in days* exists. `IInventoryStockGateway.GetStockCoverAsync` supplies the consumption rate, and
  HIS-125's `ShortageProjection.DaysUntilShortage` turns it into a projection per location, with
  `Unknown` returned rather than a large number when the rate is not known. HIS-052 had already put
  days of cover on the shortage board. Re-derived by reading `ShortageProjectionFeature`, not copied
  forward.
- **Screens for policies that are API-level today.** Return eligibility (HIS-093), the narrower
  substitution rules (HIS-097), break-glass from the patient profile (HIS-099), and the several
  attachment panels HIS-092 left on one owner of six. Phase 16 closed two others on this list —
  pharmacy settings (HIS-107) and the ward floor-stock list (HIS-108).

Newly visible from the code after phase 16, none of which the list above anticipated:

- **Free text where arithmetic is wanted.** `AnaesthesiaEvent.Dose` is a string, so a theatre variance
  cannot be computed from the chart (HIS-126 keeps its own counted quantities rather than parsing it).
- **The eMAR has no correction linkage.** `LaboratoryResult` carries `CorrectsResultId`;
  `MedicationAdministration` carries nothing, so a correction can only be inferred from the slot
  `(MedicationOrderId, ScheduledAt)` — the rule lives in `AdministrationCorrections` (HIS-127).
- **A child insert does not rotate its parent's concurrency token**, so `IssueToCase` and
  `AddDestructionLine` have no optimistic protection against a parent somebody else has moved on
  (HIS-128, pinned by a characterisation test).
- **Paging.** 23 of the 87 files under `Features/Pharmacy` return a collection; **2** use
  `PagedResult` (HIS-129).
- **Accessibility.** `aria-describedby` and `cdkTrapFocus` are **0** across both front-end libraries,
  so no control links its error text and no dialog traps focus (HIS-130).
- **`InventorySeeder` cannot run on SQLite**, which constrains any test that needs inventory master
  data (HIS-131).
