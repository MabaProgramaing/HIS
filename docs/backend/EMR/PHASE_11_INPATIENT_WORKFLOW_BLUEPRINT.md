# Phase 11 Blueprint — Inpatient Workflow

Source: Master spec PHASE 11 — "Admission clinical flow, Daily documentation, Rounds, Transfers,
Care plans, Discharge."

## 1. Scope decisions

**This is a reuse-heavy composition phase, like Phase 10, with exactly one new domain concept.**
Every named requirement except "Transfers" already has a home in entities built in Phases 2-9:

| Spec requirement | Existing coverage |
|---|---|
| Admission clinical flow | `OpenEncounter` with `EncounterType.Inpatient` (Phase 2) + `ClinicalNote` with `NoteType.AdmissionNote` (Phase 5) + `Diagnosis` with `DiagnosisType.Admission` (Phase 6) + `MedicationReconciliation` with `TransitionType.Admission` (Phase 8) |
| Daily documentation | `ClinicalNote` with `NoteType.ProgressNote` (Phase 5) + `VitalSigns` recorded repeatedly through the stay (Phase 6) |
| Rounds | Same as daily documentation — a round is a progress note plus a vitals check; spec does not ask for a separate rounds-scheduling entity, and Phase 9 already deliberately deferred shift/task scheduling as out of scope (Decision Log #9's sibling reasoning) |
| Care plans | `CarePlan` (Phase 9) — already generic across encounter types |
| Discharge | `CompleteEncounter` (Phase 2) + `ClinicalNote` with `NoteType.DischargeSummary` (Phase 5) + `MedicationReconciliation` with `TransitionType.Discharge` (Phase 8) |
| **Transfers** | **Nothing existing models a ward/department/location change during a stay — new work below** |

Confirmation this isn't guesswork: `MedicationTransitionType` (Phase 8) already has
`Admission = 1, Transfer = 2, Discharge = 3, OutpatientReview = 4` — an earlier phase already
anticipated the inpatient lifecycle for medication reconciliation specifically, which is strong
evidence the admission/transfer/discharge *medication* side needs no new code. Ward/bed transfer
itself (where the patient physically is) is a separate concern from medication reconciliation at
a transfer, and has no existing entity.

**Transfers modeled as an `Encounter` domain event, not a new table.** `Encounter` already carries
current `Department`/`Location` (set once at open, no mutator today). Two designs were considered:

1. A dedicated `EncounterTransfer` log entity (new table, new migration) giving a directly
   queryable transfer history.
2. An `Encounter.Transfer(...)` method that updates current `Department`/`Location` in place and
   raises a domain event, with the existing timeline-event-handler pattern (Decision #2b) giving
   the history for free — exactly how every other "what happened to this encounter" fact
   (opened/completed/cancelled) is already tracked, with no per-feature history table.

Went with (2): `ClinicalTimelineEvent` already exists precisely to be the append-only history of
clinical facts, every other phase writes to it via a domain-event handler instead of a bespoke
log table, and a transfer has no fields beyond "what changed, when, why" that the timeline schema
doesn't already carry (`sourceEntityId` = EncounterId, summary = "Transferred from X to Y").
Building a second, parallel history mechanism for this one fact would be inconsistent with every
prior phase and is exactly the kind of unrequested new table the working rules warn against. No
new migration needed — `Department`/`Location` columns already exist on `Encounter`.

**No new frontend tabs.** Transfer is a new action on the existing Encounters tab (alongside
Complete/Cancel), not a new tab — it operates on an existing encounter, the same way Cancel does.

## 2. New domain work

### `Encounter.Transfer(string? department, string? location, string reason, DateTimeOffset transferredAt)`

- Requires `Status == InProgress` (cannot transfer a planned/completed/cancelled encounter).
- Requires `reason` non-empty (matches `Cancel`/`Discontinue` elsewhere).
- Requires at least one of `department`/`location` to actually change — a "transfer" with
  identical department and location is not a transfer.
- Captures `FromDepartment`/`FromLocation` (current values) before mutating, raises
  `EncounterTransferredDomainEvent(EncounterId, PatientId, FromDepartment, ToDepartment,
  FromLocation, ToLocation, Reason, TransferredAt)`.

### `EncounterTransferredDomainEventHandler`

Same shape as `EncounterCompletedDomainEventHandler` — writes a `ClinicalTimelineEvent` with
`ClinicalTimelineEventTypes.EncounterTransferred` and a human-readable summary
(`"Transferred: {from} → {to}"`).

### `TransferEncounterCommand(Guid Id, string? Department, string? Location, string Reason)`

`IRequirePermission` = `emr:encounters:write` (same permission as Complete/Cancel — transfer is
not a new capability, just another encounter-lifecycle action). New endpoint
`PUT /emr/encounters/{id}/transfer`.

## 3. Verification plan

Same live-walkthrough discipline as Phase 10, scoped to the inpatient path specifically since
that's what's actually new/untested here (the outpatient path was already fully verified):

1. Domain + Application unit tests for `Encounter.Transfer` (happy path, wrong status, empty
   reason, no-op transfer rejected) and the command handler.
2. Real API walkthrough: admit a patient (`Inpatient` encounter) → admission note + admission
   diagnosis → a day of vitals + a progress note (daily documentation/rounds) → transfer wards →
   confirm the timeline shows the transfer event with correct from/to values → discharge summary
   note → complete the encounter → confirm the full timeline reads correctly end to end.
3. Clean up the test patient afterward, same as Phase 10.

No new blueprint sections needed beyond this — the phase is small by design, matching how little
of it is actually new.
