# Phase 13 Blueprint — Surgery and Procedures

Source: Master spec PHASE 13 — "Procedure documentation, Surgical history, Operative notes,
Perioperative extension points."

## 1. Scope decisions

**All four requirements map onto entities already built — the hypothesis going in is zero new
code.** Given Phase 10's lesson (a boot check is not the same as real verification), this is
being *proven*, not assumed: see §2 for the live walkthrough that confirms it, run before this
phase was marked done.

| Spec requirement | Existing coverage |
|---|---|
| Procedure documentation | `ClinicalOrder` with `OrderType.Procedure` (Phase 7) to order it, `ClinicalNote` with `NoteType.ProcedureNote` (Phase 5) to document what was done |
| Surgical history | `PastMedicalHistoryEntry` (Phase 3): `Condition` = procedure name (e.g. "Laparoscopic cholecystectomy"), `OnsetDate` = surgery date, `Notes` = detail. This is how real EHRs model it too — "past surgical history" is conventionally a subset of past medical history, not a structurally different concept (a surgery is a past medical event with a date, same shape as "diagnosed with hypertension in 2015") |
| Operative notes | `ClinicalNote` with `NoteType.OperativeNote` (Phase 5) |
| Perioperative extension points | **Deliberately not built as a concrete feature — see below** |

**"Perioperative extension points" is a hedge, not a feature request** — matching the phrasing
pattern of spec §44 (medication safety: "build the integration architecture... if unavailable")
and §18 (interoperability: "based on actual integration priorities"). It's asking that the design
not preclude a real perioperative module later (anesthesia records, surgical safety checklists,
implant/device tracking, PACU recovery vitals), not that one be built now with no real requirement
behind it. Building a speculative `IPerioperativeExtension` interface with nothing behind it would
be exactly the kind of dead-looking scaffolding the working rules warn against (same reasoning as
Phase 8's medication-safety gap). The honest confirmation that the architecture already doesn't
block this: anesthesia/PACU vitals would use `VitalSigns` (already encounter-scoped, already
supports arbitrary recording frequency), a safety checklist would be a `ClinicalNote` with a new
`NoteType` value (an enum addition, not a new entity) or a `StructuredDataJson` payload on an
existing note, and implant/device tracking would be a new small entity when a real spec section
asks for it (same as Transfer/Disposition in Phases 11-12) — nothing about the current design
requires rework to add any of these later.

## 2. Verification plan

Live walkthrough against the real API+Postgres (no code changes anticipated, so this phase's
"blueprint" is really the verification plan): `DaySurgery` encounter → surgical history entry
(prior unrelated procedure) → procedure order (`OrderType.Procedure`) → operative note
(`OperativeNote`, signed) → complete the encounter → confirm the timeline shows all of it
correctly. If this surfaces a real bug (à la Phase 10), fix it and document here; if it doesn't,
this phase closes with no code diff beyond this blueprint and the PROGRESS.md update — which is
the correct outcome when four different phases all turn out to already be covered by prior work,
not a sign the phase was skipped.
