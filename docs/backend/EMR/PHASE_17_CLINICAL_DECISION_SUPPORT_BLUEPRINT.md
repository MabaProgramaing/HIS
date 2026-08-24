# Phase 17 Blueprint — Clinical Decision Support

Source: Master spec PHASE 17 heading ("Only after the underlying clinical data is trustworthy.
Implement: Rule engine, Alert severity, Acknowledgement, Override, Clinical provenance.") plus the
detailed sections it maps to: §61 (Clinical Alert System), §62 (Clinical Decision Support), §80
(Clinical Provenance).

## 1. Scope decisions

**§62 says "Build a configurable Clinical Decision Support framework" and lists 9 "potential
rules" as examples** — Allergy warning, Critical lab, Missing required monitoring, Duplicate
order, Medication safety, Abnormal trend, Preventive care reminder, Follow-up overdue, Clinical
deterioration indicator. This is not a request to implement real clinical judgment for all nine —
several require exactly the kind of fabricated clinical/pharmacological knowledge this build has
consistently refused to invent (§44's medication-safety hedge already covers "Medication safety";
"Missing required monitoring," "Preventive care reminder," and "Clinical deterioration indicator"
all require real clinical protocol/guideline knowledge no licensed source backs in this
environment). Building fake versions of these would be worse than not building them — a
false-confidence safety feature is more dangerous than an honest gap.

**"Configurable" is satisfied the same way Phase 5's "configurable clinical documentation
framework" turned out to mean "a defined, versioned catalog," not "a runtime rule-scripting
engine."** Building a real expression-language rule engine with an admin authoring UI would be a
multi-week project on its own, wildly disproportionate to one phase, and would produce exactly the
kind of speculative infrastructure with no real rules behind it that the working rules warn
against. `ClinicalAlertType` is a small, fixed enum (extended by adding new C# rule-evaluation
code + a new enum value when a new honest rule is actually implementable — the spec's "no hidden
clinical automation" is satisfied by every rule being visible, reviewable source code, not an
opaque runtime-configured expression).

**Only two rules are genuinely mechanical, needing no fabricated clinical knowledge:**

- **Allergy warning**: does the newly-prescribed medication's name text-match an active allergy's
  `Allergen` text for this patient? This is a **naive string-containment check, not real
  pharmacological cross-reactivity** (it won't catch "penicillin allergy + amoxicillin
  prescription" unless the allergen text happens to overlap) — documented honestly as a limited
  first pass, matching how Phase 8 already declined to fake real interaction checking.
- **Duplicate order**: does the patient already have another *active* medication order with the
  same name? Phase 8 deliberately declined to build this ("a duplicate detector feature nobody
  asked for," relying on the frontend's visible active-medication list instead) — that reasoning
  was about Phase 8 not being the right place for it, not about the check being dishonest. Phase
  17 is exactly the right place, since the alerting framework it needs now exists.

**"Critical lab" already exists, independently, since Phase 7** —
`LaboratoryResult.CriticalFlag`/`AcknowledgeCritical()` predates this phase and has its own
tested acknowledgement mechanism. Not migrated into the new `ClinicalAlert` framework — that would
mean touching already-working, already-tested Phase 7 code for no functional gain. Documented
here as a known, deliberate parallel mechanism, not an oversight.

**"Follow-up overdue" is a live query, not a stored alert.** `CarePlan.ReviewDate` and
`WoundAssessment.FollowUpDate` (Phases 9) already exist as structured, queryable date fields.
Turning "review date has passed" into a *persisted* alert row would need a recurring background
job (nothing in this codebase currently uses Hangfire — present as a dependency but unused — for
scheduled clinical logic, and introducing that pattern for one query is disproportionate).
Deferred as a reporting/dashboard feature for a later phase rather than new scheduling
infrastructure now — noted here so it isn't rebuilt from scratch as a surprise later.

**§80 Clinical Provenance — mostly already satisfied, one small addition.** Every entity in this
system already carries `CreatedBy` (`AuditableEntity`, populated from `ICurrentUserService` on
every write) — that *is* "clinician-entered data" provenance, universally, for free. The other
categories (`Imported`, `Device-generated`, `External-facility`, `Patient-reported`,
`AI-assisted`) have no real integration point yet anywhere in this codebase (no device
integration, no HL7/FHIR import — that's Phase 18, not built; no patient portal; no AI features)
— tagging support for them now would be fabricating support for integrations that don't exist.
The one place this phase genuinely needs provenance is its own new entity: `ClinicalAlert.Source`
(which rule produced it — "system-derived data," §80's own vocabulary) and `RuleVersion` (§62's
explicit requirement), satisfying provenance for the thing this phase actually builds without
retrofitting the other ~20 entities in this system.

## 2. Entity

### `ClinicalAlert` (`AuditableEntity`, schema `emr`) — system-generated only, no public create endpoint

```
PatientId              Guid (required)
AlertType                enum: AllergyWarning, DuplicateOrder
Severity                   enum: Info, Warning, Critical
Message                     string (required)
Recommendation                string?
Source                          string (required -- e.g. "AllergyWarningRule", §80 provenance)
RuleVersion                       int (required, default 1 -- §62's "rule version")
RelatedEntityType                  string? (polymorphic, e.g. "MedicationOrder" -- mirrors
                                    ClinicalDocument/ClinicalTimelineEvent's established pattern)
RelatedEntityId                     Guid?
Status                                enum: Active, Acknowledged, Overridden, Expired
ExpiresAt                              DateTimeOffset?
AcknowledgedBy                          Guid? / AcknowledgedAt DateTimeOffset?
OverriddenBy                             Guid? / OverriddenAt DateTimeOffset? / OverrideReason string?
```

`Create` is `internal`-shaped in practice (called only from rule-evaluation event handlers, never
exposed via a controller command) — nobody can inject a fake alert through the API, only the
reviewable rule code creates them. `Acknowledge(by, at)` and `Override(by, at, reason)` are the
only two public mutation paths, both requiring `Status == Active`.

## 3. Rule evaluation — new event handlers, zero changes to existing Phase 8 code

A new `INotificationHandler<DomainEventNotification<MedicationOrderPrescribedDomainEvent>>`
(`Features/Emr/ClinicalAlerts/EventHandlers/`) reacts to the **existing** Phase 8 domain event —
checking active allergies and active medication orders for this patient, raising `ClinicalAlert`
rows as needed. This is purely additive: `PrescribeMedicationCommandHandler` itself is untouched,
matching the same "domain events are how cross-cutting side effects happen, not direct handler
edits" pattern every timeline-event handler in this codebase already follows.

## 4. Verification plan

Live walkthrough against the real API+Postgres: record an active Penicillin allergy, then
prescribe a medication named "Penicillin" — confirm an `AllergyWarning` alert is raised
automatically. Prescribe the same medication name again — confirm a `DuplicateOrder` alert is
also raised. Acknowledge one alert, override the other with a reason, confirm both status
transitions and the timeline. Clean up test data afterward.
