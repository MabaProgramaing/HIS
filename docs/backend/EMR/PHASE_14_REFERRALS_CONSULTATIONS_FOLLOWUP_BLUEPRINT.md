# Phase 14 Blueprint — Referrals / Consultations / Follow-Up

Source: Master spec PHASE 14 (one-line summary: "Implement complete longitudinal continuity-of-care
workflows") plus the detailed field lists at spec §49 (Referrals) and §50 (Consultations). §51
(Discharge) is also cross-referenced here since its field list is entirely already covered.

## 1. Scope decisions — this is NOT another pure-composition phase

Phases 10-13 all turned out to be validation-only or near-zero-new-code. Phase 14 does not: §49
and §50's field lists are rich enough, and different enough from `ClinicalOrder`'s generic shape,
that forcing them into existing entities would mean either a giant entity with dozens of
nullable columns or losing real fields (`ReceivingProvider`, `Specialty`, `ReferralType`/
`Direction`, `Outcome` for referrals; `ClinicalQuestion`, `Consultant`, `Response`,
`Recommendations` for consultations). This is the exact same call Phase 8 made for
`MedicationOrder` over reusing `ClinicalOrder` — see that blueprint's §1 for the precedent. Two
new entities:

**`Referral`** — the administrative record of sending a patient's care to another provider
(§49's Referring/Receiving provider, Specialty, Reason, Urgency, Diagnosis link, Status, Outcome,
plus Internal/External and Incoming/Outgoing categorization). One entity, own lifecycle
(`Pending → Accepted → Completed`, or `Declined`/`Cancelled`).

**`Consultation`** — the clinical Q&A act of one provider asking another a specific clinical
question and getting an answer back (§50's Request/Response fields together in one list, unlike
Lab where order and result split into two entities — because §50 describes one continuous
lifecycle: `Requested → Accepted → Completed` with the consultant's `Response`/`Recommendations`/
follow-up filled in at completion, not a separate result row). Optionally links back to a
`Referral` via `ReferralId` (nullable) when it's the direct fulfillment of one, but stands alone
otherwise — spec's own field list gives `Consultation` its own `RequestedSpecialty`/
`ClinicalQuestion`, meaning an inpatient same-admission "curbside consult" with no formal referral
paperwork is a first-class case, not an edge case forced through `Referral`.

**`OrderType.Consultation` stays on `ClinicalOrder`** (already existed since Phase 7) for schema
completeness — same reasoning as `OrderType.Medication` staying even after `MedicationOrder` got
its own entity — but neither `Referral` nor `Consultation` require a `ClinicalOrder` row to exist.

**"Supporting records" (§49) is simplified to free-text notes**, not a file-attachment mechanism —
this codebase has no document/file storage infrastructure yet (that's Phase 15, "Documents and
Clinical Assets"). Same honest-gap pattern as Phase 9's wound-assessment images.

**§51 Discharge needs zero new work** — cross-checked its full field list (admission reason,
history, hospital course, diagnoses, procedures, consultations, discharge medications, follow-up,
destination, condition, responsible physician) against what already exists: `ClinicalNoteType.
DischargeSummary` (Phase 5) is free-text narrative that already covers hospital
course/findings/instructions, `Encounter.Disposition`/`DispositionNotes` (Phase 12) covers
destination/condition, `MedicationReconciliation` with `TransitionType.Discharge` (Phase 8) covers
discharge medications, and the timeline aggregates diagnoses/procedures/consultations
automatically. Nothing to add — this confirms Phase 11's discharge design already satisfied §51
before §51 was read directly.

**Both new entities write to `ClinicalTimelineEvent`** — non-negotiable after Decision #14 found
`MedicalHistory` and `Patients` had silently skipped this. §50 explicitly says "Link consultation
documentation directly into the patient timeline," so this was already spec-mandated, not just
this build's own convention.

## 2. Entities (both `AuditableEntity`, schema `emr`)

### `Referral`

```
PatientId               Guid (required)
EncounterId              Guid (required — a referral is decided during a specific visit, same
                         rationale as ClinicalOrder/VitalSigns)
ReferringProviderId       Guid (required)
ReceivingProviderId        Guid? (nullable — often unknown/unassigned for external referrals)
Specialty                   string (required, free text — specialty taxonomies vary by
                             institution, same reasoning as MedicationOrder.Frequency)
Reason                        string (required)
Urgency                        OrderPriority (reused enum — Routine/Urgent/Stat; no new enum for
                               the same three-level concept spec calls "Urgency")
DiagnosisId                     Guid? (nullable FK to Diagnosis)
SupportingNotes                  string? (free text; see "supporting records" gap above)
ReferralType                      enum: Internal, External
Direction                          enum: Outgoing, Incoming
Status                              enum: Pending, Accepted, Completed, Declined, Cancelled
Outcome                              string? (filled at Complete)
ReferredAt                            DateTimeOffset (required)
```

Methods: `Create(...)` (Status=Pending), `Accept(receivingProviderId?)`, `Complete(outcome)`,
`Decline(reason)`, `Cancel(reason)` — `Decline`/`Cancel` write their reason into `Outcome` (no
separate reason field; one "how this ended" field covers both, matching `Encounter.Cancel`'s
single-reason pattern rather than inventing parallel fields).

### `Consultation`

```
PatientId               Guid (required)
EncounterId              Guid (required)
ReferralId                Guid? (nullable FK to Referral)
RequestingProviderId        Guid (required)
RequestedSpecialty            string (required, free text)
ClinicalQuestion                string (required)
Priority                          OrderPriority (reused enum)
ConsultantId                        Guid? (nullable — assigned at Accept)
Response                              string? (filled at Complete)
Recommendations                        string? (filled at Complete)
FollowUpInstructions                    string? (filled at Complete — spec's "Follow-up" field)
Status                                   enum: Requested, Accepted, Completed, Declined, Cancelled
RequestedAt                               DateTimeOffset (required)
RespondedAt                                 DateTimeOffset? (set at Complete)
```

Methods: `Create(...)` (Status=Requested), `Accept(consultantId)`, `Complete(response,
recommendations, followUpInstructions, respondedAt)`, `Decline(reason)`, `Cancel(reason)`.

## 3. Verification plan

Same live-walkthrough discipline as Phases 10-13, plus the Decision #14 sweep habit (confirm the
two new domain events get real timeline handlers, don't just add the entities): place an outgoing
external referral (Cardiology) linked to a diagnosis → accept it → complete it with an outcome;
separately request an inpatient consultation (curbside, no referral link) → accept →
complete with response/recommendations/follow-up → confirm both appear correctly in the patient
timeline with the right summaries. Clean up test data afterward.
