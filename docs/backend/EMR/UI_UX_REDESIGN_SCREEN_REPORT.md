# EMR UI/UX Redesign — Screen Completion Report

Screen-by-screen record of the enterprise EMR UI/UX redesign, following the master prompt's
required per-screen report format (§93). Section numbers in parentheses refer to the master
prompt.

Branch: `feature/emr-ux-redesign`.

---

## Foundation — EMR clinical design system (§4, §71, §72, §73)

**Purpose.** One visual and behavioural language for every EMR screen, so the same clinical
concept never looks different in two places.

**Users.** All EMR users.

**Changes.**
- `shared/clinical-status.ts` — a single status → tone map covering every status word the EMR's
  various enums produce (Draft, Placed, Ordered, Accepted, InProgress, Signed, Amended, Cancelled,
  Discontinued, Critical, …), plus a severity ladder (informational / warning / high / critical)
  used by allergy, alert, priority and acuity values.
- `shared/status-badge.component.ts` — the only way a status or severity renders. Each tone
  carries a glyph as well as a colour, so status survives greyscale printing and colour-vision
  deficiency (§82).
- `shared/section-card.component.ts` — titled panel with a count and a right-aligned actions slot;
  replaces the ad-hoc `<section><h2>` blocks every tab used to hand-roll.
- `shared/empty-state.component.ts` — states what is clinically absent and offers the action that
  fills it.
- `shared/worklist-page.component.ts` — the shared shape of every cross-patient worklist.
- `styles.scss` — `gl-dense` tables with sticky headers, `gl-row--critical/warning/inactive` row
  emphasis, `gl-numeric` tabular figures.

**Removed UX problems.** Status rendered as raw enum text; colour as the only status signal;
per-tab section chrome drift; blank tables as empty states; default table padding wasting roughly
a third of the visible rows on a workstation.

**Verification.** PASS — build, lint, unit tests.

---

## Chart shell and patient banner (§7, §9, §33, §85, §89)

**Purpose.** Never lose track of which patient is open, what is happening to them, and what is
outstanding — from any screen in the chart.

**Users.** All clinical users.

**Changes.**
- New backend endpoint `GET /emr/patients/{id}/chart-context` returns the open encounter, the
  current admission with ward/room/bed/attending/length of stay, active allergies, active alert
  counts, unacknowledged critical results, and isolation/acuity from the latest triage.
- The banner is pinned to the top of the chart and shows identity (name, Arabic name, MRN, age,
  sex, DOB, blood type, deceased/inactive/VIP/confidentiality flags) on the first row and live
  clinical context as clickable chips on the second: admission and bed, open encounter, allergies
  with worst severity, active alerts, isolation precautions, high triage acuity, and critical
  results awaiting acknowledgement. Each chip opens the tab that owns it.
- 35 flat tabs regrouped into 9 clinical groups (Summary, Encounters & Stay, Clinical, Notes &
  Documents, Orders & Results, Medications, Nursing, Procedures, Coordination) behind a two-level
  navigation, with the active tab still in the URL (`?tab=`) for deep links (§91).
- Tabs and module navigation entries the signed-in user has no read permission for are removed,
  not shown and refused (§33/§80).

**Structured data improvements.** None needed — this screen reads.

**API changes.** `GetPatientChartContextQuery` (+3 handler tests, +1 for isolation/acuity).

**Security.** Break-glass access is unchanged and still records a reason on the audit trail; the
warning text now states what classification is being overridden.

**Verification.** PASS.

---

## Screen 01 — Clinical dashboard (§12)

**Purpose.** Show the user what needs doing, grouped by urgency, with every number opening the
list behind it.

**Users.** Physicians, nurses, clinical leads.

**Changes.** Three groups — *Needs attention now* (unacknowledged critical results, active alerts,
overdue medications, medications due within the hour), *Outstanding clinical work* (unsigned
notes, pending consultations, pending referrals, draft discharge summaries), *Department today*
(current inpatients, encounters in progress, encounters today, active patients). Every tile is a
button that opens a real worklist; tiles the user has no permission for are hidden, so a nurse and
a physician see different dashboards from the same code. Oversized hero cards replaced with
compact metric tiles (§5).

**API changes.** `EmrDashboardDto` extended with 6 counts (current inpatients, pending
consultations, unsigned notes, draft discharge summaries, medications due, medications overdue).

**Verification.** PASS.

---

## Screen 02 — Patient search (§13)

**Changes.** Search now matches MRN, national ID, passport, phone (primary and secondary), either
name spelling, Arabic name, and a date of birth. Results carry age/sex/DOB, phone, status flags,
current inpatient location and last encounter, so the right patient can be picked without opening
a chart. Rows sharing a name and date of birth are flagged as possible duplicates before
selection. Row actions are role-aware (open chart / create encounter / admission). Enter searches
immediately; rows are keyboard-activatable.

**API changes.** `SearchPatientsQuery` now returns `PatientSearchResultDto` with admission and
last-encounter context (+2 handler tests).

**Verification.** PASS.

---

## Screen 04 — Patient summary (§12, §98)

**Changes.** Rebuilt from a grid of generic cards into a clinical overview that answers "what is
happening with this patient right now": a safety strip (allergies with severity; critical alerts
and unacknowledged critical results) above admission, active problems, active medications, a
compact vitals tile row with abnormal highlighting, recent labs with critical/abnormal emphasis,
recent imaging, active orders, recent notes and upcoming follow-up. Each section loads
independently with its own skeleton, and the allergy/alert/admission panels reuse the banner's
already-fetched context instead of issuing their own requests (§74, §89).

**Verification.** PASS.

---

## Screen 05 — Clinical timeline (§11)

**Changes.** Server-side filtering by clinical category and date range (new `eventTypePrefix`
filter on the timeline query), machine event names (`emr.medication.prescribed`) mapped to the
categories clinicians think in, events expandable in place, and each expanded event offering the
chart tab that owns it.

**API changes.** `GetPatientTimelineQuery.EventTypePrefix`.

**Verification.** PASS.

---

## Screen 06 — Encounters (§15)

**Changes.** The open encounter gets its own panel with full context (started, facility,
department, provider, location, chief complaint) and its actions; everything else is a dense
history table naming department, provider and disposition.

**API changes.** `EncounterDto.ProviderName` resolved per page.

**Verification.** PASS.

---

## Screen 07 — Problems (§16) · Screen 08 — Diagnoses (§17)

**Changes.** Both split into what is being treated now and what has been closed. Problems gained
the full status vocabulary (resolve / remission / inactivate / recurrence / reactivate) and a code
column. Diagnoses stay tied to their encounter, default to the open encounter when recording, and
show the encounter on every row.

**Structured data.** Both continue to require a catalog pick with a documented free-text fallback.

**Verification.** PASS.

---

## Screen 09 — Allergies (§20)

**Changes.** Active allergies lead with severity and criticality emphasis and severe rows
highlighted; resolved and inactive entries are demoted behind a toggle. Verify and
entered-in-error actions replace a generic delete — nothing on this screen deletes (§78). The
empty state states that an empty list is not the same as "no known allergies". Recording is behind
an action. A change here refreshes the banner.

**Verification.** PASS.

---

## Screens 10–11 — Medications and prescribing (§19)

**Changes.** Active medications lead with setting, strength, dose, route, frequency, start/end and
prescriber. Held drugs are a separate panel because held is not stopped. History is collapsed.
Prescribing warns about a duplicate while the order is being written rather than after it is
filed. Discontinuation always records a reason.

**API changes.** `MedicationOrderDto.PrescriberName` resolved per page.

**Verification.** PASS.

---

## Screen 12 — Vital signs (§21)

**Changes.** Latest set as a tile row with abnormal flags, a trend chart, and the history table
naming the recorder. Entry preselects the open encounter and is laid out as one keyboard pass down
a numeric grid.

**API changes.** `VitalSignsDto.RecordedByName`.

**Verification.** PASS.

---

## Screens 13–14 — Clinical notes and the note editor (§22, §77, §78)

**Changes.** Drafts and completed-but-unsigned notes are lifted into their own queue at the top.
Type and status filters. Save draft / Complete / Sign are three visibly different actions, and
signing asks for confirmation stating that the note becomes permanent and can afterwards only be
changed by addendum or correction. Closing the editor with unsaved text asks before discarding
(§76). Signed notes cannot be edited — that was already enforced and is now also stated on screen.

**Verification.** PASS.

---

## Screens 15–16 — Order entry and active orders (§21)

**Changes.** Orders are composed into a basket and reviewed together before anything is placed —
a panel of bloods is one submission, not five forms — with priority and indication visible for a
last look. Active orders lead with Stat/Urgent row emphasis; history is collapsed and any past
order can be repeated into the basket, which is "recent orders" from real data.

**Missing backend capability.** Order sets and per-clinician favourites (§23) have no domain
representation; the screen offers neither rather than faking them.

**Verification.** PASS.

---

## Screens 18–19 — Laboratory and lab trends (§25)

**Changes.** Unacknowledged critical results are lifted out of the list into their own panel with
the acknowledge action, because a critical potassium on row nine is a safety failure. The result
table carries unit and reference range beside every value, with critical/abnormal row emphasis.
Any test with two or more numeric results can be plotted without leaving the tab.

**Verification.** PASS.

---

## Screens 20–21 — Radiology and the report viewer (§26)

**Changes.** Performed-but-unreported studies get their own worklist, because "done" and "read"
are different clinical states. Selecting a study opens its report — indication, findings,
impression, status — with a prominent image link where a PACS reference exists.

**Verification.** PASS.

---

## Screen 22 — Procedures (§28)

**Changes.** Catalog-driven procedure entry behind an action; the list shows location, indication,
outcome badge and complications, with complicated procedures flagged.

**Verification.** PASS.

---

## Screen 28 — eMAR (§34)

**Changes.** Rebuilt as a real drug chart: rows are medications, columns are administration times,
cells are doses, one day at a time with previous/next day controls. Cells are colour- and
glyph-coded due / late / given / not given. A dose is never marked given in one click — the cell
opens the dose and giving it is confirmed against drug, dose, route, scheduled time and the
patient's name and MRN (§85). Not giving a dose always records a reason.

**Verification.** PASS.

---

## Screen 29 — Intake / output (§35)

**Changes.** The net balance leads, for one day at a time, with a three-shift breakdown
(night/day/evening) computed from when each entry was recorded. The record list below is the audit
of how those totals were reached.

**Verification.** PASS.

---

## Screen 30 — Nursing care plans (§36)

**Changes.** Each active plan is shown as problem → goal → target → intervention → progress with
its responsible team, rather than compressed into a table row. Closed plans are a separate,
demoted table.

**Verification.** PASS.

---

## Screens 38 / 40 / 41 — Admission, transfer, discharge planning (§44, §46, §47)

**Changes.** One screen for the stay: current admission with location, type, admitting diagnosis,
planned discharge and length of stay; transfer showing current location → destination bed with a
reason; expected-discharge planning; and a **discharge readiness checklist computed from what is
actually outstanding on the chart** — open orders, unanswered consultations, unacknowledged
critical results, unsigned notes. Discharging asks for confirmation and names what is still
outstanding rather than silently proceeding.

**Verification.** PASS.

---

## Screen 39 — Ward board / inpatient census (§45)

**Changes.** New screen. Every occupied bed with patient, age/sex, admitting diagnosis, attending,
admission date, length of stay, expected discharge and per-patient safety flags (critical alerts,
unacknowledged critical results, allergies, VIP). Ward-filterable; a row opens the chart.

**API changes.** New `GET /emr/adt/census` (+1 handler test).

**Verification.** PASS.

---

## Screens 42–43 — Discharge and the discharge summary (§48, §49)

**Changes.** The editor is grouped into the sections a discharge summary actually has (admission,
diagnoses, hospital course, significant findings, condition and medication at discharge, patient
instructions) instead of sixteen fields in a column. Empty mandatory sections are named before
finalising, and finalising is confirmed because it closes the record to editing.

**Missing backend capability.** The domain has Draft and Final only; no separate review state was
invented (§94).

**Verification.** PASS.

---

## Screen 44 — Emergency triage (§50)

**Changes.** Acuity is picked from five large colour-coded buttons rather than a dropdown, the
current triage panel makes the acuity unmistakable, and history flags levels 1–3. Isolation
requirement and reason are captured and now surface on the patient banner.

**Verification.** PASS.

---

## Screen 51 — Clinical alerts (§57, §72)

**Changes.** Critical alerts are separated from informational and warning ones; resolved alerts are
collapsed. Overriding an alert always records a reason.

**Verification.** PASS.

---

## Screen 52 — Clinical worklists (§58)

**Changes.** One reusable worklist shell plus five cross-patient worklists — critical results
(existing), unsigned notes, pending consultations, draft discharge summaries, and medications
due/overdue. Each row carries patient identity and deep-links into the chart tab where the work is
actually done. Rows are keyboard-activatable and flagged by age or urgency.

**API changes.** `GetUnsignedNoteWorklistQuery`, `GetPendingConsultationWorklistQuery`,
`GetDraftDischargeSummaryWorklistQuery`, `GetDueMedicationWorklistQuery` (+2 handler tests
alongside the census test).

**Verification.** PASS.

---

## Remaining chart areas

Consents (§56), devices and implants (§40), immunizations (§43), documents (§41), pathology (§42),
referrals (§32), consultations (§31), follow-ups, assessments, medication reconciliation, medical
history, wound assessments (§39), pregnancy (§55), the body map (§38) and FHIR export were moved
onto the same design system — section chrome with counts, recording behind an action, status
badges, dense tables, informative empty states, permission-gated actions — and each gained the
split its clinical meaning needs (in place vs removed devices, doses now due, consents in force vs
withdrawn, open vs answered consultations and referrals, and so on).

---

## Cross-cutting verification

- **Build.** `nx build his-emr` clean. The initial-bundle budget warning (761 kB against a 500 kB
  warning / 1 MB error threshold) pre-dates this work and remains a warning.
- **Lint.** `nx lint his-emr` clean.
- **Tests.** `nx test his-emr` green; backend `GreenLand.Application.Tests` EMR suite green
  (252 tests, 9 added by this work).
- **RTL / Arabic (§83).** All new CSS uses logical properties (`border-inline-start`,
  `margin-inline-start`, `text-align: start/end`); no physical left/right rules were added. Arabic
  patient names render RTL via the existing `gl-rtl-field` class.
- **Responsive (§81).** Layouts use `auto-fit`/`auto-fill` grids and wrapping flex rather than
  fixed columns; wide tables scroll inside their own container so the page never scrolls
  horizontally; the eMAR grid has its own horizontal scroll container.
- **Accessibility (§82).** Status and severity carry a glyph as well as a colour; interactive rows
  and tiles are real buttons or focusable rows with visible focus rings; the search box is a form
  so Enter submits natively.

## Screens added after the redesign — closing the documented gaps

The four gaps documented under §94 during the redesign have since been built, domain first and then
screen. Each is reported here in the same §93 format.

### Order sets and clinician favourites (§23)

**Screens.** `/order-sets` (administration) and the *Order sets and favourites* panel inside the
Orders tab.

**What it does.** Administration drafts a set, adds catalog-resolved items to it, and publishes it.
A published set is immutable — clinicians have ordered from it, so rewriting it would rewrite what
those orders meant. Changing one means *revising* it, which copies it into a draft at the next
version number and leaves the published version exactly as it was until the new one is published.
At the bedside the clinician picks a set, unticks whatever does not apply, and the chosen members
land in the ordinary order basket, where they are reviewed and adjusted like any other order rather
than firing off as a batch. A single orderable can be saved as a personal favourite from the order
entry form and added to the basket from there.

**Permissions.** Authoring is `emr:order-sets:manage`; using a set or keeping favourites is
`emr:orders:write`. The administration entry disappears from the module menu without the manage
permission.

**API.** `/emr/order-sets` (list, get, create, update, add/remove item, publish, retire, revise) and
`/emr/order-sets/favourites`.

**Verification.** PASS — build, lint, tests green; `OrderSetLifecycleTests` (4) cover
draft → publish → revise and the immutability of a published set.

### Operative workspace (§29)

**Screens.** The Surgery tab under Procedures, plus the cross-patient `/theatre-list`.

**What it does.** A surgical case is not one form: it is booked, prepared, performed, recovered and
finally signed, by different people at different times. The workspace therefore shows only the
stage the case has actually reached — pre-operative, in theatre, recovery, or the closed record —
and each transition is gated on the thing that makes it safe. The operation cannot be started
without both a recorded consent and a completed safety checklist, and starting it asks the surgeon
to confirm patient, procedure and side. The case cannot be closed until an operative report is
written, and signing it makes the report permanent. The theatre list shows every booked case in
scheduled order and names which of consent or checklist is still outstanding, rather than leaving
that to be discovered in the anaesthetic room.

**Structured data.** Planned and performed procedure, pre- and post-operative diagnosis, surgical
site and ASA physical status all resolve against masters. Three catalogs were seeded for this:
`asa-classification`, `airway-assessment` and `anatomical-site`.

**Permissions.** `emr:surgery:read` / `:write`; signing the operative report needs
`emr:surgery:sign`.

**Verification.** PASS — `SurgeryCaseWorkflowTests` (5) cover the stage order, the consent and
checklist gate, and the refusal to sign an unwritten report.

### Anaesthetic record (§30)

**Screen.** The Anaesthesia panel inside an open surgical case.

**What it does.** Three stages: the pre-operative assessment (type, ASA, airway, fasting, plan,
risks), the intra-operative chart, and the recovery handover with an Aldrete score. The middle
stage is a timeline, not a form — induction, airway secured, drugs, fluids, observations, incidents
and emergence are each stamped with the time they happened, because that sequence *is* the record.
Incidents are visually distinct in the timeline. Completing the record closes it to further events.

**Permissions.** `emr:anaesthesia:read` / `:write`. A case with no anaesthetic record yet is the
normal starting state and is shown as an empty state, not an error.

**Verification.** PASS.

### Discharge summary review and amendment (§49)

**Screen.** The Discharge tab.

**What it does.** The summary now moves Draft → In review → Final, and Final → Amended. Sending it
for review freezes the text while a second clinician reads it; the reviewer either approves and
finalises, or returns it with a reason, which is shown to the author when they reopen it. Once
finalised the text is never rewritten — an amendment is appended underneath it with a coded reason
from the `reason-amendment` catalog, and the original wording stays exactly as it was signed.

**Verification.** PASS — `DischargeSummaryReviewTests` (5) cover the freeze under review, the
required return reason, and additive amendment of a signed summary.

---

## Second gap-closure pass

The remaining gaps recorded in the module status report, addressed in the same §93 format.

### Emergency department board (§44)

**Screen.** `/ed-board`.

**What it does.** Triage already recorded acuity and isolation; nobody could see the department as a
whole. Every open emergency encounter now appears with its triage, ordered sickest first then
longest waiting. A patient who has never been triaged sits mid-board rather than sorted out of
sight, and any wait over four hours is flagged whatever the acuity, because a long wait is itself a
clinical risk. Each row carries isolation, unacknowledged critical results, active alerts, allergies
and open orders, and opens the chart at the triage tab.

**API.** `GET /emr/triage/ed-board`. No new domain — this is a read over data that already existed.

**Verification.** PASS — 3 handler tests cover the ordering, the untriaged case, and the exclusion
of closed and non-emergency encounters.

### Nursing shift handover (§37)

**Screen.** `/handover`.

**What it does.** Handover is the moment care is transferred, and until now it lived in notes
written for another purpose. It is now an SBAR record per patient per shift, and it is
*acknowledged* by the incoming nurse rather than merely written — until that happens the bed is
outstanding, and the board says how many still are. Once acknowledged the narrative is frozen,
because a handover that can be edited afterwards is not a handover. The safety counts beside each
bed come from live data, not from what the outgoing nurse remembered to type.

**Domain.** `NursingHandover` (SBAR + watch items + acknowledgement), `NursingShift`.

**Permissions.** `emr:handover:read` / `:write`.

**Verification.** PASS — 6 domain tests on the freeze and single-acknowledgement rules, 2 handler
tests on the board.

### Access log (§86)

**Screen.** The Access Log tab under Notes & Documents.

**What it does.** The audit trail has always been written — chart views, sensitive-record access,
break-glass — and nobody inside the EMR could read it, which makes the deterrent value of auditing
close to zero. Break-glass and sensitive access are separated out at the top because those are the
entries a privacy officer is looking for; the rest is a filterable history with a refused-attempts
filter. Reading it is itself an audited chart access.

**Permissions.** `emr:audit:read`, separate from the admin-wide `admin:audit:read`.

**Verification.** PASS — 1 handler test on scoping, ordering and the sensitive flag.

### Record corrections (§87)

**Screens.** The Corrections tab on the chart, and `/record-corrections` for review.

**What it does.** A signed record is never quietly edited, so a clinician who spots an error raises
a request — what is wrong, what it should say, and a coded reason — which a second clinician
approves or rejects. Nobody can review their own request, a rejection must say why, and a decision
is final. Approval *authorises* the correction; the change is still made through the owning record's
own amendment path, with this decision as its justification.

**Verification.** PASS — 6 domain tests.

### Positive patient identification (§85)

**Where.** The eMAR dose confirmation and the surgery start.

**What it does.** "Right patient" is the first of the five rights, and a confirmation dialog only
proves someone read a name off a screen. Both actions now ask for the identifier on the patient's
wristband and stay disabled until it matches. A barcode scanner is a keyboard — it types the MRN and
presses Enter — so scanning and typing are the same input and no scanner hardware is needed. It is
deliberately overridable: a nurse can state the band is absent and proceed, because a check that
cannot be overridden at the bedside gets worked around instead. The override is explicit, not silent.

### Clinical decision support (§61, §62)

**Screen.** `/decision-support`.

**What changed.** The two original rules matched drug names as text. Real checking needs knowledge,
and that knowledge is not something this system may invent, so it is modelled as reference data the
hospital pharmacy owns: drug interaction rules (medication-to-medication or class-to-class), allergy
cross-reactivity rules, and dose limits with optional route, age band and weight-based ceiling.
Every rule records its source; rules are retired rather than deleted so a rule that once fired still
explains an alert someone acted on.

Five checks now run at prescribing. Two are structural and always work — an exact duplicate, and a
second drug from the same therapeutic class. Three consult the knowledge base and produce nothing
when it is empty. **That silence is deliberate and is stated on both the admin page and the alerts
tab, so it is never read as clearance.** Medications gained a therapeutic class from a new seeded
catalog, which is what lets class-level rules match; the admin page reports how many medications are
still unclassified.

**Verification.** PASS — 8 handler tests, including one asserting that nothing is invented when the
knowledge base is empty.

### Initial bundle size

The per-tab SCSS loop emitted 38 near-identical copies of the same rules. They are now expressed
once, by shape, with attribute selectors — 98 kB of duplicated CSS removed (171.9 kB to 73.9 kB)
with no change in behaviour. The initial bundle is 681 kB raw / 148 kB over the wire. The remaining
raw size is Angular plus PrimeNG plus the shared library, all needed at boot; going under the 500 kB
raw budget would be a framework-level decision, not a tweak, so the budget is left warning rather
than quietly raised.

---

## Documented backend gaps (§94)

Nothing on these screens is faked. Where the UI would have needed data the domain does not hold,
the screen says so instead:

1. **Provider names on some clinical records** — added for encounters, admissions, medication
   orders, vitals, notes and consultations; other record types still expose only the provider id
   and therefore do not show a provider column.
2. **Clinician pickers** — there is no user-directory lookup in the EMR, so the surgeon on a
   booking and the consultant on a consultation are entered as user ids (the surgeon defaults to
   the signed-in user). This is a known gap, not a design choice.
3. **The decision-support knowledge base ships empty.** The engine is real; the pharmacology is not
   supplied, because inventing it would be worse than having none. The hospital loads its own rules.

## Completion pass (2026-08-29)

### EMR ↔ Pharmacy: one connected medication pathway (§86)

**What changed.** Prescribing in the EMR was blind: every safety verdict arrived AFTER signing, and
the formulary said nothing until a pharmacist bounced the order. The pathway now runs connected in
both directions:

- **Prescribing preflight** (`GET /emr/medications/prescribing-preflight`): as the prescriber picks
  a medication and types a dose, the form shows — before signing — the decision-support findings
  (interactions, cross-reactivity, dose range, duplicates, same-class), pharmacy's formulary status
  and restrictions, any active shortage with its guidance, and the stocked alternatives. An
  unmapped medication says plainly that pharmacy will queue it unresolved. Advisory, not blocking.
- **One evaluator, two moments.** The checks were extracted into `PrescribingCheckEvaluator`,
  shared by the preflight and the chart-alert handler: what the prescriber saw while typing and
  what landed on the chart can never disagree.
- **MAR knows what pharmacy did.** Every MAR row carries the pharmacy pipeline status and the
  dispensed quantity. Recording a dose pharmacy never dispensed still works — ward stock exists —
  but the confirm dialog says so in capitals, so it happens knowingly. This closes the loop the
  wristband check opened: right patient, right drug, AND actually from pharmacy.
- The rest of the pathway already existed on the pharmacy side (verification queue, dispense with
  stock commit, eMAR reconciliation reading the MAR, ward returns) and is untouched.

**Verification.** PASS — 4 preflight handler tests including the shared-evaluator and
effective-dated-formulary cases.

### Knowledge base loading dock (§61, §62)

Import/export for the decision-support rules: JSON round-trip plus per-section CSV, rows referencing
medications and catalog items by CODE (what a pharmacy spreadsheet actually carries), resolved
server-side, all-or-nothing with row-level errors — half a safety knowledge base is worse than none.
Every load records a batch (file, source, mode, counts, who, when); Replace retires prior content;
retiring a batch switches off exactly the rules it loaded. Rules keep batch provenance so an alert
that fired last March can still say which knowledge it fired from. **The content itself still ships
empty by design** — licensed pharmacology is loaded, never invented.

**Verification.** PASS — 3 import tests (resolution, all-or-nothing, replace + batch retirement).

### Clinician directory (§80)

`GET /emr/reference/lookup-users` serves the same autocomplete shape as every clinical lookup;
`{ kind: 'users' }` was added to `ClinicalLookupSource`. The raw user-id inputs are gone: the
surgeon on a booking (defaults to the signed-in surgeon) and the consultant on an acceptance are
picked by name.

### Critical-care board (§45)

`Ward` gained a structured `CareLevel` (General / HighDependency / IntensiveCare), settable in
Wards & Beds. `/icu-board` shows every occupied ICU/HDU bed with what an intensivist rounds on:
latest observations and HOW STALE they are (the board sorts stalest-first — that is who the round
goes to see), today's fluid balance from I/O records, devices in place, the latest reading of each
assessment instrument, active IV infusions, unacknowledged criticals and alerts. Density over new
capture: everything shown was already being recorded.

### Paediatric growth charts (§46)

`GrowthReferences` stores percentile curves (P3/P15/P50/P85/P97 by sex, measure, age-month) loaded
from the standard the hospital adopts — WHO or national, imported as CSV under Growth References,
validated (crossing percentiles reject the file), superseding per-series on re-import, and **never
hardcoded**: a wrong percentile curve misclassifies every child at once. The Growth chart tab plots
the child's weight/height/BMI from recorded vitals against the loaded curves as an inline SVG; with
no reference loaded it plots the child's own trajectory and says the curves are missing.

**Verification.** PASS — 3 tests (validation, per-series supersession, honest empty-reference chart).

### Physical patient merge (§3)

Detection existed; the merge now does. Request (from the duplicates panel, carrying the match
evidence) → second-person review (nobody approves their own; rejection says why) → explicit
execution. Execution repoints every clinical record in one transaction — tables are discovered from
the EF model (any entity with a Guid PatientId, owned types and audit events excluded), so next
month's clinical domain merges correctly without anyone remembering the merge exists. The duplicate
chart survives deactivated with `MergedIntoPatientId`; the request keeps a per-table receipt of what
moved. AuditEvents are deliberately NOT repointed: they are the append-only record of what actually
happened at the time.

**Verification.** PASS — 6 domain tests + 2 execution tests (records move, receipt written, source
deactivated; unapproved merge refuses).

### PACS seam (§41)

`PacsConfigurations`: one admin-managed row — URL template with `{reference}`, display name,
enabled flag — plus a settings page. The imaging tab renders "Open in <PACS>" for studies whose
external reference is a bare accession number. **The embedded DICOM viewer stays deferred: there is
no PACS in this deployment to integrate with. The seam is the deliverable.**

### Browser QA pass (first one)

The completion pass ended with the first real browser session over the module: local API on a
fresh PostgreSQL (full migration chain from zero), seeded admin, `nx serve`, and the in-app
browser driving the screens with live data. Verified rendering + live API round-trips on: the
dashboard, the critical-care board (QA bed with observations and staleness), the growth tab (SVG
percentile curves from an imported reference), the prescribing preflight (typing a duplicate
medication produced the warning before signing), the ED board, shift handover, patient merges,
growth references, PACS settings, decision support and the theatre list. The EMR→pharmacy intake
was observed live: a prescription written in the chart appeared in the pharmacy queue as
`Received` with the MAR row showing "not yet dispensed".

**One real defect found and fixed**: both PACS frontend call sites used
`/emr/imaging/pacs-configuration`; the controller lives at `/emr/imaging-studies/…`. Exactly the
class of bug only a browser pass catches. QA database and fixtures were dropped afterwards.

## Labour & delivery workspace (2026-08-29, follow-up pass)

**What changed.** The pregnancy tab was an episode register (G/P, EDD, conclude) — labour itself had
nowhere to live. It now carries the full workspace, inside the existing tab, per active pregnancy:

- **Labour record** (`POST /emr/pregnancy-records/{id}/labor`): one active labour per pregnancy,
  opened only under an Active pregnancy; closes by delivery or by explicit cancellation with a
  reason (false labour, transfer) — never silently. Membrane-rupture time is recorded once,
  separately, because ROM-to-delivery duration drives infection risk.
- **Partograph** (`POST …/labor/{id}/observations`): structured examination rows — dilation (0–10),
  descent in fifths, FHR, contractions ×duration, liquor (enum), moulding (0–3), maternal
  pulse/BP/temp — every field range-validated in the domain, and a row must carry at least one
  clinical value. The chart is a two-panel SVG: FHR above, cervical dilation against hours below,
  with the WHO alert line (1 cm/h from the first ≥4 cm examination) and the action line 4 h behind
  it, plus a ROM marker. The lines are the standard WHO chart construct, clearly labelled; they
  colour nothing and block nothing — the midwife reads the chart.
- **Delivery** (`POST …/labor/{id}/delivery`): mode, perineum outcome, placenta, EBL (all
  enums/numbers), and **each newborn as a row** — birth order, sex, outcome, weight, Apgar 1'/5'/10'
  (0–10, a stillbirth cannot carry a positive Apgar), resuscitation flag — so twins are first-class
  data. Recording the delivery closes the labour record and concludes the pregnancy record with a
  generated outcome summary in one transaction.

Tables `emr.LaborRecords` / `LaborObservations` / `DeliveryRecords` / `NewbornRecords`
(migration `LaborAndDelivery`), reusing the existing `emr:pregnancy:read/write` permissions.
14 new tests (8 domain, 6 handler).

## Clinical form designer (2026-08-29, follow-up pass)

**What changed.** Publishing a template version meant hand-typing a JSON array into a textarea —
an admin screen that only a developer could safely use. The Note Templates page now carries a
field **designer**: fields are composed as rows (label, type from the seven the notes tab renders,
required flag, comma-separated choices for Dropdown/Radio), reordered with arrows, optionally
seeded from the active version. Field ids are derived from labels for new fields and preserved for
fields carried over from the previous version, so values line up across versions. The server no
longer accepts any well-formed JSON array: the publish validator enforces the full schema contract
(unique non-empty ids, labels, supported types, ≥2 options where the type needs them) with
row-precise error messages — 8 validator tests. Notes already written keep the immutable version
they were authored under, unchanged.

## Interoperability, early warning and reconciliation compare (2026-08-29, follow-up pass)

**FHIR export: 5 → 11 resource types.** Observation (a vitals set exports as the LOINC-coded
vital-signs panel; a laboratory result with value, unit, interpretation and reference range),
Immunization, Procedure, DiagnosticReport (pathology and imaging), MedicationAdministration
(actioned doses only — a scheduled dose is not an event and refuses to export), DocumentReference,
and `Patient/{id}/summary`: one Bundle assembling patient, recent encounters, diagnoses,
allergies, medication orders, immunizations, procedures, latest vitals and recent labs. The
bundle reuses the single-resource queries, so every underlying read permission still gates it.
The FHIR tab offers the bundle as its first action.

**Early-warning score over loaded bands.** The same discipline as growth references: the adopted
standard (NEWS2 or national) is imported under Early Warning Bands as CSV — numeric parameters
band on ranges, consciousness bands on the hospital's own recorded level text — and until a
standard is loaded, no score is shown anywhere. The calculator reports what it could not score
("RespiratoryRate (not recorded)") instead of silently zeroing, because an understated score is
how deterioration hides. Latest score + trend on the vitals tab; a score chip per bed on the
critical-care board.

**Medication reconciliation: the compare view.** Home/prior medication against active inpatient
orders, matched by name, side by side — home-only rows with no recorded decision are highlighted
as exactly the rows reconciliation exists to catch. Built entirely over data the tab already
loads; each row's Reconcile button prefills the existing decision form.

## Visual design pass + sidebar scroll fix (2026-08-30)

**Sidebar**: a long menu now scrolls inside itself (sticky, `max-height: 100vh`,
`overflow-y: auto`) instead of stretching the page — fixed in the shared shell, so every module
benefits.

**EMR design layer**: an appended, token-driven restyle of the existing blocks — tinted app canvas
behind elevated white cards, a brand gradient line across the header with the module name as a
pill, section cards with an accent bar before each heading and hover elevation, a patient banner
with stronger name hierarchy and monospace MRN/blood chips on a soft gradient card, chart tabs as
solid-primary pills, dashboard stat tiles with gradient numerals and hover lift, dense tables with
sticky uppercase headers and row hover, board cards sharing the elevated-card language, thin
scrollbars. New tokens: card shadows, canvas tint, primary-soft wash; Segoe UI Variable preferred
on Windows 11 clients.

**Bug found by the visual pass**: the patient-search page crashed (NG01352 — `ngModel` inside the
search `<form>` without `standalone`); fixed with `[ngModelOptions]="{standalone: true}"`.

## Full Arabic/English translation (2026-08-30)

**What changed.** The EMR now switches live between English and Arabic (with RTL) like the other
modules: `public/i18n/{en,ar}.json` catalogs (1,114 keys each, Arabic fully authored), the shared
language toggle drives it, and a converter script swept every structured template pattern —
section headings, page titles, table headers, buttons (including toggle ternaries and
actionLabels), form labels, placeholders, empty states and hint paragraphs — into ngx-translate
keys shared by identical text. Labels that live in code (module nav, nav groups, the 46 chart
tab/group labels, dashboard tiles) translate at render through a deterministic label→key helper
with an English fallback, so a missing entry can never leak a raw key onto a screen.

**Still English by design/for later**: interpolation-mixed sentences ("Loaded {{n}} rule(s) …"),
code-side select option arrays, and enum/status data values (status badges show the recorded
value). These are a follow-up layer, not blockers — the working UI reads Arabic end to end.

## Patient form: structured everywhere it can be (2026-08-31)

**What changed.** The registration/demographics screen keeps free text only for genuinely textual
identity data (names, national ID, passport, email, address detail): sex and gender are ONE field
now, restricted to Male/Female (a legacy Unknown/Other loads unset and must be picked; the stored
gender mirrors the chosen sex); every phone field (primary, secondary, emergency contact,
guardian) is a structured pair — a searchable country-code autocomplete over the full ISO country
list (bilingual names) beside the local number, stored/parsed as one international string with
longest-dial-prefix matching; city moved from a free-text box to the existing city-catalog
autocomplete; country became a searchable bilingual country autocomplete. New shared pieces:
`shared/countries.ts` (ISO 3166 + dialling codes, EN/AR) and the `PhoneInputComponent` CVA.

## Still open

1. **Embedded DICOM viewing** — deferred as above; the seam is configured, the viewer needs a PACS.
2. ~~Obstetrics remains a pregnancy record~~ — **closed 2026-08-29**: partograph, labour record and
   delivery/newborn capture shipped (see above). Antenatal-visit documentation continues to use the
   common Encounter/Assessment/ClinicalNote entities by design (spec §67 blueprint).
3. **Decision-support and growth-reference CONTENT** — the hospital loads its licensed/adopted
   data; both engines are complete and empty, and both screens say so.
4. **§108+ of the specification has not been received** — recorded in the tracker as pending, not
   invented.
