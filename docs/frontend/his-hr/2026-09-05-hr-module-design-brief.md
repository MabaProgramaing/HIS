# GreenLand HIS — HR Module Design Brief

*Prepared as an input document for AI design tools (e.g. Google Stitch). Describes every screen in the HR module: what it does, what it shows, and how it's currently structured — so a designer or design tool can propose a new visual design without needing to read the code.*

## 1. What this is

GreenLand HIS is a multi-module hospital information system (records/EMR, billing, pharmacy, lab, inventory, workflow, and HR — all one product, switched between via a launcher). This document covers **only the HR module**: full hospital HR — from hiring through payroll, credentialing, performance, leave, and employee relations — plus **Employee Self-Service (ESS)** and **Manager Self-Service (MSS)**, which are the two screens ordinary staff and line managers actually use day to day; everything else (~90 screens) is used by HR administrators and specialized HR roles.

**Users / personas:**
- **HR Officer / HR Manager / specialized HR roles** (Recruiter, Payroll Officer, Credentialing Officer, etc.) — full admin access to the ~90 management screens listed below, scoped by role/permission.
- **Employee** — sees only "My Self-Service (ESS)" + Notifications in the sidebar. No access to admin screens.
- **Manager** — sees ESS (their own employee record) **and** "Manager Self-Service (MSS)" (their direct reports + approvals). Still no access to the admin screens unless they also hold an HR role.

**Platform facts relevant to design:**
- Web app, both **English (LTR) and Arabic (RTL)** — the design must mirror cleanly, not just flip text direction.
- Runs inside a fixed **left sidebar (dark, collapsible grouped sections) + light content area** app shell shared across all HIS modules.
- Every bilingual data field (Arabic name, etc.) is a distinct labeled input next to its English counterpart — never a single toggle.
- Structured-data-first: almost nothing is free text. Types, statuses, categories are all pickers (searchable dropdowns) bound to admin-managed reference tables, not typed text.

## 2. Current design system (a starting point, not a constraint)

- **Palette:** teal/green primary (`#0f766e` family), near-white canvas, dark near-black sidebar "chrome." Status colors: green = success, amber = warning, red = danger, blue = info, grey = neutral — shown as small colored pill badges on every status column (Pending/Approved/Active/Rejected/etc).
- **Typography:** system font stack, no custom webfont.
- **Shell:** dark sidebar with collapsible grouped sections (icon + label per link, active item highlighted), light content pane, simple top bar (language switch, username, log out).
- **List screens** ("master-data-page" pattern): header (title + primary "+ New X" action) → optional filter row (search box + 1-3 dropdown filters) → data table (status badges, click-row-to-open) → pager.
- **Create/edit:** short forms (≲10 plain fields, no repeatable structure) open as a **centered modal dialog** over the list. Longer/complex forms (many fields, repeatable line-items, file upload, multi-step approval chains, version history) are their own full page instead.
- **Detail pages:** a record's full page stacks several **card panels** (e.g. Personal Info, Contact Info, then record-specific panels like "Transfer" or "Access Management"), each an independently-submittable mini-form.
- **"Eval-page" pattern:** used heavily for approval-style workflows (Overtime, On-Call, Call-Back, Absences, Shift Marketplace) — a create-request form card beside an expandable list of existing requests, each row expanding to show approve/reject/record-outcome actions inline.
- **Tabs:** used heavily for screens that bundle several related sub-views. Currently a plain underline tab strip on most screens; ESS/MSS have upgraded to icon-led pill tabs with a hero header above them.
- **Dashboards/reports:** filter row (facility, org unit, date range) → either a grid of KPI stat cards, or one/more data tables; a few (Executive HR, Job Descriptions) have an "AI-assisted" generate button producing narrative text.
- **Empty/loading states:** simple muted one-line text today ("No employees found.") — a clear opportunity for the redesign to do more here.

## 3. ESS — My Self-Service (the screen every employee opens)

Single page, **18 tabs** (icon + label pill tabs, horizontally scrollable), each tab lazy-loads its own data. A **hero header** sits above the tabs: gradient banner with the employee's avatar-initials, name, job title, employment-status badge, manager name, hire date, and two live stat tiles (leave balance remaining, FTE).

Tabs, each a two-column card grid (form/filter card on the left, results table on the right, unless noted):
1. **My Profile** — read-only identity card (employee #, name, position, manager, hire date) + an editable Contact Information form (phone, mobile, emails, address).
2. **Documents & Contracts** — filterable table of uploaded documents (type, number, expiry, verification status) + a separate contracts table (number, type, dates, status).
3. **Attendance** — date-range attendance record table (date, shift, check-in/out, worked/late minutes) + a "submit a correction" form and a table of past correction requests.
4. **Roster & Shifts** — current roster period picker, "my shifts" table, an "open shifts" table with a Claim button, and a shift-swap request form + my-swaps table.
5. **Leave** — leave balances table (type/year/remaining) + a leave request form (type, dates, half-day toggle, reason) + a paginated, status-filterable "my requests" table with a Cancel action on pending ones.
6. **Overtime** — request form (type, date, hours, reason) + my-requests table.
7. **Resignation** — one resignation request form (last working date, reason) + history table with HR's decision comments.
8. **Payslips** — a single wide table of the employee's own payslips (gross, deductions, net pay, status).
9. **Benefits & Dependents** — two tables: my benefit enrollments, and my registered dependents.
10. **Loans** — status-filterable table of the employee's loans (type, principal, balance, status).
11. **Expense Claims** — "new claim" form + "add line to claim" form (repeatable line items) + status-filterable paginated claims table with a Submit action on drafts.
12. **Training** — status-filterable table of training/course enrollments (course, dates, score, status).
13. **Credentials** — table of the employee's own professional credentials (category, number, issuer, expiry, status).
14. **Goals** — table of assigned performance goals (description, due date, progress %, status).
15. **Performance Reviews** — a conditional "submit my self-assessment" form (four 1-5 scores + comments) appears only when one is due, above the reviews history table.
16. **Letters** — table of HR-generated letters issued to the employee (number, type, date).
17. **My Surveys** — table of open surveys to respond to; selecting one renders a dynamic question form (rating-1-5 / yes-no / free-text question types).
18. **My Tickets** — "log a ticket" form (category, priority, subject, description) + a selected-ticket detail thread (comments) + a paginated my-tickets table.

## 4. MSS — Manager Self-Service (the screen every line manager opens)

Same visual family as ESS: a hero header (gradient banner, "Manager Self-Service" title, two live stat tiles — team size, and a **pending-approvals count that turns amber when > 0**), then **13 icon-led tabs**, most rendering a single full-width table (not two-column) since these are team-wide views:

1. **Team Profile** — table of every direct report (number, name, position, status).
2. **Team Attendance** — date-range picker + team attendance table (employee, date, check-in/out, late minutes).
3. **Team Roster** — period picker + team roster entries table (employee, date, shift).
4. **Approvals** — the action-oriented tab: four small panels — Pending Leave (with a required rejection-reason field + Approve/Reject per row), Pending Overtime, Pending Attendance Corrections, Pending Shift Swaps. The tab itself carries a live red count badge.
5. **Team Documents** — table of team members' documents (employee, type, expiry, verification status).
6. **Team Probation** — table of team members currently on probation (start/end dates, status).
7. **Team Performance** — table of team performance reviews (cycle, overall score, status).
8. **Team Goals** — table of team members' goals (description, due date, progress, status).
9. **Training Compliance** — one row per team member, listing each required course's compliance status inline.
10. **Credential Expiry** — a "days ahead" filter + table of team members' credentials expiring soon.
11. **Headcount & Cost** — a period picker feeding two side-by-side tables: headcount-by-org-unit (current/required/vacancies) and cost-by-org-unit (salary cost, total cost).
12. **Open Requisitions** — status-filterable table of the team's open recruitment requisitions (number, position, vacancies, filled, status).
13. **Salary Reviews** — table of pending compensation-change requests for the team (employee, change type, current/proposed salary, status).

## 5. Admin screens, by sidebar section

*Every screen an HR admin/specialist can see, grouped exactly as they appear in the sidebar. Type legend: **List+dialog** = table with a quick-create/edit popup; **List+page** = table that routes to a full edit page; **Detail** = a record's own multi-panel page; **Tabbed** = one screen bundling several sub-views as tabs; **Dashboard/Report** = filters + KPI cards and/or tables.*

### Organization

- **Organizations** — List+dialog. Table: code, name, legal name, country, status. Dialog: code, name (EN/AR), legal name, country.
- **Facilities** — List+dialog (create) / List+page (edit). Table: code, name, organization, type, city, status. Fields: name (EN/AR), country, city, address, timezone, currency, type.
- **Org Units** — List+dialog (create) / List+page (edit). Table: code, name, type, parent unit, cost center, status. Fields: name (EN/AR), type, cost center, parent unit + effective date.
- **Staff Directory** — Read-only List. Columns: employee #, name, job title, department, facility, work email. Search/filter only, no edit.
- **Request Types** — List+dialog. Table: code, name, allowed initiator, requires-attachment flag, status.
- **Cost Centers** — List+dialog. Table: code, name, facility, status.
- **Multi-Hospital Settings** — Tabbed (3): Bank Accounts (facility, bank, account #, IBAN, status), Numbering Sequences (facility, type, prefix, next value, padding, status), End-of-Service Policies (facility, days/year, effective-from, status). Each tab: table + dialog.
- **Bulk Import** — Tabbed utility (3): Employees / Leave Balances / Contracts. Each: file upload + import action → per-row results table (row #, status, message).
- **Record Retention & Legal Holds** — Tabbed (3): Retention Policies (category, facility, retention years, effective-from, status), Legal Holds (employee, reason, case ref, placed-at, status — place/release actions), Compliance Review (employee, last working date, retention years, retention-expires-on).

### Workforce

- **Job Master Data** — Tabbed (2): Job Families and Job Grades, each code/name(EN/AR)/status — table + dialog.
- **Jobs** — List+page. Table: code, name, family, grade, risk classification, status. Form: code, name (EN/AR), family, grade, risk classification, function/category/level/career level, min. experience, plus long-text areas (qualifications, education, skills, description, responsibilities, working conditions, physical requirements).
- **Workforce Plan** — Read-only List. Columns: job, org unit, facility, approved headcount, filled headcount, effective-from, status.
- **Positions** — List+page. Table: code, job, org unit, FTE, employment type, status. Form: code, facility→org unit cascading, job, employment type, FTE, cost center, job grade, budgeted salary, reporting position, functional manager position, temporary/acting/budgeted checkboxes.
- **Employees** — List + Hire (full page) + Rehire (full page) + Detail. List: employee #, name, position, job, manager, status. Hire form sections: Identification (# , gender, names, DOB, nationality, IDs, marital status), Contact, Employment (hire date, type, facility→org unit→vacant position cascade, FTE, manager). Detail page: header (name/position/status + deactivate/rehire actions), duplicate-check panel, Personal Info form, Contact form, Account section, Transfer (position/org-unit change) form, Employment Status, Access section.
- **Work Authorizations** — List+page. Table: employee, type, document #, issuing authority, sponsor, expiration, version, status. Form: document #, authority, sponsor, issue/expiration dates, notes.

### Employment Lifecycle

- **Contracts** — List+page (multi-mode: create/renew/terminate on one form). Table: contract #, employee, type, version, start, end, status. Fields: contract #, start/end, probation months, notice period, work hours/week, base salary, allowances, currency + conditional renewal block (new #, dates, salary) + termination block (date, reason, signatures).
- **Onboarding** — Tabbed (2): Templates (name, scope, task count, status — table+dialog, edit → full page with a repeatable task list: name, owner role, due days, evidence, description) and Employee Checklists (employee, template, progress, status). Instance detail: per-task completion tracking.
- **Probation** — List+detail. List: employee, start, current end, extension count, status. Detail: header + Review History table + a "record review" (evaluate/extend/confirm/terminate) form.
- **Documents** — List. Columns: employee, type, file, version, expiry, verification status. Upload + verify workflow.
- **Policy Documents** — List. Columns: title, category, file, status. Upload/publish company policies.
- **Letters** — Tabbed (2): Templates (code, name, type, status) and Generated Letters (per-employee issued instances).
- **Offboarding** — List+detail. List: employee, reason, last working date, status. Detail: case header + a clearance-checklist table (area, status, notes, actions) for department sign-offs.
- **Resignation Requests** — List with inline approve/reject. Columns: employee, last working date, reason, status, decision comments.

### Recruitment

- **Requisitions** — List+page (with approval actions). Table: requisition #, position, type, hiring manager, priority, vacancies, status. Form: justification, vacancy count, required hire date, budget, expected salary range, approval-comments field.
- **Candidates** — List+page. Table: candidate #, name, email, source, specialty, status. Form: status bar (blacklist action), duplicate-check panel, Personal Info, professional info (current/expected salary, notice period, availability, specialty, skills summary), repeatable Education entries, repeatable Employment History entries.
- **Pipeline** — List + Comparison tool + Detail. List: application #, candidate, requisition, stage, applied date. Comparison: side-by-side scorecard grid (interviews, scorecards, technical/behavioral/clinical scores, recommend counts). Detail: tabbed (Overview, Interviews, Offers, Pre-employment).

### Credentialing

- **Credentials** — List+page. List has a compliance-gap table (required credential, compliant flag, gap reason) above the main list (employee, category, number, issuer, expiry, version, status). Form: lifecycle bar (submit/suspend/revoke/reinstate/renew), verification section, credential fields.
- **Privileging** — Tabbed (2): Catalog (code, name, specialty, status) and Requests (employee, privilege, type, status, stage) + a request-detail approval page.
- **Committees** — List+detail. Detail: committee header + Members table (employee, role, status) + Meetings table (scheduled at, status, quorum) + a meeting-detail (agenda/minutes) page.
- **OPPE** / **FPPE** — Eval-page pattern: create-evaluation form beside an expandable list of past evaluations (professional practice evaluation).
- **Job Descriptions** — Job-scoped form + list. Form: purpose, duties, responsibilities, authorities, reporting relationships, required education/experience/skills/certifications/competencies, KPIs, physical requirements, working conditions, risk exposure — plus an **AI-assisted draft** button. Below: versioned list (expandable rows) with activate + employee-acknowledgement actions.
- **Competencies** — Tabbed (3): Catalog (code, name, type, status), Positions (competency-to-position mapping with mandatory flag + required level), Assessments (competency, status, achieved level, last assessed, expiry).

### Attendance & Time

- **Shifts** — Tabbed (2): Templates (code, name, facility, hours, status) and Assignments (shift, effective from/to, employee).
- **Public Holidays** — List. Columns: date, name, facility, type, status.
- **Biometric Devices** — List. Columns: serial, name, facility, org unit, type, vendor, status, last sync.
- **Attendance** — Tabbed (3): Records (employee, date, shift, check-in/out, worked/late/overtime, flags), Raw (employee, timestamp, punch type, source, device, location), Backlog (unmatched punches — actions).
- **Attendance Adjustments** — List+detail (approval workflow). List: employee, date, type, status, stage.
- **Attendance Periods** — List+detail. List: facility, start, end, status. Detail: header + per-employee exceptions table.

### Rostering

- **Roster Requirements** — Tabbed (3): Requirements (org unit, shift, job, day, min count, status), Policies (facility, min rest hours, max consecutive days, status), Calendar (facility, weekend days, status). Table + dialog each.
- **Roster Periods** — List+detail. Detail: period header + a roster-entries schedule table (date, shift, employee, notes, actions).
- **Shift Marketplace** — Eval-page pattern. Create form: period → type (swap/give-away/pickup) → requester entry → target employee/entry → reason. List: expandable requests with approve/reject/cancel + decider comments.
- **On-Call** — Eval-page pattern. Create form: employee, facility→org unit, type, scheduled start/end, priority, backup. List: date-filtered expandable assignments with activation sub-records (call/response/arrival times, duration, allowance).
- **Call-Back** — Eval-page pattern. Create form: employee, called-by, call time, reason. List: expandable events with attendance recording + approve/reject.
- **Overtime** — Eval-page pattern. Create form: employee, requested-by, type, date, hours, reason. List: expandable requests, approve/reject (pending) + validate-actual-hours (approved).

### Leave & Absence

- **Leave Configuration** — Tabbed (2): Leave Types (code, name, paid flag, late-deduction flag, status) and Policies (leave type, effective-from, scope, entitlement, accrual, approval, status).
- **Leave Requests** — List+detail. List: employee, leave type, date range, days, status, stage.
- **Leave Balances** — List with drill-down. Employee balance summary; expandable ledger per employee/type (date, type, amount, reference, notes).
- **Absences** — Eval-page-like. "Run Reconciliation" card (employee + date range) + Records card (employee/type filters, expandable absence records with reclassify + escalate actions).

### Payroll

- **Payroll Components** — List. Columns: code, name, type, calculation, scope, status.
- **Payroll Runs** — List+detail. Detail: run header + per-employee results table (gross, deductions, net, status).
- **Payslips** — List+detail. Detail: per-employee payslip + a components table (component, type, amount).
- **Bank Payments** — List+detail. Detail: batch header + per-employee lines table (amount, bank account, status, actions).
- **Accounting** — Tabbed (2): GL Mappings (applies-to, cost center, account, status) and Journal Entries (run, batch, status, posted/exported-at, totals — drill-down to per-line debit/credit).

### Compensation & Benefits

- **Salary Structures** — Nested-table master data: grade bands (facility, min/mid/max, status), each expandable to a steps table (step, amount, status).
- **Compensation Requests** — List+detail (approval workflow). List: employee, type, current/proposed value, effective date, status.
- **Dependents** — List. Columns: name, relationship, date of birth, national ID, status.
- **Benefits** — Tabbed (2): Plans (code, name, type, employer/employee cost, status) and Enrollments (plan, dependent, effective date, status).
- **Insurance** — Tabbed (3): Providers, Plans (coverage), Enrollments (coverage, start, card #, dependents, status).
- **Loans** — List+detail. Detail: single loan with repayment schedule/status.
- **Expense Claims** — List+detail. Detail: claim header + repeatable line-items table (category, amount, currency, description).

### Performance & Talent

- **Review Cycles** — List. Columns: name, period, weights, status.
- **Performance Reviews** — List+detail. List: employee, cycle, type, period, overall score, status. Detail: full rating breakdown.
- **Goals** — List+detail. Detail: goal with check-ins/progress history.
- **Calibration** — List+detail. Detail: session header + adjustments table (review, original/adjusted score, reason).
- **Improvement Plans** — List+detail. Detail: header + milestones table (description, target date, status).
- **Training** — Tabbed (3): Courses (code, name, category, mandatory flag, status), Sessions (course, mode, period, enrolled count, status — drill-down to attendee list), Compliance (employee, course, last completed, expires + rollup).
- **Employee Surveys** — List + full create page + detail/results. Form: title, opens/closes dates, repeatable questions (text + type). Detail: per-question response/aggregate table.
- **Career Development** — List+detail. Detail: plan header + development-activities table + competency-gap table (mandatory, employee status, required/achieved level, gap).
- **Succession Plans** — List+detail. Detail: plan header + successor-candidates table (employee, readiness, potential, retention risk, actions).
- **Talent Pool** — List. Columns: employee, position, readiness, potential, retention risk, development needs.
- **Promotions** — Form + history list. History: employee, new position, effective from/to, reason.

### Employee Relations & Health

- **Disciplinary Cases** — List+detail. Detail: case header + actions-taken table (type, description, status).
- **Grievances** — List+detail. Detail: single case with investigation/resolution fields.
- **Occupational Health** — Tabbed list (All / Due). Columns: employee, type, scheduled date, status, fitness result, actions.
- **Vaccinations** — Tabbed list (All / Expiring). Columns: employee, vaccine, dose, administered date, titer result, immunity, booster due, actions.
- **Exposure Incidents** — List+detail. Detail: case header + post-exposure testing table (type, date, result).
- **Safety Incidents** — List+detail. Detail: incident case with corrective-action tracking.

### Workforce Planning & Analytics

- **Staffing Standards** — List+dialog. Table: job, org unit, metric type, units-per-staff, effective dates, status.
- **Workload Assessments** — List + full form + detail. Form: org unit, period start/end, notes. Detail (required staffing): computed table — job, metric type/value, units-per-staff, required vs current headcount, shortfall/surplus.
- **Workforce Planning** — Tabbed dashboard (2): Summary (large table — org unit/facility, current & required HC/FTE, vacancies, turnover %, absence %, OT hours/cost, retirement-risk HC, labor cost) and Scenarios (what-if table — assumed attrition, planned headcount change, projected headcount & cost).
- **Workforce Operations** — Dashboard, 3 stacked sections: Coverage (required/current HC, vacancies), Active On-Call (employee, type, priority, backup, until), Unresolved Punches.
- **Workforce Costing** — Report. One wide per-org-unit cost table (cost center, salary, overtime, allowance, insurance, employer contribution, benefit, training, total).
- **Employee / Workforce / Credentialing / Attendance / Roster / Leave / Payroll / Performance / Training Reports** (9 pages under `/reports/*`) — near-identical report shell: report-type dropdown (drives result columns), facility filter, conditional org-unit filter, date-range filter, then a generic dynamic report table + CSV export.
- **Dashboard: Executive HR** — Facility + period filters → grid of ~14 KPI stat cards (headcount, FTE, vacancy/turnover/retention/absenteeism rates, OT hours/cost, labor/payroll cost, open requisitions, training compliance %, avg performance rating, credential compliance %) + an **AI-generated narrative summary** button.
- **Dashboard: Clinical Workforce** — Facility headcount/FTE table + org-unit staffing-gap table + job-mix table.
- **Dashboard: Payroll** — Cost-by-org-unit table, cost-by-cost-center table, recent payroll runs table.
- **Dashboard: Compliance** — Filter + stat-card layout (expiring credentials/training/documents).
- **Compliance Exceptions** — List. Columns: requirement, approver, start, expiration, status.
- **HR Calendar** — List (calendar-of-events). Columns: date, end date, category, title, facility.
- **Predictive Analytics** — Dashboard, 3 stacked sections: Turnover/Attrition Risk (tenure, absence days, risk score), Understaffing Risk (required/current, gap), Payroll Anomalies (latest total vs trailing average, deviation).
- **KPI Dictionary** — List (reference). Columns: KPI name, formula.
- **Integration Hub** — List (event/webhook log). Columns: occurred-at, event type, route, status, retries, correlation ID.

### HR Service Desk

- **Tickets** — List+detail. List: ticket #, employee, category, priority, subject, due-by, agent, status. Detail: conversation/resolution thread.
- **Employee Assets** — List. Columns: employee, type, asset, serial, issued date, condition, status (issue/return equipment tracking).

### Automation

- **Business Rules** *(permission-gated)* — List+page. Table: key, name, category, priority, effective dates, status. Form: key, name, category, priority, effective dates, condition (field + value), action (type + value) — a simple rule-builder.

## 6. What we want from the redesign

- Keep the **information architecture exactly as-is** (same sidebar groups, same screens) — this is a redesign of the visual language, not the product structure.
- The **ESS/MSS hero-header + icon-tab + colored-status-badge** treatment (section 3-4) is already built and should be treated as the **flagship look** the rest of the module's day-to-day screens should feel related to.
- The ~90 admin screens are overwhelmingly **list → table → dialog/detail** and **create-form-beside-request-list** (eval-page) patterns — a strong, reusable design for those two shapes will cover most of the module in one pass.
- Dashboards/reports (section on Workforce Planning & Analytics) are the least visually developed area today (plain stat cards, plain tables) — an area worth real design attention.
- Must hold up in **both English/LTR and Arabic/RTL**, and in both light and a future dark theme (tokens already exist for both).
