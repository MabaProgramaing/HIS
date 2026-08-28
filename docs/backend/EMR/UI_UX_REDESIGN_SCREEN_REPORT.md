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

## Still open

1. **No PACS image viewer.** A radiology report can carry an external image reference, shown as a
   link. An embedded viewer needs a PACS to talk to; there is none to integrate with here, so this
   cannot be built rather than has not been.
2. **Specialty workspaces are still thin.** No ICU workspace, no paediatric growth charts, and
   obstetrics remains a pregnancy record. Weight-based dosing is now partly covered by the dose
   rules. Growth charts additionally need percentile reference data, which is the same
   load-your-own-reference shape as the decision-support rules.
3. **No browser QA pass.** Verification has been build, lint, unit tests, route checks, endpoint
   registration and bundle inspection. No pass has driven the redesigned screens with real data in
   a real browser session.
