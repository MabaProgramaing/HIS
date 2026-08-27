# Phase 12 Blueprint — Emergency Workflow

Source: Master spec PHASE 12 — "Arrival, Triage, Emergency documentation, Emergency orders,
Disposition."

## 1. Scope decisions

**Four of five requirements are pure composition, no new code, same pattern as Phase 11:**

| Spec requirement | Existing coverage |
|---|---|
| Arrival | `OpenEncounter` with `EncounterType.Emergency` (Phase 2) — `StartedAt` already *is* arrival time |
| Triage | `Assessment` (Phase 6): `AssessmentType = "ED Triage (ESI)"`, `Score` = acuity level 1-5, `Interpretation` = urgency category, `Findings` = triage note. Same reasoning as Phase 9's nursing-assessment reuse — a fixed enum for acuity scales (ESI/CTAS/ATS all differ by institution) would fake precision this phase doesn't have |
| Emergency documentation | `ClinicalNote` with `NoteType.EmergencyNote` (Phase 5) |
| Emergency orders | `ClinicalOrder` with `Priority.Stat`/`Priority.Urgent` (Phase 7) |
| **Disposition** | **Nothing existing captures how an encounter ended — new work below** |

**Disposition is a new small concept on `Encounter` itself, not a separate entity.** Unlike
Transfer (Phase 11, Decision #12), disposition is a queryable fact about the encounter's outcome
that reporting needs directly (e.g. "ED disposition breakdown: % admitted vs. discharged vs.
LWBS" is a standard ED operations metric) — a timeline-only record would force every such query to
parse summary strings. So this gets real columns on `Encounter`, not just a timeline event (the
timeline still gets an event too, via the existing `EncounterCompletedDomainEvent`, extended to
carry the disposition so the summary reads "Encounter completed — Admitted as Inpatient" instead
of a bare "Encounter completed").

**Disposition is generic to `Encounter`, not Emergency-only**, even though the spec lists it under
Phase 12. Real hospitals track discharge disposition for inpatient stays exactly as much as ED
visits (it's a standard UB-04/HL7 PV1-36 concept), and Phase 11's inpatient discharge walkthrough
already exercised `Complete()` — retroactively splitting disposition into an Emergency-only method
would mean two different "how did this encounter end" mechanisms for no real reason. `Complete()`
gains two new **optional** parameters (`disposition`, `dispositionNotes`) so every existing call
site (Phase 2-11, none of which pass them) keeps compiling and behaving identically — disposition
is simply `null` for encounter types where it doesn't apply.

**Closed enum, not free text — unlike `MedicationOrder.Frequency` or `Assessment.AssessmentType`.**
Those are free text because real-world vocabulary varies by institution; discharge disposition is
the opposite case — it's one of healthcare's more standardized concepts (UB-04 patient status
codes, HL7 PV1-36). `EncounterDispositionType`: `Home`, `HomeWithHomeHealth`, `AdmittedAsInpatient`,
`TransferredToAnotherFacility`, `SkilledNursingFacility`, `AgainstMedicalAdvice`,
`LeftWithoutBeingSeen`, `Expired`, `Other` — a practical subset (matching how `MedicationRoute`/
`OrderType` give a practical subset rather than the full official code set elsewhere in this
build), not a claim of billing-code completeness.

## 2. Schema change

`Encounter` gains two nullable columns (new migration — first schema change since Phase 9):

```
Disposition        EncounterDispositionType? (nullable enum, stored as string like every other
                    enum in this schema)
DispositionNotes    string? (HasMaxLength 1000, e.g. "Transferred to City General for cardiac cath")
```

## 3. Verification plan

Same live-walkthrough discipline as Phases 10-11: a real ED visit against the live API — arrival
(`Emergency` encounter) → triage (`Assessment`) → emergency orders (`Stat` priority) → emergency
note → complete with `Disposition = AdmittedAsInpatient` → confirm the timeline summary includes
the disposition and `GET /emr/encounters/{id}` returns it. Clean up the test patient afterward.
