# Product Improvement Progress

Living tracker for the product-completion pass: finish existing workflows end-to-end before
polishing, reuse existing services/permissions/business rules, never invent product behaviour.
Newest session first. Status values: `VERIFIED` (built, tested, exercised in a browser against a
real API + Postgres), `DONE` (built and tested, browser check pending), `IN PROGRESS`,
`DECISION NEEDED`, `NOT STARTED`.

## 2026-10-27 — Visits: one fixed facility, physiotherapy by default (`DONE`)

The product owner asked that the facility no longer be asked for (the hospital has one, the main building) and that
the department always start at Physiotherapy. This applies to both places a visit is opened: New Visit and the
chart's Encounters section.

- **One shared file.** `encounters/encounter-defaults.ts` holds both defaults and is used by the two forms:
  - **facility:** the catalog item with code `MAIN`; if `MAIN` is ever renamed, the only facility in the catalog is
    used instead;
  - **department:** `PHYSIO`.
- **Facility hidden.** The facility field is gone from both forms. The visit is still saved with the facility's
  catalog id and name, as before. If the catalog has no usable facility, the form says so instead of silently
  refusing to open the visit.
- **Department pre-filled.** The department starts at Physiotherapy and can still be changed. A visit opened from
  an appointment keeps the appointment's department.
- **No backend change.**
- **Verified:**
  - specs: the defaults (MAIN, the single-facility fallback, no guess when several exist, PHYSIO), and the chart
    form opening a visit at MAIN / PHYSIO without asking;
  - lint, 119 tests, build;
  - a browser run of New Visit: the form shows Physiotherapy with no facility field, and the visit posts with
    `facility-MAIN` and `department-PHYSIO`.

## 2026-10-27 — New Visit body map uses the physiotherapy body chart (`DONE`)

The product owner asked for New Visit's body map to look and work like the physiotherapy assessment's body
chart, with the rest of the assessment staying in the patient chart.

- **Shared component.** The body chart moved to `app/body-chart/` and is now shared by both screens:
  - `BodyChartComponent`, plus `body-chart.models.ts` (`BodyChartView`, `BODY_VIEWS`, `regionAt`, `ChartPoint`,
    `BodyChartMark`, `mirrorPoint`);
  - the drawings moved from `public/physio/` to `public/body-chart/`;
  - the view labels moved to `emr.bodyChart.*`.
- **New Visit.** The injury step shows the four traced views instead of the front-only silhouette:
  - a click anywhere places a numbered circle;
  - `injuryRegionAt` names the visit's region and side from the chart's finer region;
  - the arrow keys move the circle;
  - changing the side mirrors the circle;
  - each added injury keeps its numbered circle, and the injury chips carry the same number.
- **Region list kept.** The region list stays under the chart, as the keyboard path and the quick one; a region
  picked from it is drawn at a default point that the chart itself names as that region.
- **No backend change.** What is saved is unchanged: an anatomical finding with structure and side. The circle's
  position is only how the injury is marked while the visit is written.
- **Out of scope.** The overview's injury card still shows the old silhouette: the overview's content is kept
  as the product owner asked.
- **Verified:**
  - specs for the region mapping (every view, both sides, every list default) and for the map component
    (four views, click → region/side/spot, structure missing from the master is ignored, numbered circles);
  - lint, 114 tests, build;
  - a browser run of New Visit: a click on the left knee picks Leg / Left, and the visit and its finding post.

## 2026-10-26 — Physiotherapy assessment and MMSE / Modified Ashworth reverted (on request)

* **Reverted on request:** #201 (New Visit step 3 as the physiotherapy assessment) and #203 (its source images,
  MMSE and Modified Ashworth). New Visit's injury step is back as it was, and the outcome instruments are back to
  FIM, Berg, Barthel and TUG.
* **Database:** `PhysiotherapyAssessments` had already been applied, so it stays and
  `RemovePhysiotherapyAssessments` drops the table. Its Down recreates the table.

## 2026-10-25 — Billing patient charge bridge (#144) ported onto main

#144 (`billing-patient-charge-bridge`) branched before main grew its own patient billing (service price
list, insurance split, claims), and introduced a second, incompatible `PatientCharge`. It was ported rather
than merged, and is closed as superseded.

* **Pharmacy → Billing (DONE):**
  * A `Pharmacy.DispenseLine.Charged.v1` event becomes a pending `Pharmacy`-category charge on main's
    `PatientCharge`, keyed `pharmacy-dispense-line:{id}` (the existing unique `SourceKey`, plus the inbox
    guard `pharmacy-charges`).
  * The charge is priced from the patient price list when the list prices the item. Otherwise it shows as
    "Awaiting price". Invoicing prices it, or refuses and names the item.
  * A return shrinks a pending charge, and voids it when everything came back. After invoicing, the
    returned quantity is credit due. It is credited automatically on a posted invoice, or later from Billing
    → Patient Charges, at what the charge's own invoice line billed.
  * Medication lines carry the item and the policy tax code. Insurers can cover the new `Pharmacy` category.
* **Policy:** `PatientChargePolicy` holds the default price list and tax code
  (`GET/PUT billing/charge-policy`, `billing:services:manage`).
* **Billing app:** new Patient Charges page (`/billing/patient-charges`), with a cross-patient worklist,
  medication pricing defaults and "Credit returns", in en/ar.
* **Also from #144:**
  * Data scope extended to many billing lists.
  * Profitability-by-dimension report, with its page now translated.
  * Statement rows link to account activity.
  * Landed-cost charges in a foreign currency.
  * Rounding of carried-over shares.
  * Credit Warn audit record.
  * Every Billing add/submit form opens from a button, with en/ar keys.
* **Migration:** `BillingPatientChargeBridge` (after Baseline8) replaces #144's
  `AddLandedCostChargeCurrency`, which sorted before Baseline8, and backfills both.
* **Known limit:** crediting a return on an insured medication charge takes back only the patient's line.
  The insurer share stays as claimed.

## 2026-10-23 (later) — Hospital map: floors on/off, and the same map in Inventory

* **Floor switches:** every floor on the map switches on and off independently. There are also "Show
  all" and "Hide all" buttons, and clicking a floor in the summary shows only that floor. The camera
  frames the floors that are on, the list follows them, and the choice is remembered per browser.
* **Shared component:** the map is now `<gl-hospital-map>` in his-shared, hosted by EMR
  (`/emr/hospital-map`) and Inventory (`/inventory/hospital-map`, new nav row). Its words are under
  `hospitalMap.*` in each app's catalog, guarded by `hospital-map-keys.spec.ts`.
* **Permission:** new `facility:map:read` opens the map. Bed status is added only for callers who also
  hold `emr:adt:read`.
* **Handoff:** for the Inventory team in `docs/backend/Facility/HOSPITAL_MAP.md`, covering linking
  warehouses to spaces and adding an overlay.
* **Fixed on the way:** the Inventory nav search showed raw keys (`nav.searchPlaceholder`); it now
  reads `navSearch.*`.

## 2026-10-23 — Hospital building in 3D, and wards/rooms/beds from the architectural plans

Source: MOH-P01-24 Greenland Hospital (Archicad, sheets A.02–A.08, 1:100, 2025-05-31). Traced by
`tools/facility/build_greenland_layout.py` into `Datasets/greenland-hospital-layout.json.gz` (floors,
wall lines, 232 labelled spaces) and `GreenLand.API/FacilityPlans/GLH/*.webp` (one plan image per floor).

* **Data:** new `facility` schema — `Buildings`, `Floors` (level, elevation, plan placement, wall lines),
  `Spaces` (floor-prefixed code, number as drawn, en/ar name, use, area, label position, link to the
  ward room). `FacilityLayoutSeeder` runs in every environment, additive per code.
* **Wards:** `IPD-F1` (First Floor, 8 rooms, 17 beds) and `IPD-F2` (Second Floor, 7 rooms, 15 beds), with
  rooms coded like `F1-628` and beds `A`, `B`, `C`… — counted from the bed symbols on the plans.
* **3D map:** EMR → Reports → Hospital Map (`/emr/hospital-map`, `emr:adt:read`).
  * Floors are stacked at their elevations, each with its drawing; the traced walls are cut away at 1.4 m.
  * Every space has a marker, coloured by use; ward rooms are coloured by live bed occupancy.
  * Controls: isolate a floor, adjust floor spacing, toggle walls, search, and select a room for its
    details and beds.
  * A list view gives the same data without WebGL.
* **Security:** plan images and walls are served only through the API, to signed-in users. They are not
  public static files.

Open questions for the architect / owner (the map flags each affected room):
* Each ward sheet says "20 Beds", but 17 beds are drawn on the First Floor and 15 on the Second.
* The First and Second Floor sheets share room numbers 601–643, so codes are floor-prefixed.
  A stamp reading 513 appears on F2 and one reading 630 on GF.
* Two two-bed bays have no room stamp and were numbered 630 and 636. The nurse station uses 610
  from beside its stamp, and the B1 east stair was numbered 304.
* Floor height is assumed to be 3.6 m, because no sections were supplied.

## 2026-10-26 — physiotherapy assessment (chart › Treatment & Rehab)

The hospital supplied its physiotherapy assessment form (Word). An earlier attempt copied the form into New Visit
as 13 sections of mostly free text and was reverted (#211). This one was agreed on an interactive prototype.
Decisions taken with the product owner:
- **Placement:** a section of the patient chart, not New Visit.
- **Content:** use the form's clinical content, not its layout.
- **Body chart:** imitate the form's drawing.

- **Section:** «Physiotherapy Assessment», first in Treatment & Rehab, and a Physiotherapy and Neurology
  department favourite. Permissions `emr:physio-assessments:read` and `emr:physio-assessments:write`;
  Administrator gets them at startup, other roles are given them in role management.
- **Lifecycle:**
  - An initial assessment opens on the visit in progress, with the visit's chief complaint.
  - It is a **draft** saved as the therapist goes, then **signed** (finalize). Signing needs the chief
    complaint and at least one pain site, or pain marked not applicable.
  - A signed assessment is read-only. A wrong one is marked entered in error with a coded reason; a draft is
    discarded instead.
  - A **reassessment** starts from the last signed assessment's content, and the screen shows the earlier
    value beside each one that changed: pain by time of day, range of motion, Oxford grade.
  - One draft at a time per patient. Signing writes a timeline entry.
- **Five steps:**
  1. **Complaint and present history:** complaint, onset (number plus days/weeks/months/years), mode of
     onset, mechanism (narrative), and course.
  2. **Pain (SOCRATES):**
     - The form's drawing, traced to vector (front, right side, left side, back) as
       `his-emr/public/physio/*.svg`.
     - Clicking places a numbered circle that is named by its body region and can be resized; from the
       keyboard, Enter places one and the arrow keys move it.
     - Each circle carries its onset, character, NPRS morning / during activity / at night (read as the VAS
       level — none, very mild … intolerable), and what makes it worse or better.
     - Radiation and associated symptoms are recorded once. The overall severity sits on a VAS line.
       «Not applicable» removes the tool.
  3. **History:**
     - Past history: TB, asthma, blood pressure, diabetes, cardiac / injuries / surgeries with an
       explanation only behind a Yes.
     - Family history, smoking (number a day + since), alcohol.
     - Social: occupation from the catalog, floor, stairs, marital status, children, family support,
       socioeconomic status.
     - Functional history.
     - Medications and allergies are **read from the chart**, not typed again.
  4. **Objective examination:**
     - Posture and skin findings, palpation.
     - Range of motion against its AAOS normal (with % of normal), Oxford 0–5 strength, reflexes (deep
       tendon 0–4, superficial and pathological ±), sensation.
     - Special tests, suggested from the regions that hurt.
     - Gait pattern, step and stride length, true and apparent limb length.
     - Vital signs, Berg and Ashworth are **read from their own records**, with a «Record» shortcut.
  5. **Analysis and plan:**
     - Summary and ICF in its five categories.
     - Short- and long-term goals; a goal can be **made a care plan** in one click and stays linked.
     - Interventions with frequency, and a home programme (exercise, sets, reps, times a day).
- **Structured data:**
  - The content is one versioned `jsonb` document (`PhysiotherapyAssessmentContent`, schema 1), checked on
    every save:
    - ranges (NPRS 0–10, Oxford 0–5, reflex grades);
    - the fixed lists in `PhysiotherapyReference` (29 movements with normals, 22 muscle groups, 11 reflexes,
      body regions);
    - every coded id an active item of its own catalog;
    - a goal's care plan belongs to the patient.
  - New admin-managed bilingual catalogs: `pain-character`, `pain-aggravating-factor`, `pain-easing-factor`,
    `pain-associated-symptom`, `posture-finding`, `skin-finding`, `special-test` (the code's prefix is the
    region, which drives the suggestions), `physio-intervention`, `home-exercise`.
  - Free text only for narrative.
- **Migrations:**
  - `PhysiotherapyAssessmentRecords`, then the routine squash to `Baseline9` (link 9). The folder had crossed
    the 500,000-line trigger; after the squash it is 168,280 lines across 4 files.
  - `deploy.yml` runs `migrate-baseline-8-idempotent.sql` and `adopt-baseline-9.sql`.
- **Verified:**
  - Domain tests: 18 (lifecycle, every content rule, reference lists).
  - Application tests: 7 (start from the visit's complaint, one draft at a time, reassessment from the last
    signed one, catalog and range refusals, care plan of another patient refused, discard and withdraw,
    timeline). Guard tests pass.
  - Migration-chain tests on Postgres: 37, none skipped. No pending model changes.
  - his-emr specs: the section and the client rules (region mapping, VAS levels, suggestions).
  - Lint, tests and build.
  - API smoke test on a fresh database from Baseline9:
    - start, save (enum strings and catalog ids bind), unknown region refused (400), sign, change after
      signing refused (409);
    - reassessment copies the signed content; content read back with nulls saves again; discard; the
      timeline row is written.
  - Screenshots, Arabic and English, desktop and 390 px, with no horizontal overflow. They showed the ROM
    table clipped beside the MMT card, so ROM and MMT now stack at full width. Knee extension was missing
    from the ROM list, so `KNEE-EXT` was added (normal 0°; a lag is recorded negative, with no percentage).

## 2026-10-26 — MMSE and Modified Ashworth Scale added to the outcome measures

The product owner asked for the MMSE and the Modified Ashworth Scale, each score shown with its description for
the therapist, as Berg and the others already are. The Barthel Index was already in place. Decisions taken
with the product owner:
- **Ashworth:** a fixed list of muscle groups, each side graded separately.
- **MMSE:** off by default, like FIM, because of its licence.

- **MMSE** (`OutcomeInstruments.MmseInstrument`, scored, 0–30, `RequiresLicence`):
  - Eleven tasks: orientation to time /5 and place /5, registration /3, attention /5 (serial 7s or WORLD
    backwards, better task), recall /3, naming /2, repetition /1, three-stage command /3, reading /1,
    writing /1, copying /1.
  - Each task carries its instructions as a hint, and each score its description ("3 of 5 correct").
  - Bands: ≤ 9 severe, 10–17 moderate, 18–23 mild cognitive impairment, 24–30 normal.
  - Starts switched off; the administrator turns it on in the outcome-instrument settings once the PAR
    licence is in place.
- **Modified Ashworth Scale** (`MasInstrument`), a new instrument kind, **Profile**:
  - Seven muscle groups, right and left: elbow flexors, wrist flexors, finger flexors, hip adductors, knee
    extensors, knee flexors, ankle plantar flexors.
  - Grades 0, 1, 1+, 2, 3, 4, each with its published description. 1+ is stored as 1.5 and written "1+"
    (`OutcomeOption.Display`).
  - Only the muscles examined are graded; picking a grade again clears it. There is **no total**: grades of
    different muscles are not added. `OutcomeMeasure.Total` is now nullable (migration
    `OutcomeProfileInstruments`).
  - The card lists each muscle's latest grade with the grade it had the previous time (green when lower). The
    history compares item by item with ↓ / = / ↑. The visit chips and the overview show "n graded"; the
    timeline says "MAS recorded: n graded".
  - It cannot be a care-plan goal: the domain refuses it, and the goal picker leaves it out.
- **Phones:** each score's description now stays beside it, one option per line (it was hidden below 640 px).
- **Verified:**
  - Domain tests: MMSE item maxima, total 30, bands at every boundary, licence; Ashworth grades and 1+,
    partial grading, no total, refusals, no care-plan goal.
  - Application tests: instrument list and defaults, recording Ashworth through the command, the care-plan
    refusal, the timeline text.
  - his-emr specs for the Ashworth form and card; his-emr lint, 99 tests and build.
  - Screenshots in Arabic of the cards, the Ashworth form and history, the MMSE form, and the MMSE form on a
    phone.

## 2026-10-23 — simpler patient chart: pinned banner, section menu, favourites (phase 1)

The product owner found the whole patient chart too complex: a tall patient card, ten group tabs, a row of
sub-tabs, and a department filter that hid areas. Phase 1 was agreed on an interactive prototype; the
overview's content was explicitly kept unchanged.

- **Banner:**
  - `PatientHeaderComponent` is two short lines that stay pinned under the site header: the name and
    handling status (deceased, inactive, VIP, confidential); then MRN, sex, age, blood group and phone,
    and where the patient is now (bed and stay day, else the open visit's department and clinician).
  - Safety chips are unchanged: worst allergy, isolation, critical alerts or results, high-acuity triage.
  - One **Actions** menu replaces the button column:
    - **Record:** vital signs, new order, prescribe, outcome measure, clinical note, follow-up. Each opens
      its section and appears only with the write permission.
    - **Patient:** edit, book an appointment, admit or change bed, print summary, break-glass.
  - The identity strip that replaced the card on scroll is gone; the banner itself stays.
  - On a phone or a short screen the banner scrolls away.
- **Section menu** (`ChartSectionNavComponent`), replacing the group and sub-tab rows:
  - Eight groups: Summary, Visits & Stay, Treatment & Rehab, Clinical Assessment, Orders & Results,
    Medications, Nursing, Documentation (`CHART_GROUPS`).
  - A group is folded unless it holds the open section or the clinician unfolded it.
  - **Go to** search over every section, in either language, tolerant of Arabic spelling (hamza, taa
    marbuta, diacritics); Enter opens the first match.
  - Counts come from the chart context already loaded: allergies, alerts, and unacknowledged critical
    results. Counts that need action (critical) are also shown on their folded group.
  - Pinned beside the content on a wide screen; on a narrow one it folds behind one button naming the open
    section.
- **Favourites instead of hiding:**
  - `clinical-area-profile.ts` (which hid areas by department) is replaced by `chart-favorites.ts`: a short
    list per department (e.g. Physiotherapy: outcomes, care plans, follow-ups, assessments, body map,
    appointments).
  - Each clinician stars or unstars sections. Their list is kept per user and per department in the
    browser (`localStorage`).
  - Nothing a user may read is hidden any more.
- **Overview:** content unchanged. Card headers now wrap their button under the title when the column is
  narrow (the column is narrower beside the menu).
- **Verified:**
  - New specs for the section menu (folding, attention on a folded group, search in both languages,
    stars) and the favourites (defaults, per-user/department storage, corrupt entries).
  - his-emr lint, tests and build.
  - Screenshots in English and Arabic at 1440 px and 390 px: overview, scrolled, search, Actions menu,
    starring, phone menu; no horizontal overflow on the phone.
- **Next (not built):**
  - Counts for every section need a chart-summary endpoint.
  - Favourites could move to the server-side user preferences to follow a clinician across devices.
  - Phases 2–3 (simpler overview, one pattern for all tabs) await the product owner.

## 2026-10-23 — outcome measures linked to visits, follow-ups and care plans

The product owner could not find the outcome measures where therapists work: the tab sat under "Clinical"
and nothing tied a score to a visit, a follow-up or a care plan. Decisions taken with the product owner:
**measurable care-plan goal**, and **follow-ups ask for specific measures**.

- **Placement:** the **Rehab Outcomes** tab moves to the **Treatment & Follow-up** group, between Care Plans
  and Follow-Ups.
- **Visits:**
  - A measure is filed under the visit it was taken in. The form offers the patient's visits, defaulting
    to the open one, and the server falls back to the open visit; a visit of another patient is refused.
  - The Encounters tab lists the measures taken in each visit, both on the current visit and as a column
    of the history.
- **Follow-ups:**
  - `FollowUp.RequiredOutcomeInstrumentCodes` holds the measures to take at the follow-up. They are chosen
    when planning it and can be changed while it is open (`PUT emr/follow-ups/{id}/outcome-measures`).
  - Each row shows them as chips: ticked when taken, with a **Record** shortcut when pending. The shortcut
    opens the outcome form on that instrument at the follow-up timepoint.
  - `OutcomeMeasure.FollowUpId` holds the link; only the follow-up timepoint may carry it.
- **Care plans:**
  - `CarePlan.OutcomeInstrumentCode` / `OutcomeTargetScore` / `OutcomeTargetDate` hold a measured goal on
    the instrument's own scale, e.g. Berg ≥ 45 by a date, or TUG ≤ 14 s. It is set at creation or later
    (`PUT emr/care-plans/{id}/outcome-target`).
  - The plan shows where the patient started (last score before the plan, else the first after), the
    latest score, a progress bar and **Goal reached** when the latest score meets the target.
  - Reaching the goal does not close the plan; the clinician still closes it.
- **Migration:** `OutcomeMeasureLinks` (additive).
- **Verified:**
  - Application tests: visit link and foreign visit refused; follow-up asks, records and lists taken
    measures; follow-up link only at the follow-up timepoint; care-plan goal validated on the instrument's
    scale with baseline/latest/reached computed and the goal cleared.
  - New UI specs for the follow-up, care-plan and visit links.
  - his-emr 89 tests, lint and build.
  - Screenshots in Arabic.

## 2026-10-23 — migration squash to Baseline8 (link 8)

- **Routine squash, no schema change.**
  - The squash trigger `MigrationsFolder_IsNotYetDueForARoutineSquash` (500,000 lines) was already red on
    `main` (~522,000). The outcome-measures migration took the folder to 582,494 lines across 18 files,
    one migration short of the 600,000 compile budget.
  - `Baseline7` + the seven migrations after it (PatientBilling … RehabOutcomeMeasures) fold into
    `20261023053244_Baseline8`. The folder is now **166,737 lines across 4 files**.
- **Recipe from `docs/backend/Shared/migrations.md`:**
  - id list and idempotent script generated before deleting anything;
  - the six `pg_trgm` indexes carried again (none of the seven had raw SQL);
  - `adopt-baseline-8.sql`;
  - `MigrationBaselineTests` link 8;
  - `deploy.yml` link 8 (scp list + `run_link`).
- **Verified:**
  - `~MigrationBaseline` 34/34 on Postgres, including the fresh-database schema equivalence and the adopt
    chain.
  - No model drift.
  - Full backend suite.

## 2026-10-23 — rehabilitation outcome measures (FIM, Berg, Barthel, TUG)

Closes the "scored-instrument framework" gap deferred in `PHASE_6_ALLERGIES_VITALS_ASSESSMENTS_BLUEPRINT.md` §1, for
the standardized rehabilitation instruments the hospital uses. Decisions taken with the product owner:
generic framework; instruments fixed in code (admin only switches them on/off); a dedicated chart tab with
admission → discharge comparison; FIM built but **off until the hospital confirms its UDSMR licence**.

- **Instruments are fixed, versioned definitions** (`OutcomeInstruments`, Domain):
  - Each definition holds its items and their allowed scores (bilingual), item modes, subtotals,
    interpretation bands and timed trials. Nothing is editable, so scores stay comparable with the
    literature and with each other. A new instrument is a new definition and needs no new screen.
  - **FIM** (version 1): 18 items, levels 1–7, with no blanks allowed ("1 if not testable").
    - Modes: L walk/wheelchair/both, N auditory/visual/both, O vocal/nonvocal/both.
    - Subtotals: motor 13–91 and cognitive 5–35; total 18–126.
    - The UDSMR copyright notice is shown with the instrument.
  - **Berg Balance Scale**: 14 items scored 0–4, total 0–56. Bands: 0–20 high, 21–40 medium, 41–56 low
    fall risk.
  - **Barthel Index**: 10 items, each limited to its published scores (e.g. bathing 0/5; transfers and
    mobility 0/5/10/15), total 0–100. Bands: 0–20 total, 21–60 severe, 61–90 moderate, 91–99 slight
    dependency; 100 independent.
  - **TUG**: 1–3 trials; the result is their mean to 0.1 s. The walking aid is required (coded).
    Below 12 s is within normal limits; 12 s or more is increased fall risk.
- **`OutcomeMeasure`** (`emr.OutcomeMeasures` + `emr.OutcomeMeasureResponses`):
  - Stores every answer, plus the server-scored total and band as of that time, against the instrument
    version.
  - Each measure belongs to the admission (rehabilitation episode) it was taken in. A discharge or
    follow-up score taken after the patient left belongs to the episode just ended.
  - One admission score and one discharge score per instrument per episode; interim and follow-up scores
    are unlimited.
  - Never edited: a wrong one is marked entered in error with a coded reason, then taken again.
  - Recording writes the clinical timeline through a domain event.
- **`OutcomeInstrumentSetting`**: per-instrument on/off. With no setting row, an instrument is on unless it
  requires a licence.
- **API** `api/v1/emr/outcome-measures`:
  - `instruments`
  - `instruments/{code}/active`
  - `patient/{id}`
  - `POST` to record
  - `{id}/entered-in-error`
- **Permissions:** `emr:outcome-measures:read|write|manage` (seeded; **assign them to the therapy roles at
  go-live**).
- **Migration:** `RehabOutcomeMeasures` (additive).
- **UI:**
  - New chart tab **Rehab Outcomes**, in the Clinical group and on every department's chart. One card per
    instrument shows the latest score, the coloured band, and admission → discharge with the change
    (TUG improves downwards).
  - The recording form scores each item by choosing one of its options, with a live total, subtotals and
    band, and saves only when complete.
  - History per instrument: trend chart, item-by-item admission vs discharge table, and the list with
    entered-in-error.
  - Patient overview gets a **Rehab outcomes** card.
  - Settings page **Outcome Instruments** (manage permission) switches instruments on and off, with the
    FIM licence note.
- **Verified:**
  - Domain tests (scoring, bands at boundaries, completeness).
  - Application tests (FIM off by default, episode linking, one admission score per episode,
    entered-in-error then re-record, invalid answers refused, timeline).
  - Full backend suite.
  - his-emr lint, tests (82) and build.
  - Screenshots en/ar at desktop and mobile (RTL numbers kept in reading order).

## 2026-10-09 — critical-path UI tests, and the bugs they found

- **Component tests for the four highest-risk chart screens** (his-emr had 9 spec files, none of them for a
  clinical write). Each tab renders for real: template, PrimeNG controls, the English catalogue. Only its
  edges are mocked (domain services, permissions, toasts, reference lookup), and interactions go through
  the DOM. Harness: `his-emr/src/app/testing/chart-test-harness.ts`, excluded from the app build.
  - Prescribing (`medications-tab`, 8 specs): coded ids sent rather than text; cannot be filed without a
    frequency; duplicate-drug warning; critical preflight finding shown; preflight outage never blocks;
    failure keeps the draft; discontinue needs a coded reason; read-only without permission.
  - Orders (`orders-tab`, 6): nothing placed before the basket is submitted; a lab order needs a catalogued
    test; partial failure; cancel vs discontinue, each with a reason; read-only.
  - MAR (`mar-tab`, 8): the wristband must match before charting; the confirmation names drug, dose, route
    and local time; a declined confirmation charts nothing; identity is asked again per dose; undispensed
    dose warning; not-given needs a reason; correction keeps the original; read-only.
  - ADT (`admissions-tab`, 6): admit needs a bed plus a coded diagnosis; transfer needs a bed and takes a
    coded reason; discharge names what is outstanding and needs confirmation; cancel needs a reason;
    read-only.
  - Mutation-checked: breaking the component makes the specs fail.
  - The his-emr jest config now runs every spec in `Asia/Hebron`.
- **Bugs found and fixed:**
  - **Orders basket, partial failure.** Basket submission used one `forkJoin`, so when one order failed,
    the ones already placed stayed in the basket. A retry placed them a second time (e.g. a duplicate
    CBC). Each order is now placed independently, and only the failed ones remain to retry, with a
    "{placed} placed; {failed} still in the basket" message.
  - **Every clinical timestamp showed UTC (three hours off on the ward).**
    - 42 places across 25 screens cut the time out of the API's UTC instant (`| slice: 0 : 16`,
      `.slice(0, 16)`). These covered the MAR, the give-dose confirmation ("scheduled 09:00" for a 12:00
      dose), vitals, orders, admissions/transfers, critical labs, notes, the due-medications round, the
      theatre list, etc.
    - They are replaced by `shared/local-time.ts` (`emrWhen` pipe, `localDateTime`, `localClock`,
      `localDay`). The display string is wrapped in an invisible LTR isolate, so Arabic keeps
      "2026-10-09 12:00" in reading order.
    - A guard spec fails on any new UTC cut.
  - **Procedures form.** "Performed at" was pre-filled with the UTC clock in a local `datetime-local`
    input, so an untouched default saved a time three hours early. It now uses `toLocalInput(new Date())`.
- **Follow-up done (same day): the day of an instant is the local day.**
  - Checked each field against the backend type. All 54 `*At` fields cut to a day are `DateTimeOffset`
    instants, which were showing the UTC date (yesterday from local midnight to 02:00/03:00). They now go
    through `emrWhen: 'date'` / `localDay`. This covers tables, encounter pickers, the census, the patient
    list, the profile cards (`formatDay`) and template versions.
  - Kept as they are, as true calendar dates:
    - `startDate` / `endDate` (`DateOnly`).
    - `plannedDischargeAt`, a chosen day stored as UTC midnight.
  - `localDay` returns a `yyyy-MM-dd` value unchanged, so a date of birth is never shifted.
  - The guard spec now also rejects a day cut from any `*At` field (`plannedDischargeAt` exempt).

## 2026-10-09 — nursing tasks on a shared queue-task platform

- **Shared platform, not an EMR task engine (spec §62).**
  - New `workflow.QueueTasks` (`QueueTask` entity, Workflow module), a sibling of the approval-bound
    `WorkflowTask`.
  - A queue task belongs to a source (module, entity type, id), sits on a queue key and may have an
    assignee. It carries a due time, a grace period, an optional repeat (every N minutes until a time)
    and a two-level escalation state.
  - Completing or cancelling a repeating task creates the next occurrence in the same series;
    cancelling may stop the whole series. Cancellation reasons are coded (`reason-task-cancellation`).
  - `EscalateOverdueQueueTasksCommand` (minute sweep `QueueTaskEscalationHostedService`, heartbeat +
    `/health/ready` check `queue-task-escalation-sweep`):
    - Level 1 at the due time (category `sla-reminder`).
    - Level 2 after due + grace (category `escalation`, cannot be muted).
    - Recipients come from the owning module's `IQueueTaskEscalationPolicy`; the platform owns only the
      timing.
  - **Module owner review suggested:** this is new code in the Workflow module.
- **EMR nursing tasks (manual, by nurse or doctor).**
  - Created from the patient chart's new *Nursing tasks* tab. The type is picked from the bilingual
    `nursing-task-type` catalog (15 items); instructions are the only free text.
  - The patient must be admitted; the task is queued on the patient's ward (`emr:ward:{id}`).
  - Ward worklist page (*Nursing Tasks*): open tasks, escalated and overdue first; done in the last 12h.
    Actions: claim, hand back, assign (supervisor), complete with a note, cancel with a reason.
    Refreshes every minute.
  - Charge nurse: `Ward.ChargeNurseId`. A supervisor takes or hands over charge on the worklist.
  - Escalation policy:
    - Level 1 → the assignee, else the charge nurse, else the supervisors.
    - Level 2 → the charge nurse, else every holder of `emr:nursing-tasks:supervise`.
  - Grace per task type (*Nursing Task Escalation* settings page, default 30 min, max 24h).
  - ADT hooks:
    - Transfer moves open tasks to the new ward's queue.
    - Discharge or admission cancellation cancels them (`PATIENT-DISCHARGED`, whole series).
  - Permissions `emr:nursing-tasks:read|write|supervise` (seeded; **assign them to nursing roles at
    go-live**).
- Migration `NursingTasksOnSharedQueue` (additive).
- Verified:
  - Backend suites.
  - Frontend lint, test and build.
  - Screenshots of the worklist (en, ar, mobile), the chart tab and the settings page.

## 2026-10-09 — observation corrections and follow-up appointments

- **Vital signs and assessments are corrected, never edited (Decision 1, option b).**
  - The overwriting `PUT emr/vital-signs/{id}` and `PUT emr/assessments/{id}` are gone, with their commands
    (`UpdateReading`, `UpdateFindings`).
  - `PUT …/{id}/entered-in-error` withdraws a row with a coded reason (new `reason-entered-in-error`
    catalog, bilingual). `POST …/{id}/corrections` withdraws it and records the replacement in one save:
    same visit, same observation time, `CorrectsVitalSignsId` / `CorrectsAssessmentId` pointing back
    (unique, so a row is corrected once).
  - Withdrawn rows stay in the chart history, struck through with their reason, and are excluded from
    every consumer: latest vitals, early-warning trend, ICU board, growth charts, prescribing preflight
    weight, pharmacy patient-parameter and compounding weight/height, FHIR bulk export. A single FHIR
    Observation reports `entered-in-error` / `corrected`.
  - The correction validator keeps the HIS-225 typo bounds of the record validator (bounds tests now
    cover record + correction).
- **Follow-ups link a real appointment (Decision 3).**
  - `FollowUp.AppointmentId` (FK, one follow-up per appointment). Free-text `ScheduleFollowUp` removed;
    `AppointmentReference` stays read-only for old rows.
  - Booking from the follow-up (`BookAppointmentCommand.FollowUpId`, the booking page's
    `?followUpId=`) schedules it in the same save; `PUT emr/follow-ups/{id}/appointment` links an
    existing booked appointment of the same patient.
  - Appointment completed → follow-up completed; cancelled or no-show → follow-up back to Planned (in the
    appointment handlers' own save).
- Migration `ObservationCorrectionsAndFollowUpAppointments` (additive).
- Also fixed: the his-emr i18n guard failed on `'emr.ins.stage' + s` in the insurance claims page
  (from PR #135); now a template literal.

## Method

Each area was audited for **API capability the UI never reaches**: every frontend service method
was checked for a caller, and every backend mutation endpoint for a frontend caller. A gap is only
closed when the domain clearly intends the operation (the entity exposes it, the command exists,
the permission is seeded). Where the endpoint exists but the domain's own rules argue against
exposing it, it is recorded under *Decisions* instead of being wired up.

## Scorecard (2026-10-04)

| Area | Status | Notes |
|---|---|---|
| EMR · Patient appointments (chart tab) | VERIFIED | New chart tab over the existing `GET emr/appointments/patient/{id}` |
| EMR · Clinical orders: discontinue | VERIFIED | In-progress orders are discontinued (`PUT emr/orders/{id}/discontinue`), not cancelled |
| EMR · Patient merges: withdraw | VERIFIED | Requester can withdraw an open request (`PUT emr/patient-merges/{id}/withdraw`) |
| EMR · Anatomical findings: status | VERIFIED | Change clinical status; Resolved requires a resolution date (domain rule) |
| EMR · MAR: correct a recorded entry | VERIFIED | `POST emr/mar/{id}/corrections`; superseded entries leave the grid, stay visible as history |
| EMR · MAR: day navigation | VERIFIED (bug fix) | Next/previous day used UTC dates; in UTC+2/+3 "next day" never advanced |
| EMR · Order sets: edit draft details | VERIFIED | Draft header (name, Arabic name, specialty, indication, description) editable; published sets still change only by revision |
| EMR · Body map markers | VERIFIED | A finding recorded by clicking the map stores the clicked point as its annotation; markers can be removed |
| EMR · Handover history in the chart | VERIFIED | Nursing → Handovers: SBAR per shift, newest first, acknowledgement shown |
| All apps · "today" in local time | VERIFIED (bug fix) | 60 files used the UTC date as "today"; now one shared `localDateKey()` |
| EMR · Fluid balance totals | VERIFIED (bug fix) | Day and shift balance computed server-side for the whole day; day navigation fixed for UTC+2/+3 |
| EMR · Finding ↔ diagnosis link | VERIFIED | Suspected/confirmed diagnosis per anatomical finding, chosen from the patient's own diagnoses |
| EMR · Newborn → baby's chart link | VERIFIED | Each newborn on a recorded delivery links to (or opens) the baby's own chart |
| EMR · Vital signs / assessments correction | DONE (2026-10-09) | Decision 1 taken as (b): in-place `PUT` removed; entered-in-error (coded reason) + correction that supersedes, both rows kept |
| EMR · Follow-up ↔ appointment | DONE (2026-10-09) | Decision 3: follow-up links a real `Appointment`; booked from the follow-up; attended → completed, cancelled/no-show → planned again |
| AI assistant (general CRUD agent) | DECISION NEEDED | See *Decisions* |
| Pharmacy · product list / search 500 | FIXED | Every product picker failed (EF could not translate an OrderBy over the DTO) |
| Pharmacy · controlled-drug destruction chain | DONE (server-verified) | Collect → move to destruction store → destroy with a second witness, on Controlled Custody |
| Pharmacy · authorization withdraw / return | VERIFIED | Requester withdraws own undecided request; a reviewer (not the requester) returns a submitted one for information; reason required |
| Pharmacy · order handling (map medication, priority, location) | VERIFIED | Unmapped orders could never be verified; now mapped explicitly by a pharmacist |
| Pharmacy · label print logging | TESTED (no local data to browser-verify) | Every print recorded; reprints need a reason; server decides what is a reprint |
| Pharmacy · case supply open/issue | VERIFIED | Open, issue (lot-checked) and the counter is the signed-in user on the register |
| Pharmacy · therapeutic interchange | VERIFIED | Protocol editor and order-side evaluate/record |
| Pharmacy · substitution acknowledgement | VERIFIED | Ask / agree / decline wired; the asker can never answer; dispense gate now reachable |
| Pharmacy · order re-route | VERIFIED | From the order review; closed orders are never moved |
| Pharmacy · routing rule create/edit | VERIFIED | Rules writable from the UI; a rule whose target cannot hold its class is refused |
| Pharmacy · break-glass on the medication profile | VERIFIED | Patients with no pharmacy order were unopenable; now a coded + narrative reason opens a time-boxed, reviewed access |
| Pharmacy · LASA group retire | VERIFIED | Confirmed retire ends advisories from today; record kept and frozen |
| Pharmacy · formulary decision amend | VERIFIED | Review date, minute reference and rationale corrected in place; status/dates stay versioned |
| Pharmacy · shortage edit | VERIFIED | Severity, reason, expected resolution, source and guidance editable on the board |
| Pharmacy · LASA groups create/edit | VERIFIED | Create and edit from the governance screen; revising an approved group returns it to draft (was keeping the old signature) |
| Pharmacy · other unwired mutations | IN PROGRESS | See *Backlog* |
| Workflow · reassign a task | VERIFIED | Task detail: pick a colleague + mandatory reason; audited (`TaskReassigned`) and the new assignee is notified |
| Workflow · notification templates | VERIFIED | `/workflow/templates`: create, versioned drafts, publish, roll back; warns on undeclared placeholders |
| Workflow · start an instance by hand | DECISION | See *Decisions* #5 |
| Lab module | NOT STARTED | Placeholder shell; no backend — a product build, not a completion task |

## 2026-10-06 (thirty-sixth pass) — Billing and Laboratory render in Arabic

Billing had no i18n catalog: every one of its ~60 screens was hard-coded English. It now ships
`his-billing/public/i18n/{en,ar}.json` (2,678 keys) and every screen, dialog, toast, confirm,
dropdown label and status/enum value goes through ngx-translate; the module nav, its tab bar and the
menu search follow the language switch. Accounting terminology is standard MSA (قيد يومية، ترحيل،
مدين/دائن، ذمم مدينة/دائنة، ميزان المراجعة، تسوية بنكية ...). Values sent to the API are unchanged;
only labels are translated. Laboratory (still a placeholder shell) got its catalog and translated page.
Both apps carry the catalog-parity and template-key guard specs.

Deliberately left as-is: API data (customer/account names, currency names, scope and event
descriptions), server error details, codes and example placeholders, CSV/export headers, and the
"Reversal of N" description the client sends with a reversing entry (stored data).

Fixed on the way: the data-scopes page asked `/app-users` for 500 rows (API max 200), so its user
picker was always empty.

Verified: lint/test/build for both apps; headless Chromium crawl of all 59 billing routes in Arabic
and English — no raw keys, no horizontal overflow, no failed requests.

Remaining English in billing: alert and notification titles/bodies are built server-side in English
(`BillingAlertsBuilder`, `NotificationTemplates`) — the same message-key treatment the EMR timeline got
would fix them. The shell header shows the module code (`BILLING`) in Latin for every app.

## 2026-10-06 (thirty-fifth pass) — migration squash to Baseline7 (link 7)

PR #130 took the Migrations folder to 689,025 lines (budget 600,000, squash trigger 500,000), which
turned `MigrationsFolder_StaysUnderTheLineBudget` and `MigrationsFolder_IsNotYetDueForARoutineSquash`
red on `main`. Routine squash per `docs/backend/Shared/migrations.md`: Baseline6 and the nine migrations
after it fold into `20261006074411_Baseline7` (162,237 lines across 4 files). Link artefacts:
`deploy/baseline-6-migration-ids.txt`, `deploy/migrate-baseline-6-idempotent.sql` (generated before the
deletion), `deploy/adopt-baseline-7.sql`; `deploy.yml` uploads and runs them. The six `pg_trgm` indexes
were carried again; none of the nine retired migrations carries raw SQL. `MigrationBaselineTests`
gained link 7 in every chain test.

## 2026-10-05 (thirty-fourth pass) — work completed

- **Server-written text has message keys.** The timeline, the access log and notification titles were
  English in Arabic mode because the server wrote them in English.
  - **Timeline.**
    - **Storage.** `ClinicalTimelineEvent` gains `SummaryKey` and `SummaryParams`, in migration
      `TimelineSummaryKeys`, built through a `TimelineSummary` value. The English `Summary` is
      unchanged and is still what audit and search read.
    - **Writers.** All 55 writers set a key; there are 63 keys, because conditional sentences get
      one key per variant.
    - **Parameters** are typed. `enum` values go through the #129 vocabulary; `text` values (names,
      free text, numbers, dates) are shown as written.
    - **Client.** It renders `emr.timeline.<key>` and falls back to the stored English.
    - **Verified in Chromium.** Adding a problem rendered "تم تحديد مشكلة: …". Resolving it rendered
      "تغيرت حالة المشكلة: نشط ← زال". Entries written before keys existed stay English, as designed.
  - **Access log.** This was not server text: a hard-coded English map in the tab. Event labels, the
    result (Success/Refused) and "Unknown" are now translated.
  - **Notifications.**
    - **Storage.** `WorkflowNotification` gains `TitleKey`, `BodyKey` and `MessageParams`, in
      migration `NotificationMessageKeys`.
    - **What sets keys.** `WorkflowNotifier` takes keys as an optional trailing argument. Keys are
      set for assignment ("Approval required" / "New task assigned"), SLA reminder, escalation,
      overdue, reassignment, the workflow outcome title and body, and all 12 alert titles.
    - **What stays English.** Bodies that are a definition-authored task title or payload-built
      alert facts.
    - **Rendering.** A shared `notificationText()` in his-shared renders `notifications.messages.<key>`
      in both the bell and the workflow notifications page. Fixed words such as the outcome go
      through `notifications.values.*`.
    - **Catalogs** were added to EMR, Pharmacy, Inventory, Workflow and HR. EMR also gets the bell's
      own labels, which were missing, so the bell header was English.
    - **Verified.** The HR leave integration test asserts the stored keys and the outcome parameter.
      In Chromium, a keyed notification rendered "مطلوب موافقة" in the bell and an unkeyed one kept
      its English.
  - **Tests.** Workflow, notification, alert, timeline, architecture and coverage suites: 318/318.
    EMR timeline suites: 510/510. Frontend: his-shared, EMR, workflow, pharmacy, inventory and HR all
    pass lint, test and build.
- **Process note.** During this pass `ef migrations remove` was run against a stale build. It removed
  the wrong migration, the committed `TimelineSummaryKeys`. That was restored from git, and migrations
  are now only added after a confirmed-good build.
- **Known gaps.**
  - A transfer with no department or location writes the English word "unspecified" as a parameter.
  - Billing, Lab and the Shell have no translation catalogs at all, so their bell stays English.

## 2026-10-05 (thirty-third pass) — work completed

- **EMR enum values render in Arabic.** Statuses, types, severities, routes and outcomes had been
  showing raw English in Arabic mode, for example "Inpatient", "Draft", "Booked", "Late", "Mild",
  "Withdrawn" and "NotGiven".
  - **One vocabulary, `emr.enum.<Value>`, with 386 values.**
    - It is built from the backend's EMR/shared enums and the EMR's own option constants.
    - It is keyed by the raw API value, so the same word reads the same in every enum.
    - Labels are bilingual, short and badge-sized, in clinical MSA.
  - **One lookup, `enumLabel()`.** The status badge uses it, which covers 77 usages. Where nothing
    matches, the badge keeps today's humanised English and the `emrEnum` pipe returns the raw
    value, so free text such as a reference citation is never re-spaced.
  - **Raw interpolations:** 71 in 32 components now go through `emrEnum`. Decision-support and
    growth-reference "source" are excluded because they are free-text citations.
  - **Dropdowns:** 54 dropdowns whose options are enum strings now render their items and the
    selected value through the pipe, while the values sent to the API are unchanged. The
    admin-authored `field.options` dropdown is excluded.
  - **Clinical-safety wording.**
    - One flat key per value only has to be right in the EMR's contexts.
    - "Expired" is used by clinical-alert status, so it reads منتهي الصلاحية and never "deceased".
      Encounter dispositions have their own `dischargeDisposition*` keys.
    - "Retired" is for order sets and formularies, so it reads متوقف العمل به, not "retired
      employee".
    - "Left" is laterality. The clinic queue's "Left" status has its own `queueStatus` keys.
  - **Guards: `enum-label.spec.ts`.** It covers the fallbacks, and requires every value of every
    exported `*_OPTIONS` list to have a label, so a new enum member cannot quietly show English.
  - **Verified** by an Arabic crawl of all 35 routes and 42 chart tabs: no raw keys, no errors, no
    overflow.
    - The enum words that were reported earlier are gone.
    - What remains in English is data: patient, drug and ward names, reference titles,
      server-generated timeline and audit text, and the CSV format hint's literal `Male`/`Female`.
      FHIR resource names also remain, by design.

## 2026-10-05 (thirty-second pass) — work completed

- **Anaesthesia drug events are coded.** Medication, dose unit and route are policy §12/§16
  master data.
  - **Before.** The backend already accepted `MedicationDefinitionId`, but the form always sent
    `null`. Dose and route were free text.
  - **Model.** `AnaesthesiaEvent` gains `DoseValue` + `DoseUnitItemId` ("dose-unit" catalog) and
    `RouteItemId` ("route" catalog). The text columns keep the snapshot ("150 mg",
    "Intravenous").
  - **Migration.** `AnaesthesiaEventCodedDoseAndRoute`, additive.
  - **Handler.** It refuses an item from the wrong catalog.
  - **Controller.** It maps its own `LogAnaesthesiaEventRequest`, so the new fields are forwarded
    there too. This is the trap that hid the blood-loss bug in the thirtieth pass.
  - **Form.**
    - For "Medication given", a medication lookup that fills an empty description.
    - A numeric dose with a unit lookup, and a route lookup.
    - Free text only as the not-in-catalog fallback.
    - Log is disabled while the dose has a value but no unit.
  - **Tests.** `AnaesthesiaEventCodedFieldsTests`. The anaesthesia, surgery and case-supply
    suites pass 61/61.
  - **Verified end to end in Chromium.**
    - Steps: started the assessment, began anaesthesia, logged a coded drug.
    - The POST carried all three ids.
    - The stored row read `Paracetamol 1 g IV | 1 mg | Intravenous` with ids.
    - The test record was removed and the case restored.
- **Not built: anaesthesia fasting status is free text.**
  - Coding it properly means structured times, such as last solids and last clear fluids. Those
    feed the decision "is this patient safe to anaesthetise", so the model is a product decision.
  - Recorded under Decisions.

## 2026-10-05 (thirty-first pass) — work completed

- **Note template specialty and department are coded** (structured-data policy §1 lists both).
  Before, both were free text.
  - **Model.** `ClinicalNoteTemplate` gains `SpecialtyItemId` (the "specialty" catalog) and
    `DepartmentItemId` (the "department" catalog). The text columns keep the readable snapshot.
  - **Migration.** `NoteTemplateCodedSpecialtyDepartment` adds two nullable foreign keys.
  - **Handler.** It refuses an item from the wrong catalog.
  - **Form.** Both fields are catalog lookups.
  - **Tests.** `CreateClinicalNoteTemplateCodedFieldsTests`.
  - **Verified end to end in Chromium.** The POST carried both ids. The stored row held both ids
    with "Cardiology" and "Emergency". The list showed the template. The test template was removed.

## 2026-10-05 (thirtieth pass) — work completed

- **Opening a surgery case crashed the whole patient chart.** This was reproduced on any case in
  theatre with no anaesthetic record yet.
  - **Cause.** `GET emr/surgery/{id}/anaesthesia` answers "no record" with `Success(null)`, which
    is an empty 200, but the client treated "none" as an HTTP error. `next` received `null` and
    read `record.anaesthesiaType`. The error page replaced the chart.
  - **Fix.** The service is typed `AnaesthesiaRecord | null` and the load handles null. The case
    now opens to its intra-operative form.
- **Surgery estimated blood loss is a number in mL** (structured-data policy). Before, it was a
  free-text field.
  - **Model.** `SurgeryCase.EstimatedBloodLossMl` is a nullable int, validated to 0–50,000. This
    follows the delivery record's existing `EstimatedBloodLossMl`.
  - **Snapshot.** `EstimatedBloodLoss` keeps a readable snapshot ("350 mL") and the text of
    older records.
  - **Migration** `SurgeryEstimatedBloodLossMl` adds one nullable column.
  - **Form.** The field is now a numeric input in mL.
  - **Tests.** Domain and validator tests are in `SurgeryCaseWorkflowTests`.
  - **Found by the E2E, not the unit tests.** The controller maps its own
    `RecordIntraOperativeRequest`, which dropped the new field. It is now forwarded.
- **Surgical cases list:** the Scheduled column printed the raw UTC ISO string
  (`2026-10-05T08:57`). It now uses the same `date: 'short'` local time as the other dates on the
  tab.
- **Verified end to end** in Chromium.
  - The local test case was put in theatre in the dev database.
  - The case opened without crashing.
  - The PUT carried `estimatedBloodLossMl: 350`, and the stored row read `350 | 350 mL`.
  - The case was restored to Booked afterwards.

## 2026-10-05 (twenty-ninth pass) — work completed

- **EMR is now fully bilingual in its own UI text.**
  - **Before:** 1,671 keys existed, but about 260 user-visible strings in 65 components were hard-coded
    English. This included the patient-chart header and action buttons, MAR, triage, vitals, the ED
    and ICU boards, the wristband identity check, handover, decision support and the patient form.
  - **Added:** 734 keys under `emr.s.*`, merged with a collision check. Existing keys were reused
    where the English matched.
  - **Kept as parameters:** dynamic values, including the patient name in the wristband
    patient-safety text.
  - **Added guards** to EMR, copied from Pharmacy: `i18n-catalog-parity.spec.ts` and
    `i18n-template-keys.spec.ts`.
  - **Crawler fix.** The audit had been switching language with a forced click that never applied.
    Arabic is now seeded through `gl-language` and confirmed by `dir=rtl`. The earlier "Arabic"
    crawl in the twenty-eighth pass was English, so this pass is the real verification.
  - **Verified** on all 35 routes and all 42 chart tabs, in AR at 1366px and 390px: no raw keys, no
    errors, no overflow. Remaining English is server or catalog data, plus raw enum values; see
    backlog.
- **Immunization dose and site are coded** (structured-data policy §1: "Dosage unit",
  "Anatomical site"). Both were free text.
  - **Model:** `Immunization` gains `DoseValue` + `DoseUnitItemId` ("dose-unit" catalog) and
    `SiteItemId` ("anatomical-site" catalog). Migration `ImmunizationCodedDoseAndSite` is additive
    and nullable. `Dose` and `Site` keep the readable snapshot ("0.5 mL", "Arm"), the same pattern
    as the route.
  - **Handler:** refuses an item from the wrong catalog.
  - **Validator:** requires the dose value and unit together.
  - **Form:** numeric dose plus a unit lookup, and a site lookup. Free text appears only when the
    catalog has no fit.
  - **Tests:** `RecordImmunizationCodedFieldsTests`.
  - **Verified end to end** in Chromium: the POST carries the ids, the stored row has both ids and
    the snapshot, and the chart row reads "0.5 mL · Arm". The test row was removed afterwards.

## 2026-10-05 (twenty-eighth pass) — work completed

Focus moved to EMR (`/emr`).

- **Workflow #118–#123:** all deployed, and post-deploy CI is green on main. The last run was
  run 395 on `3577346d`.
- **EMR audit.** Headless Chromium crawled all 35 EMR routes and all 42 patient-chart tabs. EN and
  AR were each checked at 1366px and 390px.
  - No HTTP errors, no runtime errors, no raw translation keys.
  - The only failure was layout.
- **Five chart tabs scrolled sideways on a phone:** timeline, anatomical map, clinical notes,
  intake/output and MAR.
  - **Section actions.** `gl-section__actions` never shrank, so the filter and day-control rows
    in the section header pushed the page to 411–585px wide. The header now wraps, and the actions
    are capped at the section width so their own rows wrap.
  - **Anatomical map.** The single-column phone grid used `1fr`, whose minimum is the
    structure picker's longest option label, about 705px. It is now `minmax(0, 1fr)` with a fluid
    select.
  - Re-crawled: all five fit at 390px, and 1366px is unchanged.

## 2026-10-05 (twenty-seventh pass) — work completed

- **Workflow notifications can be opened from the notification bell.** The shell bell, shared by
  every module, navigates only by `deepLink`. No workflow notification ever carried one, so
  "Approval required", "Task overdue" and "Workflow approved" showed in the bell but did nothing
  when clicked.
  - **Task notifications** (assigned, SLA reminder, escalation) now default to
    `/workflow/tasks/{id}`, where the recipient acts. This is set once, in `WorkflowNotifier`.
  - **Instance notifications** link to the source record through the new `WorkflowSourceLinks`.
    This covers the outcome sent to the initiator and notification steps, for example
    `/hr/leave-requests/{id}`. `WorkflowSourceLinks` mirrors the frontend `source-link.ts`.
  - A type with no page gets no link; nothing is guessed.
  - Explicit links are kept.
- **Tests:**
  - HR leave integration test, end to end through the real engine: the manager's assignment
    notification opens the task, and the employee's outcome notification opens their leave request.
  - Notifier: an explicit link is kept, and a non-task notice with no link stays unlinked.
  - Mapping theory test.
  - Workflow, notification and alert suites: 244 tests, all green.
  - Architecture and coverage tests pass.

## 2026-10-05 (twenty-sixth pass) — work completed

- **Workflow source is readable and links to the record.** The instance and task detail pages
  showed the raw `module/EntityType/guid`. A shared `his-workflow-source` component now shows
  "Inventory · Inventory adjustment #3171a53e", with the full id on hover, and a link into the
  owning module.
  - **Route inventory.** Each of the 19 integration handlers was checked for the `SourceModule`
    and `SourceEntityType` it writes, against each module app's `baseHref` and routes.
  - **"Open record" (14 types):** the module has a per-record page that needs only the id.
    - HR: leave, attendance adjustment, compensation, expense claim, payroll run, privilege
      request, recruitment requisition.
    - Inventory: adjustment, disposal, purchase order, purchase requisition, department
      requisition, stock transfer.
  - **"Open list" (4 types):** the module has no per-record route.
    - Billing: quotation, sales order, sales-control approval.
    - Pharmacy: authorization request.
  - **No link (1 type):** credit-limit approval has no page at all, so none is guessed.
  - Entity-type names are bilingual under `sourceTypes.*`. The mapping is unit-tested.
- **Verified** in headless Chromium on every local instance, in en and ar, at 1366px and 390px.
  Pharmacy authorization showed "Open list" → `/pharmacy/authorizations`. Inventory adjustment
  showed "Open record" → `/inventory/adjustments/<id>`. No overflow.
- **Found, not built:**
  - Billing quotation, sales order and approvals, and pharmacy authorizations have no
    per-record page. Adding them is module work.
  - No integration handler sets the context `deepLink` the engine passes to tasks and
    notifications. The same mapping could feed it server-side, but that is a backend change
    across 19 handlers.

## 2026-10-05 (twenty-fifth pass) — work completed

- **The steps builder can use notification templates.** Before this, any `templateCode` in a graph
  made the builder give up and fall back to raw JSON, so templates could only be referenced by
  hand-editing JSON.
  - A Notification step now has a **Content** select: "Write the message here", or a template.
  - It offers only codes that have a published in-app **English** version. English is the
    engine's fallback locale, so a chosen code always renders.
  - A code already in a loaded graph stays selectable even if the user cannot list templates.
  - The output writes `templateCode` with no inline title or body, because the two are mutually
    exclusive in `WorkflowGraphValidator`.
  - A `templateCode` on any other step type still falls back to JSON.
- **Spec:** `steps-builder.component.spec.ts` covers the load and build round-trip, the mutual
  exclusivity, the refusal on other step types, and degrading gracefully when listing templates
  is refused.
- **Verified** in headless Chromium:
  - A new definition was created with a Notification step whose content is template
    `E2E_LEAVE_*`. The title and message inputs hide when a template is chosen.
  - The detail page reopened it in the builder, not in JSON mode.
  - Server validation reported "valid and publishable".
  - The stored `StepsJson` carries `templateCode`.

## 2026-10-05 (twenty-fourth pass) — work completed

- **Notification templates UI** (`/workflow/templates`). The full backend existed with no frontend:
  list, get, create, save draft and publish under `workflow:templates:manage`.
  - **List page:** code, channel, language, published version and latest version with its status.
    A create panel takes the code, a channel select (In-app / Email, the backend enum), a language
    select (en / ar, the engine's locales), the subject, the body and the allowed variables.
  - **Detail page:**
    - The editor saves into the open draft, or into the next version once the latest is published.
    - Publish stays disabled while there are unsaved edits.
    - A versions table offers "Load into editor" to roll back by republishing.
    - The editor warns, as you type, about placeholders that are not declared. The engine
      substitutes only declared variables and sends any other `{{name}}` literally. The page uses
      the engine's own `\w+` pattern for this.
  - **Nav:** the entry appears only for holders of the permission.
  - **Strings:** bilingual catalogs.
  - **Tests:** a spec covers the placeholder and CSV helpers.
- **Verified** in headless Chromium at 1366px and 390px:
  - Create.
  - The undeclared-variable warning appears, then clears once the variable is declared.
  - Publish is disabled while edits are unsaved.
  - Save, then publish v1. The editor then offers v2.
  - Publish v2. v1 shows as Deprecated.
  - The list row is correct in English and in Arabic.
  - No overflow and no HTTP errors.

## 2026-10-05 (twenty-third pass) — work completed

- **Delegation form now follows the structured-data policy.** Two fields were free text:
  - **Module scope** ("e.g. hr") is now a select over the workflow source modules (hr, inventory,
    pharmacy, billing, emr, lab). It has bilingual labels and can be cleared, which means every
    module. It stores the code.
  - **Window dates** were typed as "YYYY-MM-DD". They are now date-time pickers. The end picker is
    bounded by the start, and the client rejects an end that is not after the start. The table
    shows times.
- **Empty table rows in every workflow table** collapsed to the first column. The shared
  `empty-state` mixin sets `display: flex`, and on a `<td>` that ignores `colspan`. `wf-empty` now
  keeps table cells as `table-cell`.
- **Verified in headless Chromium.** A delegation was created through the UI: delegate, both
  pickers, module "Pharmacy". The POST carried `sourceModule: "pharmacy"` and ISO datetimes. The
  row showed "Pharmacy" and "Scheduled", and was then revoked. This was checked at 1366px and
  390px, with no overflow and no errors. An Arabic crawl at 390px was clean.

## 2026-10-05 (twenty-second pass) — work completed

Focus moved to the Workflow app (`/workflow`).

- **Workflow app is now bilingual.** Every page was English-only; the Arabic toggle flipped the
  layout to RTL and left every string in English, and `/workflow/i18n/en.json` was a 404.
  - The nav, inbox, task detail, notifications, instances list and detail, delegations,
    definitions list and detail, and the steps builder now all use translation keys. There are
    about 240 keys, under `public/i18n/{en,ar}.json`.
  - Enumerations render through `enums.*` in place of the raw codes: task, instance and decision
    statuses, priority, step type, notification category, and source module. Dropdown options are
    `computed()` from `currentLang()`, so they relabel on a language switch while the filters keep
    the raw values.
  - The instance timeline labels its 20 event types from the server's `WorkflowAuditEventTypes`.
  - The revoke-delegation confirm dialog passes its own button labels; the shared dialog falls back
    to English "Confirm"/"Cancel".
  - Server data stays as sent: names, titles, reasons and comments.
- **Guards added**, copied from Pharmacy: `i18n-catalog-parity.spec.ts`, which requires every key
  in both languages with no English left in `ar.json`, and `i18n-template-keys.spec.ts`, which
  requires every literal key used by a template to exist.
- **Instance detail overflowed horizontally at 390px.** Two causes: the long source path and the
  tasks table. The metadata grid now uses `minmax(min(16rem, 100%), 1fr)` with
  `overflow-wrap: anywhere`, and the tasks table scrolls inside its section.
- **Verified** in headless Chromium:
  - Every route plus instance and definition detail, in en and ar at 1366px and 390px.
  - No raw keys, `dir` flips, no horizontal overflow, and no HTTP errors except the brand logo.
- **Already in place:** the failure reason on a failed instance is shown under "Reason"; no
  change was needed.

## 2026-10-05 (twenty-first pass) — work completed

- **CI:** dispatch run 376 on main @ 8cf58ae6 -- **the first whole Application suite ever to
  complete in CI** -- green: the whole suite took 53 minutes, the backend job 81 of its 120.
  #116 merged (case supply).
- **Label prints were never recorded (incomplete flow, audit gap).** The dispense labels page
  printed with `window.print()` and nothing else: `recordPrint` and the print history had no
  caller, so no print and no reprint was on record, and a controlled or high-alert reprint never
  gave the coded reason the server requires. *Print* now reads the dispense's print history; lines
  printed before make the run a reprint and open a dialog for the coded reason (`reason-label-reprint`,
  required when any reprinted label is controlled or high-alert) and a comment; every label is
  recorded before the browser prints, and nothing prints if recording fails.
- **A reprint could call itself a first print.** `RecordLabelPrintCommand` took `IsReprint` from
  the caller, so a second print of a controlled label sent as a first print skipped its reason.
  The handler now treats any second print of the same dispense line as a reprint, and a reprint
  reason must come from the reprint catalog (`Label.InvalidReprintReason`); the controlled-label
  test asserts the disguised reprint is refused.
- Verified by tests only: backend label tests 21/21 (with the validator-coverage guard); frontend
  252 incl. new specs for record-before-print, print-nothing-on-failure and the reprint dialog.
  **Not browser-verified**: the local stack has no dispense or label template, and creating one
  needs stock received through inventory -- the same gap noted for controlled destruction.

## 2026-10-05 (twentieth pass) — work completed

- **Deploys/CI:** #114 (deploy 255) and #115 (deploy 256) green; post-deploy CI 375 green. The
  first whole-suite dispatch with the 120-minute budget was started on main at ~07:48Z.
- **The controlled-drug register named the wrong person as having counted a case (data
  integrity).** The theatre count-back sent the user who *opened* the case supply as "counted by",
  and the register entry written at close takes `PerformedByUserId` from it -- so the legal record
  named whoever opened the record, not who counted. It also let a counter who had not opened it
  pick themselves as witness, because the "witness is not the counter" check compared against the
  opener. The page now sends the signed-in user as the counter, never offers them as witness, and
  will not reconcile with them as one.
- **Case supply could not be started or issued to (incomplete flow).** `open` and `issue` had no
  callers, so a case could only be counted back if something else had created its record. A case
  with no record now offers *Open* (supplying store, notes); an open record offers *Issue to this
  case* (product search, quantity, the store's lots with the FEFO one preselected).
- **A lot of another product could be issued to a case line.** `IssueToCaseCommand` read the lot's
  number but never checked the lot was of the product's stock item, so a count -- and for a
  controlled line the register entry -- could land on the wrong batch. Refused now
  (`CaseSupply.LotNotOfProduct`), test `ALotOfAnotherProduct_IsRefused_AndOneOfThisProductIsCarried`.
- Verified in Chromium: booked a case → *Open* → issued 2 of a product → line on the record and in
  the UI; unit tests for open, issue (FEFO lot) and the counter/witness rule. Backend case-supply
  tests 8/8.

## 2026-10-05 (nineteenth pass) — work completed

- **The whole Application suite has never completed in CI.** The manual whole-suite step starts
  ~29 minutes into the backend job, which has `timeout-minutes: 60`; the suite alone takes ~48
  minutes, so dispatch run 369 was cancelled at the job limit (not by a failure). Run locally on
  this branch instead: **4,346 of 4,351 passed**; the five failures were pre-existing guards nobody
  could see, all fixed here and re-run green (99 targeted tests, plus API 116 and Domain 2,060):
  - `PharmacyDeviceEndpointTests`: on Linux `/commands` parsed as an absolute `file://` URI and
    was refused with the wrong reason; a URL now needs `://` before it is parsed.
  - `CommandValidatorCoverageTests` (2): `AmendFormularyEntryCommand` left the known-gap list
    (its validator came in #111); `SetCompanyReportingCurrencyCommand` got its missing validator.
  - `FacilityScopeCoverageTests`: the two billing unposted-inventory queries now declare their
    scoping as NOT SETTLED (HIS-150) -- deciding scoped vs cross-facility for finance is a product
    call, recorded under *Decisions*.
  - `PharmacyPlanCoverageTests`: the pharmacy plan's phase table accounts for HIS-232.
  The CI time budget is fixed in the next change: a manual whole-suite run gives the backend job
  120 minutes instead of 60 (ordinary runs keep 60).
- **Therapeutic interchange had no frontend at all.** Protocols, evaluation, apply and the
  per-order record were all API-only. Alternatives now offer a *Protocol* editor on interchange
  rows (`pharmacy:substitution:govern`): conversion factor, dose pairs with coded units, age/route
  conditions, saved wholesale, warning when neither factor nor pairs exist. The order review,
  on choosing an interchange, shows the dose it becomes (with units -- the evaluation now carries
  unit names), a forbidding rule, unmet conditions, and records it, requiring a written reason
  outside protocol; recorded interchanges are listed on the order. Verified in Chromium: protocol
  saved (factor 2, minimum age), order showed "no mapped dose" honestly (the order has no
  structured dose), the unmet condition, *Record* disabled until a reason, then recorded and listed
  as "Outside protocol"; no errors.
- Noted, not changed: applying an interchange that needs agreement raises the acknowledgement
  without the prescriber clarification that *Ask the prescriber* creates, so it reaches the
  substitution page but not the prescriber's task list.

## 2026-10-05 (eighteenth pass) — work completed

- **CI:** post-deploy CI 367 on bf9521df fully green (frontend, build, Domain, API, Inventory,
  standing guards, migration drift). A whole-suite dispatch was started on main at ~05:00Z.
- **Substitutions needing the prescriber's agreement could never be dispensed (broken flow).** The
  server's dispense gate (HIS-097) stopped accepting a typed "approver" and looks for a
  `SubstitutionAcknowledgement` the prescriber answered -- but the order review still offered only
  the typed approver, and nothing in the UI could raise or answer an acknowledgement (`request` and
  `decide` had no callers). So any substitution that required agreement was refused at dispense,
  every time. The dispense form now shows, for the chosen alternative, whether the prescriber has
  agreed, is still to answer, or declined (with their reason), and offers *Ask the prescriber*
  (`pharmacy:substitution:request`; the question also lands on the prescriber's clarification
  list). The substitution page's waiting list gains *Agree* / *Decline* (decline needs a reason) for
  `pharmacy:substitution:acknowledge`.
- **The pharmacist who asked could answer their own request (separation of duties).** Nothing
  stopped one account holding both permissions from agreeing with itself, and the dispense gate
  trusts that row. `DecideSubstitutionAcknowledgementCommand` now refuses it
  (`Substitution.SelfAcknowledgement`); the pipeline test asserts it. The list DTO carries
  `RequestedByUserId` so the UI shows "you asked -- the prescriber answers" instead of buttons.
- Verified in Chromium end to end: verified order → substitute → alternative needing agreement →
  asked (waiting) → asking admin offered no answer → a second user agreed → the order shows
  "the prescriber agreed"; no errors. Unit tests for both pages; backend 30 tests in the area pass.

## 2026-10-05 (seventeenth pass) — work completed

- **Deploys/CI:** #113 deployed green (deploy 254). Post-deploy CI 367 on bf9521df: frontend,
  build, Domain, API and Inventory tests green (standing guards still running when written).
- **Order re-route (incomplete flow).** After routing rules change, or after a manual assignment,
  an order could not be sent through the rules again from the UI (`reroute` had no caller). The
  order review's *Order handling* section now has *Re-route by the rules* beside the location, and
  shows the engine's reason (which rule, or why none matched). Server: re-routing a closed order
  (dispensed, cancelled, rejected, discontinued, superseded) is refused (`PharmacyOrder.Closed`)
  -- where it was handled is history -- test
  `ReroutingSendsALiveOrderThroughTheRules_ButNeverMovesAClosedOne`; the button is not offered on a
  closed order. Verified in Chromium on a received order: re-routed by rule 10, reason shown, no
  errors.

## 2026-10-05 (sixteenth pass) — work completed

- **Deploys:** #111 (deploy 252) and #112 (deploy 253) deployed green; post-deploy CI on 66faabaf
  running at the time of writing, a whole-suite dispatch follows it.
- **Routing rules could not be written (incomplete CRUD).** The routing page listed rules and could
  deactivate them, but nothing created or edited one (`saveRule` had no caller) -- so a site with no
  rules had every order waiting for manual assignment, and no way out from the UI. Added *New rule*
  / *Edit*: order, name, the four conditions (encounter, priority, medicine class, ward -- each
  "Any" when empty), target, "only while open", notes. Deactivate now asks first. The encounter,
  priority and class labels were hard-coded English; they now come from the catalogs (en/ar), and
  all six encounter kinds are offered (two were missing).
- **A rule could be saved that would never route anything (data integrity).** The engine skips a
  rule whose target is not authorised for the class (correct, since a location's flags can change),
  but saving one was accepted silently. `SaveRoutingRuleCommand` now refuses it
  (`RoutingRule.TargetCannotHoldClass`), test `SavingARuleForAClassItsTargetCannotHold_IsRefused`;
  the editor only offers targets authorised for the chosen class and clears a target that stops
  qualifying.
- **Test an order** now takes a medicine (shared picker) and a ward, so class- and ward-based rules
  can actually be tried. Verified in Chromium: for *Controlled* only the CD-authorised location was
  offered; rule created and renamed from the UI; the API refused a dead rule with 400; a test with
  Morphine was routed by the new rule; no console or HTTP errors.

## 2026-10-05 (fifteenth pass) — work completed

- **Deploys/CI:** #111 merged (9e4a9d52). The whole-suite dispatch on b5848bb1 (run 359) had passed
  build, Domain, API, Inventory, standing guards and migration drift, and was still in the
  whole-suite step after 26 minutes when #111 landed and cancelled it; a fresh whole-suite dispatch
  is run on main after the post-deploy CI.
- **A patient with no pharmacy order could not be opened at all (broken flow).** The medication
  profile is gated by break-glass (spec §47): the server answers `403 Pharmacy.BreakGlassRequired`
  until the pharmacist records why. Nothing in the UI opened a break-glass access
  (`openBreakGlass` had no caller), so the page showed its generic "could not load" with a Retry
  that could never succeed. The profile now recognises that answer and shows a break-glass form:
  coded reason from the existing `reason-break-glass` master list (added to the pharmacy lookup
  allow-list) plus the pharmacist's own words (domain-required narrative, min 10 chars); on success
  the profile loads. Server: a coded reason must now belong to the break-glass catalog
  (`BreakGlass.InvalidReason`), test `ACodedReason_HasToBeABreakGlassReason`. Unit tests for the
  page branch and the form. Verified in Chromium on a new patient: form instead of the error, button
  disabled until a reason, profile opened, access on the review list with words and coded reason.

## 2026-10-05 (fourteenth pass) — work completed

- **LASA group retire.** `LasaGroup.Deactivate` existed but no command or endpoint reached it, so a
  look-alike group that was no longer wanted could only be left in force. New
  `RetireLasaGroupCommand` (`POST /pharmacy/high-alert/lasa-groups/{id}/retire`,
  `pharmacy:high-alert:govern`, audited): ends the group today, its advisories and tall-man
  spellings leave every screen, the record stays, and a retired group cannot be revised or retired
  again. *Retire* on the governance screen behind a confirmation that says exactly that. Test
  `RetiringAGroup_StopsItsAdvisories_KeepsTheRecord_AndFreezesIt` (LASA suite 12/12). Verified in
  Chromium: confirmation shown, API reported inactive with today's end date, card shows *Retired*
  and no edit/approve actions; no errors.
- **Overlays rendered in Times New Roman (all apps but inventory).** The app font was applied only
  inside the shell layout and per-component; `<body>` itself had the browser default, so everything
  PrimeNG appends to `<body>` -- every `ConfirmDialogService` confirmation, toasts, body-appended
  dropdowns -- fell back to serif in EMR, pharmacy, workflow, billing, HR and lab. One rule in the
  shared `tokens.scss` (`body { font-family: var(--gl-font-family) }`) fixes it everywhere; verified
  in Chromium (body and dialog now resolve to Raleway), all 9 apps build. Also switched the LASA
  Arabic-name input from a hard-coded `dir="rtl"` to the shared `.gl-rtl-field` class.

## 2026-10-05 (thirteenth pass) — work completed

- **Deploys:** #109 (deploy run 250) and #110 (deploy run 251) deployed green. CI on #110's merge
  (run 358) was green but skipped the backend job (frontend-only diff), and #109's own run was
  cancelled by the concurrency group, so a full CI run was dispatched on main (run 359) to cover
  #109's domain change.
- **Formulary decision details could not be corrected.** `AmendFormularyEntryCommand` (review date,
  minute reference, rationale) had no caller, and no validator either -- an overlong reference or
  rationale would have reached the database column instead of a 400. Added the validator (same
  limits as recording a decision) with a test, and a *Correct decision details* action per row for
  holders of `pharmacy:formulary:govern`. The dialog states that status, approval and dates change
  only by recording a new decision, so the version history keeps both. Verified in Chromium: review
  date, reference and rationale saved; status, version and effective date unchanged; no errors.

## 2026-10-05 (twelfth pass) — work completed

- **Deploys:** #108 deployed green (deploy run 249; CI run 354 on its merge commit green).
- **Revising an approved look-alike group kept its signature (patient-safety bug).** `SaveLasaGroupCommand`
  with an id rewrote the members and their tall-man spellings but left `ApprovedByUserId` in place, so
  a spelling nobody had approved went straight to every picker and label under the old approval --
  the exact failure the approval gate exists to prevent. It also silently dropped any change to the
  name, validity dates or notes, and never updated a member's display order. Fix in the domain:
  `LasaGroup.Revise` rewrites the header and withdraws the approval (a revised group is a new
  decision); the code and facility are the group's identity and a changed code is refused
  (`LasaGroup.CodeIsFixed`). Regression test
  `RevisingAnApprovedGroup_ReturnsItToDraft_SoANewSpellingNeverRidesAnOldSignature` (LASA suite 11/11).
- **LASA group create/edit UI.** The governance screen could only approve groups; nothing created or
  edited one. Holders of `pharmacy:high-alert:govern` now get *New look-alike group* and *Edit*:
  code, bilingual name, validity, notes, and the confusable medicines picked through the shared
  medication picker (ids, never text), each with its tall-man spelling and order. Editing an approved
  group warns up front that saving returns it to draft. Verified in Chromium at 1366 and 390 px:
  created a group from the UI, approved it, edited it (reorder + notes) -> API showed draft, new
  order, notes, and plain names on screen until re-approval; no console or HTTP errors.

- **Shortage edit.** A declared shortage could only be resolved; its severity, reason, expected
  resolution, source and guidance were frozen at declaration although `PUT /pharmacy/shortages/{id}`
  existed. *Edit* on the board reopens the declare form in edit mode: medicine and start date are
  shown read-only (they are the shortage's identity), the reason is pre-selected from the master
  list. Unit test for the payload; verified in Chromium: Critical -> Unavailable with new guidance,
  API confirmed, start date unchanged, no errors.

## 2026-10-05 (eleventh pass) — work completed

- **Deploys:** #106 and #107 deployed green. CI run 352 (head of #107) green; #106's own backend
  *Inventory* suite was cancelled by the concurrency group when #107 landed and the next run only
  re-ran frontend jobs. #106's backend build, Domain and API tests passed in CI; its changed pharmacy
  handler is outside the Inventory suite and was covered locally (33 tests). Noted, not re-run.
- **Unmapped pharmacy orders were a dead end (bug).** An order whose clinical catalog entry has no
  pharmacy concept shows "cannot be verified or dispensed" and the hint "map it from the medication
  master" -- but nothing there maps an order, and `ResolveOrderMedicationCommand` had no caller. So
  such an order could never be verified. The order review page now lets a holder of
  `pharmacy:orders:manage` pick the catalog medication it means (explicit, audited; the server also
  raises the stewardship signal for a restricted antimicrobial). Same section gains the other two
  unwired order actions: *priority* (Routine/Urgent/Stat) and *dispensing location* (the server
  refuses a location not authorized for a hazardous medicine). Verified on a real order prescribed
  from the EMR with a free-text name: arrived unmapped; mapped, set to Stat and routed from the UI;
  the API returned the concept, `Stat` and the location; the warning section disappeared.

## 2026-10-05 (tenth pass) — work completed

- **Deploy of #106:** production deploy green; CI frontend/build/domain/API green (inventory suite
  still running at the time of writing -- checked at the next pass).
- **Sweep for the product-list bug class (EF ordering/filtering after a projection into a
  positional record).** Every `Select(new XDto(...))` followed by `OrderBy`/`Where`, and every
  `IQueryable<XDto>` projection helper (17) and its call sites, were checked: all other callers
  filter, order and page on the entity before projecting, or sort in memory after materializing.
  The product list was the only instance.
- **Pharmacy authorizations — withdraw and return.** `CancelPharmacyAuthorizationRequestCommand`
  (HIS-209) and `ReturnPharmacyAuthorizationRequestCommand` had no UI: a request could not be taken
  back, and a reviewer could not ask for more information. The authorizations list now offers
  *Withdraw* to the requester on their own undecided request and *Return for information* to holders
  of `pharmacy:authorizations:return` on a submitted / pending request they did not raise (spec §47),
  both with a mandatory reason. Verified with two requests (one raised by admin, one by a second
  user): each showed only its allowed action; the server stored `Cancelled` / `Returned` with the
  reasons.

## 2026-10-05 (ninth pass) — work completed

- **Deploy of #105:** production deploy and CI green.
- **Pharmacy product list was a 500 (bug).** `ListMedicationProductsQueryHandler` ordered by a
  property of the projected `MedicationProductDto` -- the file's own comment warns that EF cannot see
  through that positional record -- so `GET pharmacy/products` threw on every call, with or without a
  search. Every product autocomplete in pharmacy (destruction lines, substitution, formulary...)
  therefore found nothing. Ordered and limited on the entity before the projection now, order
  restored in memory. Regression test `MedicationProductListTests` fails on the old code with the
  same `InvalidOperationException` and passes now.
- **Controlled-drug destruction had no UI.** Destruction batches are for *non*-controlled stock;
  controlled drugs use the HIS-090 custody chain, whose collect / hold / destroy commands had no
  caller, so a controlled drug could not be destroyed through the application at all. The
  Controlled Custody page's Destructions tab now has *Collect for destruction* (location, product,
  quantity, coded reason from `reason-pharmacy-waste`, collection witness, notes) and per-row
  *Move to the store* / *Destroy with a second witness* (independent witness, coded method,
  certificate reference), all behind `pharmacy:controlled:destroy`; the server keeps the
  authorization matrix and witness-independence rules. Unit tests cover the required-field gating
  and the destroy call. **Verified up to the server:** in the browser the dialog loads real
  locations, reasons and staff, product search works, and the collect request passed authorization
  and validation, refused only because the local database holds no stock to quarantine (message
  shown in the dialog). The full happy path needs seeded controlled stock and is covered by the
  existing server tests (`ControlledCustodyTests`) rather than an end-to-end run.
- Required-field asterisks on the destruction and custody dialogs no longer wrap onto their own line.

## 2026-10-05 (eighth pass) — work completed

- **Deploy of #104:** production deploy and CI green.
- **Handover history in the chart.** `ListHandoversForPatientQuery` (`emr:handover:read`) had no
  caller: the ward board shows only the current shift, so earlier SBAR handovers could not be read
  anywhere. New *Handovers* tab in the chart's Nursing group: every handover newest first, shift,
  outgoing nurse, S/B/A/R, watch items, and who acknowledged it (or that it is awaiting
  acknowledgement), with a link to the board where handovers are given. Verified with two
  handovers (one acknowledged) seeded through the API.
- **New Visit "no ngSubmit" — no change needed.** The visit form is step 1 of form → review →
  start, and its fields are mostly autocomplete lookups where Enter selects an option; wiring
  `ngSubmit` would jump to the summary mid-selection. Left as is deliberately.

## 2026-10-04 (seventh pass) — work completed

- **Deploy of #103:** production deploy and CI green.
- **"Today" was yesterday after midnight, system-wide (bug).** After finding the UTC-date bug twice
  (MAR, fluid balance) a sweep found 77 uses of `toISOString().slice(0, 10)` /
  `.substring(0, 10)` across EMR, HR, billing, inventory, pharmacy and shared. `toISOString()` is
  the UTC date, so in Palestine (UTC+2/+3) from local midnight until 02:00/03:00 every form
  defaulting to "today" (posting dates, effective dates, implant/start dates, problem resolution
  date, report ranges, dashboards' "as of", the follow-up calendar's today highlight) used
  yesterday. One real data bug: the pharmacy substitution rule's *effective from* comes from a
  datepicker (local midnight), so the stored date was always the day before the one picked.
  Fixed with one shared helper, `localDateKey()` in `his-shared` (unit-tested under
  `TZ=Asia/Hebron`), used in 60 files. Deliberately unchanged: the follow-up calendar's month grid
  (UTC arithmetic by design), billing's `addDays` (UTC by design), and the MAR / fluid-balance
  helpers (already offset correctly). Verified in a browser at 02:25 Asia/Hebron: the device
  *implanted on* default reads the local date.

## 2026-10-04 (sixth pass) — work completed

- **Deploy of #102:** production deploy and CI green.
- **Fluid balance was understated (bug).** The intake/output tab summed the day's and each shift's
  balance in the browser from the *loaded* records -- the first page of 20 -- so an hourly-charted
  patient's net balance at handover was short, and an earlier day often showed 0 until "Load more"
  was pressed enough times. The unused `GET emr/intake-output/patient/{id}/totals` endpoint now
  supplies the day total and each shift (night = two ranges either side of midnight, matching the
  existing bucketing), queried with local-day boundaries; the client sum remains only as a fallback.
  The tab's day navigation had the same UTC-date bug as the MAR (fixed the same way).
  Verified in `Asia/Hebron` just after local midnight: before the fix the tab showed yesterday as
  "today" with a 0 mL balance and *Next day* did not move; after it, 25 entries (more than a page)
  total 2400 / 500 / +1900 mL, and next/previous day move correctly.

## 2026-10-04 (fifth pass) — work completed

- **Deploy of #101:** production deploy and CI green.
- **Anatomical finding ↔ diagnosis.** `LinkAnatomicalFindingDiagnosisCommand` had no UI, so the
  finding's suspected/confirmed diagnosis fields were never set. *Link diagnoses* per finding picks
  either from the patient's own recorded diagnoses (the server refuses another patient's); the
  findings table shows the linked diagnoses. Verified: diagnosis recorded via the API, linked as
  confirmed from the UI, stored on the finding and shown in the row.
- **Workflow / billing / lab / shell i18n 404, re-assessed:** these apps ship no `public/i18n`
  catalogs. The language toggle still works (shared chrome has en/ar fallbacks; checked: RTL and
  Arabic chrome after toggling in the workflow app), so the only cost is a 404 in the console per
  load. Low priority; the real gap is that those apps' own pages are English-only.

## 2026-10-04 (fourth pass) — work completed

- **Deploy of #100:** production deploy and CI green.
- **Workflow — reassign a task.** `ReassignWorkflowTaskCommand` (permission `workflow:tasks:reassign`)
  had no UI, so a task could only be handed on by delegation rules. The task detail page now offers
  *Reassign* to holders of that permission: a filterable colleague list (yourself excluded) and a
  mandatory reason. The server keeps its rules: active assignee only, never the requester (SoD).
  Verified with a real `inventory-adjustment-approval` instance raised by a second user for admin:
  reassigned from the UI → task assignee changed, `TaskReassigned` audit event with the reason,
  one notification to the new assignee, task left admin's inbox.
- **Found:** the workflow app requests `/workflow/i18n/en.json`, which its `public/` folder does
  not contain (see the fifth pass for the assessment).

## 2026-10-04 (third pass) — work completed

- **Deploys.** #97 and #99 deployed to production with health checks passing; CI green on both.
- **Newborn → baby's chart.** `LinkNewbornChartCommand` (HIS-216) had no UI, so every delivery
  reported a permanently empty chart link. The delivery's newborn table now has a *Baby's chart*
  column: *Open baby's chart* when linked; otherwise *Link chart* with a patient search (the
  mother's own chart is excluded) and a shortcut to register the baby first. The server still
  refuses a missing chart or a second link. Verified: delivery seeded through the API, baby
  registered, linked from the UI; the workspace returns the baby's id and the row shows the link.

## 2026-10-04 (second pass) — work completed

- **Order sets — edit a draft.** `UpdateOrderSetDraftCommand` had no caller; a typo in a draft's name
  could only be fixed by abandoning it. *Edit details* on a draft reuses the header form, prefilled
  (coded specialty and indication included). Published sets are unchanged: they are revised.
  Verified: rename via UI persisted; description untouched.
- **Body map — markers.** The map already drew `AnatomicalAnnotation` markers, but nothing created
  one. The map now reports the clicked point (normalized through the SVG's screen matrix, so it is
  independent of rendered size); a finding recorded from a map click gets its marker there. A
  finding picked from the structure list gets none (there is no point). *Remove marker* per finding.
  Verified: shoulder click → annotation `(0.34, 0.19, shoulder)` drawn on the map; removal clears it.

## 2026-10-04 — work completed

### Patient appointments in the chart
- **Problem.** Appointments could be booked, moved and cancelled only from the day board; the
  patient chart had no view of a patient's bookings although `ListAppointmentsForPatientQuery`
  existed (and nothing called it).
- **Done.** `chart/tabs/appointments-tab.component.ts`, in the *Treatment & Follow-up* group and in
  every department's shared tab set. Upcoming (booked today or later, or checked in) and past
  sections; book (pre-selects the patient), move, cancel with a coded reason from the
  `reason-appointment-cancellation` catalog, open the day board, open the visit a completed booking
  led to. Loading, error (retry) and empty states; mobile layout stacks each row. Read gated by
  `emr:appointments:read`, actions by `emr:appointments:write` (the API enforces both).
- **Deliberately not here.** Check-in and no-show stay on the day board, where the front desk works.

### Clinical orders — discontinue
- The domain distinguishes *cancel* (never started) from *discontinue* (stopped while running), but
  the UI only offered cancel. In-progress orders now show **Discontinue**; others keep **Cancel**.
  Same coded-reason form. Toasts and headings translated (they were hard-coded English).

### Patient merges — withdraw
- `WithdrawPatientMergeCommand` had no caller. The requester (and only the requester — the domain
  rule) sees **Withdraw request** on their own open request, behind a confirmation.

### Anatomical findings — status
- Findings could be recorded but never resolved. **Change status** per finding, with the domain's
  rule that *Resolved* needs a resolution date; saving an unchanged status is refused. Gated by
  `emr:anatomical-findings:write`.

### MAR — correct a recorded administration
- `CorrectMedicationAdministrationCommand` (HIS-205) existed with no UI. **Correct this entry** on a
  recorded dose opens a new Scheduled entry for the same slot (the original is never rewritten).
- `MedicationAdministrationDto` now carries `CorrectsAdministrationId` (additive, optional). The grid
  shows the current entry per slot; the detail panel lists the superseded chain so what was charted
  stays visible. Backend test:
  `MedicationAdministrationCorrectionTests.TheMarListCarriesTheCorrectionLink_SoTheChartCanTellCurrentFromSuperseded`.
- **Bug fixed.** `shiftDay`/`selectedDate` built the date with `toISOString()` from a local-midnight
  date. In Palestine (UTC+2/+3) local midnight is the previous UTC day, so *Next day* stayed on the
  same day, and "today" was yesterday between 00:00 and 03:00.

### Verification (local stack: Postgres 16, Redis, API on 8090, EMR dev server, headless Chromium)
- Appointments tab: three bookings seeded through `POST emr/appointments`; tab lists them; cancel with
  the coded reason *Patient request* moved one to *Past* with its reason and a toast. A 390 px
  viewport stacks rows with no horizontal scroll. Double-booking the same slot is refused (409).
- Orders: an order advanced to InProgress shows *Advance · Discontinue*; the UI discontinue left it
  `Discontinued` with the typed reason.
- Findings: *Change status → Resolved* stored `Resolved | <today>` (checked in Postgres).
- MAR: a Given dose corrected from the UI produced `Given (original)` + `Scheduled corrects
  original`; the grid shows one current dose, the detail lists the original under *Corrects earlier
  entries*, and the wristband check re-applies to the correction.
- Merges: *Withdraw request* (confirm dialog) left the request `Withdrawn`.
- MAR day navigation with the browser in `Asia/Hebron`: 04 → 05 → 06 → 05.
- No console errors or failed API calls in any flow. The only 404s are `/brand/*.svg`, which the
  shell serves in production and the EMR dev server does not.

## Decisions (need a product owner — not built)

- **Billing unposted-inventory queries: facility scope.** `ListUnpostedInventoryMovementsQuery` and
  `CountUnpostedInventoryMovementsQuery` read across facilities today. Marked NOT SETTLED (HIS-150)
  so the guard counts them. Recommendation: `IFacilityScopedReportQuery` with a billing
  cross-facility permission, so a site's finance clerk sees only their site's unposted movements.


1. **RESOLVED 2026-10-09 (option b) — In-place edit of vital signs and assessments.** `PUT emr/vital-signs/{id}` and
   `PUT emr/assessments/{id}` overwrite a recorded observation with no trace. The record's own
   governance (`RecordCorrectionRequest`: *"Signed clinical records are never quietly edited"*) and
   the MAR's supersede-don't-rewrite design argue against exposing them. `UpdateReading` also skips
   the coded consciousness level that recording sets. Options: (a) remove the endpoints;
   (b) replace them with entered-in-error + re-record, like the MAR; (c) allow edit only within a
   short window by the recorder. **Recommendation: (b).** Left unwired until decided.
2. **General AI assistant with CRUD over application data.** The product has no general assistant
   today — only narrow HR AI features (policy Q&A, CV extraction, job-description drafts) behind
   `IHrInsightsAiService`. An agent that can create/update/cancel clinical records (orders,
   appointments, medications) is a new major module with patient-safety, consent, audit and
   regulatory implications; it is not a completion of an existing feature, so it was not started.
   If wanted, the safe first slice is **read-only** natural-language querying over the existing
   MediatR queries (which already enforce `IRequirePermission`), then write actions limited to
   non-clinical entities (appointments booking/moving) through the same commands, with an
   "action source = AI" audit tag.
3. **RESOLVED 2026-10-09 — Follow-up "appointment reference" is free text.** `FollowUp.AppointmentReference` predates the
   appointments module; the structured-data policy says it should be a link to an `Appointment`.
   Changing it is a schema + workflow decision (book from the follow-up, auto-link, migrate old text).
4. **No retry for a failed workflow instance.** A failed instance stays failed. For example, step
   resolution can fail with "No active user holds the role 'Pharmacy Manager'". After the role is
   staffed, the only way forward is to raise the source request again. A retry or resume endpoint
   would re-run the failed step's resolver. Whether that is safe for every step type, and who may
   trigger it, is a product decision.
5. **Starting a workflow instance by hand.** `POST workflow/instances` (`StartWorkflowCommand`) takes a
   raw `SourceEntityId` and `BusinessKey`. It is the entry point the source modules call when their
   record is raised. A screen where an admin types a GUID would start real approvals against
   records nobody picked, and nothing checks that the record exists. **Recommendation:** keep it
   module-driven. If a manual start is wanted, each module should offer it from its own record
   ("Send for approval"), so the source entity is real. Not built.
6. **Anaesthesia fasting status.** `AnaesthesiaRecord.FastingStatus` is free text, for example "NPO since
   22:00". The structured form would be the time of the last solids, the time of the last clear
   fluids, and possibly breast or formula milk for children. The pre-operative check could then
   compute fasting duration against the ASA guideline. Which intervals to capture, and whether
   the system should block or warn, is a clinical-governance decision. Not built.

## Backlog (audited, not yet done)

EMR: none of the audited API-only items remain (the New Visit `ngSubmit` note was assessed as no change needed).

EMR:
- Billing, Lab and Shell apps have no i18n catalogs; their notification bell (and everything else) is
  English-only.
- Structured-data gaps: none left from the audit list (fasting status is Decision 6).

Pharmacy (service method or endpoint with no UI): authorization create / emergency override (raised from the order queue, not from this list);
cold-chain
handoffs; replenishment recalculate; controlled-drug owner assignment, authorization grant and the
CDS allergy clarification; clean-room work areas; compounding destroy
and nutrition limits; alternative edit; devices (whole controller); kit templates; fulfilment
policy; oral-equivalent link.

Workflow:

Platform: the date pipe has no Arabic locale in any app (`registerLocaleData` is never called), so
month names stay English in Arabic mode. Fixing this means registering `ar` and binding
`LOCALE_ID`/`DATE_PIPE_DEFAULT_OPTIONS` to the current language in the shared shell.

## Local verification recipe

```
pg_ctlcluster 16 main start          # postgres / postgres
redis-server --daemonize yes          # the API refuses to start without Redis
cd backend/src/Presentation/GreenLand.API
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:8090 \
  dotnet run -c Release --no-launch-profile     # first boot seeds for ~5 minutes
cd frontend && npx nx serve his-emr --port 4200  # 4200 is the only dev origin CORS allows
```
`dotnet run` without `--no-launch-profile` listens on launchSettings' port (5185), not 8090.
