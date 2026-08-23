# Phase 4 — Anatomical Body Mapping Blueprint

Design deliverable for Master EMR Spec §12–§16 (Interactive Anatomical Body Mapping). Written
before implementation per the spec's phase-gate rule ("no major coding before this blueprint is
coherent" — PHASE_1_BLUEPRINT.md §8 gate pattern applied again here).

## 1. The Three-Layer Separation (spec §16, non-negotiable)

The spec is explicit: never store only screen coordinates, and separately model (1) anatomical
concept, (2) clinical finding, (3) visual annotation. This blueprint follows that exactly:

| Layer | Entity | Owns |
|---|---|---|
| 1. Anatomical concept | `AnatomicalStructure` | A structured catalog of body-part identifiers — reference data, not clinical data |
| 2. Clinical finding | `AnatomicalFinding` | The actual clinical record — survives independently of any UI |
| 3. Visual annotation | `AnatomicalAnnotation` | Screen/SVG coordinates only — presentation metadata, freely replaceable |

If the body-map UI is rebuilt from scratch later (different SVG asset, different coordinate
system, even a 3D model), only `AnatomicalAnnotation` rows need to change. `AnatomicalFinding`
rows — the actual clinical history — are untouched. This is the architectural point of spec §16.

## 2. `AnatomicalStructure` (reference catalog, new table, seeded not user-created)

Not a free-for-all — a curated, versioned catalog, following the same pattern as `Permission`
("not created through the API", per `PHASE_0_DISCOVERY.md` §5 on `Permission.cs`).

```
Id                  Guid (v7)
Code                string, unique, stable identifier (e.g. "knee", "liver", "right-shoulder" —
                     internal codes for now; see §7 terminology note)
DisplayName         string ("Knee", "Liver")
AnatomicalSystem    enum (Musculoskeletal, Cardiovascular, Respiratory, Digestive, Nervous,
                     Urinary, Reproductive, Integumentary, Endocrine, Lymphatic, Sensory, Other)
AnatomicalRegion     enum (Head, Neck, Chest, Abdomen, Pelvis, UpperLimb, LowerLimb, Spine, Whole)
SupportsLaterality   bool (true for paired structures: knee, kidney, lung; false for midline: liver,
                     heart, spine)
ParentStructureId    Guid? (self-referencing FK — enables a hierarchy: "Knee" under "Lower Limb"
                     under a body region, "Liver" as its own top-level digestive-system structure)
IsActive             bool
```

Seeded with a curated, non-exhaustive starter set covering the spec §13 example list (head,
brain, eye, ear, nose, jaw, neck, shoulder, arm, elbow, wrist, hand, finger, chest, heart, lung,
abdomen, liver, gallbladder, pancreas, spleen, kidney, stomach, intestine, pelvis, spine, hip,
thigh, knee, leg, ankle, foot, skin regions) — expandable later without a data-model change,
matching how `Permission`/`ItemCategory` catalogs already grow via seed updates in this codebase.

## 3. `AnatomicalFinding` (the clinical record — its own aggregate root)

Every field from spec §14, mapped to a concrete type:

```
Id                     Guid (v7)
PatientId              Guid (required)
EncounterId            Guid? (nullable — a finding can be identified outside any single encounter,
                       same rationale as Problem.EncounterId in Phase 2)
AnatomicalStructureId  Guid (required, FK → AnatomicalStructure)
Laterality             enum? (Left, Right, Bilateral, NotApplicable — null/NotApplicable when
                       AnatomicalStructure.SupportsLaterality is false; enforced in the domain
                       factory, not just the UI)
Position               string? (free text — "proximal third", "lateral aspect" — too varied for a
                       closed enum without fabricating a taxonomy)
Surface                string? (free text, same reasoning)
Depth                  string? (free text — "superficial", "deep", "full-thickness")
FindingCategory        enum (Symptom, Sign, Injury, Deformity, Mass, Wound, Lesion, PostSurgical,
                       CongenitalFinding, Other)
FindingType            string (short clinical label, free text — deliberately not a closed enum;
                       the space of possible findings is too large to enumerate without
                       fabricating clinical taxonomy, spec §125 "avoid... unverified" caution)
Description            string (required — narrative, spec §2.3 structured+narrative coexistence)
ClinicianNotes         string?
Severity               enum (Mild, Moderate, Severe, Unknown)
ClinicalStatus         enum (Active, Improving, Worsening, Resolved, Chronic, Unknown) — mirrors
                       Problem's status-not-deletion rule (spec §18 pattern applied here too)
VerificationStatus     enum (Unconfirmed, Provisional, Confirmed, Refuted, EnteredInError)
Code                   ClinicalCode? (owned, reuses the Phase 2 value object — nullable, narrative
                       findings don't require a code)
SuspectedDiagnosisId   Guid? (FK → Diagnosis, nullable)
ConfirmedDiagnosisId   Guid? (FK → Diagnosis, nullable)
OnsetDate              DateOnly?
ResolutionDate         DateOnly?
Author                 Guid? (FK → AppUsers — the recording clinician; nullable to mirror
                       Encounter.ProviderId's optionality rationale from Phase 2)
```

`Duration` (spec §14) is deliberately **not** a stored field — it's fully derivable from
`OnsetDate`/`ResolutionDate` (or "ongoing" when `ResolutionDate` is null) and storing it
separately would let it drift out of sync with the two dates it's derived from. Computed in the
DTO/query layer instead.

**"Related images / imaging studies / documents / procedures"** (spec §14) are **not** FKs on
`AnatomicalFinding`. Those subsystems don't exist yet (Radiology = Phase 7, Documents = Phase 15,
Procedures = Phase 13) — adding forward-reference columns to tables that don't exist yet would
mean guessing their shape now and likely getting it wrong (spec §4 "do not prematurely implement
deep coupling with unfinished systems"). Instead, `AnatomicalFinding` is the referenced side: when
Phase 7/13/15 land, *they* add a nullable `AnatomicalFindingId` FK pointing back here. This mirrors
how `Diagnosis.ProblemId` already points at `Problem` rather than the reverse. Documented as a
required integration point for those future phases (added to their blueprint sections when
written).

Status transitions, never deletion — same convention as `Problem`/`Diagnosis`: `ClinicalStatus`
changes are recorded via a domain event (`AnatomicalFindingStatusChangedDomainEvent`) and the row
persists. Spec §15 "do not delete historical findings when they resolve" is the direct instruction
for this.

## 4. `AnatomicalAnnotation` (visual layer — one-to-many per finding)

```
Id                  Guid (v7)
AnatomicalFindingId Guid (required, FK → AnatomicalFinding)
BodyMapView         enum (AnteriorBody, PosteriorBody, LeftLateral, RightLateral, Skeleton,
                     MajorJoints, MajorOrgans, Musculoskeletal, Dermatological)
CoordinateX         decimal (normalized 0.0–1.0, not raw pixels — resolution-independent, so the
                     same annotation renders correctly regardless of the viewer's screen/SVG size)
CoordinateY         decimal (normalized 0.0–1.0)
RegionId            string? (optional — an SVG region/path element id, when the chosen UI approach
                     is click-a-region rather than pin-a-point; see §6)
```

One `AnatomicalFinding` may have zero, one, or several `AnatomicalAnnotation` rows (e.g. the same
finding shown on both the anterior view and a joint-detail view). Deleting/replacing an annotation
never touches the finding it visualizes — enforced by keeping this a genuinely separate table with
its own lifecycle, not an owned/embedded value on `AnatomicalFinding`.

## 5. Aggregate Boundaries and Ownership

Same pattern as Phase 2 (`PHASE_1_BLUEPRINT.md` §3): every entity here is its own aggregate root
keyed by `PatientId` (`AnatomicalFinding`) or by its parent's id (`AnatomicalAnnotation` by
`AnatomicalFindingId`) — no deep object graphs, no `Patient.AnatomicalFindings` navigation
collection. `AnatomicalStructure` is reference data, queried like `ItemCategory`/`Permission`, not
a clinical entity.

## 6. Body-Map UI Approach — Explicit Scope Decision

Building anatomically precise, licensed medical illustrations (the kind seen in commercial EHRs)
is a real graphic-design/medical-illustration undertaking, not something to fabricate. Per spec §6
("do not invent product features without evidence") applied to *visual assets* rather than
features: this blueprint commits to a **v1 simplified interactive body diagram** —

- A basic front/back humanoid silhouette (SVG, hand-authored, MIT-licensed-quality-bar simple
  shapes) divided into clickable polygon regions for the major `AnatomicalStructure` entries
  (head, chest, abdomen, pelvis, each limb segment, etc.) — not fine-grained enough for e.g.
  "posterior cruciate ligament" but sufficient for the region-level structures in the Phase 4
  seed catalog.
- Each clickable region's `id` attribute matches an `AnatomicalStructure.Code` (or resolves to one
  via a small lookup), and clicking it opens the finding-entry form pre-scoped to that structure.
- `AnatomicalAnnotation.BodyMapView` starts with `AnteriorBody`/`PosteriorBody` only in v1 —
  `LeftLateral`/`RightLateral`/`Skeleton`/`MajorJoints`/`MajorOrgans`/`Musculoskeletal`/
  `Dermatological` are modeled in the enum (spec §13 lists them) but their SVG assets are not
  built in this pass — deferred, not faked with a placeholder image.
- This satisfies spec §16's actual requirement (clinical meaning survives independent of the
  visual): the simplified v1 SVG can be swapped for detailed medical illustrations later purely at
  the `AnatomicalAnnotation`/frontend layer, with zero changes to `AnatomicalFinding` data.

This is a scope decision, not a shortcut — flagged here explicitly per working-rules guidance
rather than silently under-building. If a licensed anatomical illustration set becomes available,
swapping it in is exactly what this architecture was built to allow.

## 7. Terminology Note

`AnatomicalStructure.Code` values are internal-only in Phase 4 (no SNOMED CT body-structure
integration — same "no terminology server yet" position as Phase 2's `ClinicalCode`, documented in
`PHASE_0_DISCOVERY.md` §4). `AnatomicalFinding.Code` (the owned `ClinicalCode` value object) is
where an actual coded diagnosis/finding term would go when a terminology source exists; it's
independent of `AnatomicalStructure.Code`, which only identifies *where* on the body, not the
clinical concept itself.

## 8. Command/Query Map

`Features/Emr/AnatomicalStructures/`:
- Queries only: `ListAnatomicalStructures` (reference data, no create/update via API — seeded).

`Features/Emr/AnatomicalFindings/`:
- Commands: `RecordAnatomicalFinding`, `UpdateAnatomicalFindingStatus`,
  `LinkAnatomicalFindingDiagnosis` (sets Suspected/ConfirmedDiagnosisId — separate from status
  update since it's a distinct clinical action with its own audit-worthy moment, mirrors why
  `Diagnosis` has its own `ChangeStatus` separate from `Problem`'s).
- Queries: `GetAnatomicalFindingById`, `ListAnatomicalFindingsForPatient` (filterable by
  `AnatomicalStructureId`, `ClinicalStatus`), `ListAnatomicalFindingsForStructure` (the "click the
  knee, see everything ever recorded there" query — spec §135's core acceptance scenario).

`Features/Emr/AnatomicalAnnotations/`:
- Commands: `AddAnatomicalAnnotation`, `RemoveAnatomicalAnnotation`.
- Queries: `ListAnnotationsForView` (all annotations for a given `PatientId` + `BodyMapView`, to
  render one view of the body map in one request — spec §98 performance rule, one indexed query
  per view render, not N+1).

## 9. Permission Map

`emr:anatomical-findings:read`, `emr:anatomical-findings:write` — the reserved namespace from
`PHASE_1_BLUEPRINT.md` §5, now spent. `AnatomicalStructure` reference data reads ride on
`emr:anatomical-findings:read` (no separate permission for a read-only seeded catalog, consistent
with how `ItemCategory`/`UnitOfMeasure` reads aren't separately gated from `Item` reads either).

## 10. Timeline Integration

`AnatomicalFindingRecordedDomainEvent` and `AnatomicalFindingStatusChangedDomainEvent` get
`ClinicalTimelineEvent`-writing handlers, following the exact Phase 2 pattern (`EventType` values
`emr.anatomical_finding.recorded` / `emr.anatomical_finding.status_changed`, added to
`ClinicalTimelineEventTypes`). This is what makes "Liver finding → diagnosis → labs → ultrasound →
notes → follow-up" (spec §135) show up on the patient's unified timeline, not just on a
body-map-specific screen.

## 11. Gate

Blueprint is coherent: the three-layer separation is concrete and typed, every field from spec
§14 is accounted for (mapped to a real column or explicitly deferred with a stated reason), the
UI scope decision is explicit rather than silent, and the aggregate/permission/timeline story
matches the established Phase 2 pattern exactly — no new architectural primitives invented.
Proceeding to implementation.
