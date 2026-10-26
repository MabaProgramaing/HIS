using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Idempotent, runs on every startup in every environment (not just Development) so the fixed
/// permission catalog, the Administrator role, and — only while the AppUsers table is empty — a
/// bootstrap admin account always exist before anyone can log in.
/// </summary>
public static class IdentitySeeder
{
    private static readonly (string Code, string Description)[] ModulePermissions =
    [
        ("module:shell", "Open the Al-Rahma HIS application launcher."),
        ("module:emr", "Open the Electronic Medical Records module."),
        ("module:billing", "Open the Billing module."),
        ("module:hr", "Open the HR module."),
        ("module:inventory", "Open the Inventory module."),
        ("module:lab", "Open the Lab module."),
        ("module:pharmacy", "Open the Pharmacy module."),
        ("module:workflow", "Open the Workflow module.")
    ];

    private static readonly (string Code, string Description)[] WorkflowPermissions =
    [
        ("workflow:definitions:read", "View workflow definitions, versions and validation results."),
        ("workflow:definitions:manage", "Create workflow definitions and edit draft versions."),
        ("workflow:definitions:publish", "Publish or deprecate workflow definition versions."),
        ("workflow:instances:read", "View workflow instances, their steps, tasks and timeline."),
        ("workflow:instances:start", "Start workflow instances for published definitions."),
        ("workflow:instances:cancel", "Administratively cancel a running workflow instance."),
        ("workflow:tasks:read", "View own workflow tasks and approvals in the unified inbox."),
        ("workflow:tasks:act", "Decide approvals and complete human tasks assigned to you."),
        ("workflow:tasks:reassign", "Reassign open workflow tasks to another user."),
        ("workflow:delegations:manage", "Create and revoke own workflow delegations."),
        ("workflow:notifications:read", "View and mark own in-app workflow notifications."),
        ("workflow:templates:manage", "Manage and publish notification templates.")
    ];

    private static readonly (string Code, string Description)[] AdminPermissions =
    [
        ("admin:users:create", "Create app user accounts."),
        ("admin:users:read", "View app user accounts."),
        ("admin:users:update", "Edit app user profiles and activate/deactivate accounts."),
        ("admin:roles:create", "Create roles."),
        ("admin:roles:read", "View roles."),
        ("admin:roles:update", "Edit role name, description, and permissions."),
        ("admin:roles:delete", "Delete roles."),
        ("admin:roles:assign", "Assign or remove roles on a user."),
        ("admin:audit:read", "Read the security audit trail.")
    ];

    // The building map is shared by every module that needs to find a room (EMR, Inventory, ...), so
    // it is its own code rather than an EMR one: holding it shows floors, rooms, their use and the plan
    // images. Bed status on the map additionally needs emr:adt:read.
    private static readonly (string Code, string Description)[] FacilityPermissions =
    [
        ("facility:map:read", "View the hospital building map: floors, rooms, their use and the floor plans."),
    ];

    internal static readonly (string Code, string Description)[] EmrPermissions =
    [
        ("emr:reference-data:read", "Use clinical reference lookups (autocomplete) in EMR forms."),
        ("emr:reference-data:manage", "Administer clinical catalogs and definition masters."),
        ("emr:adt:read", "View wards, rooms, beds, admissions and transfers."),
        ("emr:adt:write", "Admit, transfer and discharge patients."),
        ("emr:adt:manage", "Administer the ward/room/bed structure."),
        ("emr:mar:read", "View the medication administration record."),
        ("emr:mar:write", "Schedule and record medication administrations."),
        ("emr:procedures:read", "View procedure records."),
        ("emr:procedures:write", "Record performed procedures."),
        ("emr:immunizations:read", "View immunizations."),
        ("emr:immunizations:write", "Record immunizations."),
        ("emr:devices:read", "View patient devices and implants."),
        ("emr:devices:write", "Record patient devices and removals."),
        ("emr:consents:read", "View patient consents."),
        ("emr:consents:write", "Capture and withdraw patient consents."),
        ("emr:follow-ups:read", "View follow-ups."),
        ("emr:follow-ups:write", "Create and progress follow-ups."),
        ("emr:nursing-tasks:read", "View nursing tasks on a patient's chart and a ward's worklist."),
        ("emr:nursing-tasks:write", "Create nursing tasks, take them, and complete or cancel them."),
        ("emr:nursing-tasks:supervise", "Take charge of a ward, assign its nursing tasks to others, receive escalations of late tasks, and set each task type's escalation grace period."),
        ("emr:outcome-measures:read", "View a patient's rehabilitation outcome measures (FIM, Berg, Barthel, TUG) and their change over an admission."),
        ("emr:outcome-measures:write", "Record rehabilitation outcome measures and mark a wrong one entered in error."),
        ("emr:physio-assessments:read", "View a patient's physiotherapy assessments: pain on the body chart, history, objective examination, goals and plan."),
        ("emr:physio-assessments:write", "Write, sign and reassess physiotherapy assessments, and mark a wrong one entered in error."),
        ("emr:outcome-measures:manage", "Switch outcome instruments on or off for the hospital (FIM stays off until its licence is confirmed)."),
        ("emr:appointments:read", "View clinic appointments, the day board and free slots."),
        ("emr:appointments:write", "Book, move, check in, cancel and close clinic appointments."),
        ("emr:clinic-schedules:manage", "Set the weekly clinic sessions (provider, department, hours, slot length) appointments are booked into."),
        ("emr:queue:read", "View the clinic waiting queues and the waiting-room display."),
        ("emr:queue:write", "Add walk-ins, call, skip, start and finish patients in the clinic queues."),
        ("emr:appointment-reminders:manage", "Turn patient appointment reminders on or off and set their channels, timing and wording."),
        ("emr:discharge:read", "View discharge summaries."),
        ("emr:discharge:write", "Prepare and finalize discharge summaries."),
        ("emr:order-sets:manage", "Author, publish and retire clinical order sets."),
        ("emr:surgery:read", "View surgical cases and operative reports."),
        ("emr:surgery:write", "Book and document surgical cases."),
        ("emr:surgery:sign", "Sign operative reports."),
        ("emr:anaesthesia:read", "View anaesthesia records."),
        ("emr:anaesthesia:write", "Record and complete anaesthesia records."),
        ("emr:triage:read", "View triage assessments and the emergency department board."),
        ("emr:triage:write", "Record triage assessments."),
        ("emr:handover:read", "View the nursing handover board."),
        ("emr:handover:write", "Give and acknowledge nursing shift handovers."),
        ("emr:audit:read", "Read who has accessed a patient's chart."),
        ("emr:record-corrections:read", "View requests to correct signed records."),
        ("emr:record-corrections:write", "Request a correction to a signed record."),
        ("emr:record-corrections:review", "Approve or reject record-correction requests."),
        ("emr:decision-support:read", "View the clinical decision-support rule base."),
        ("emr:decision-support:manage", "Author and retire clinical decision-support rules."),
        ("emr:patient-merge:read", "View patient merge requests."),
        ("emr:patient-merge:request", "Request the merge of duplicate patient charts."),
        ("emr:patient-merge:review", "Approve or reject patient merge requests."),
        ("emr:patient-merge:execute", "Execute an approved patient merge."),
        ("emr:patients:read", "View patient demographics and search patients."),
        ("emr:patients:restricted:read", "Open the chart of a patient classified Sensitive or Restricted, and see their details in patient search and the command palette -- a separate tier from the blanket emr:patients:read (HIS-149). Without it those patients still appear, redacted, rather than vanishing from search."),
        ("emr:patients:write", "Create and update patient demographics."),
        ("emr:encounters:read", "View clinical encounters."),
        ("emr:encounters:write", "Open, complete, and cancel clinical encounters."),
        ("emr:problems:read", "View the patient problem list."),
        ("emr:problems:write", "Add problems and update problem status."),
        ("emr:diagnoses:read", "View diagnoses."),
        ("emr:diagnoses:write", "Add diagnoses and update diagnosis status."),
        ("emr:history:read", "View past medical, family, and social history."),
        ("emr:history:write", "Add past medical, family, and social history entries."),
        ("emr:timeline:read", "View the longitudinal patient clinical timeline."),
        ("emr:anatomical-findings:read", "View anatomical findings and the interactive body map."),
        ("emr:anatomical-findings:write", "Record anatomical findings, update their status, and annotate the body map."),
        ("emr:clinical-note-templates:read", "View clinical note templates and their published field definitions."),
        ("emr:clinical-note-templates:write", "Create clinical note templates and publish new field-definition versions."),
        ("emr:clinical-notes:read", "View clinical notes."),
        ("emr:clinical-notes:write", "Draft, update, complete, and amend clinical notes."),
        ("emr:clinical-notes:sign", "Sign, cosign, and mark clinical notes entered in error -- a distinct, higher-trust grant from routine drafting."),
        ("emr:allergies:read", "View patient allergies and intolerances."),
        ("emr:allergies:write", "Record allergies and update their clinical status."),
        ("emr:vitals:read", "View patient vital signs."),
        ("emr:vitals:write", "Record and correct vital signs readings."),
        ("emr:assessments:read", "View patient clinical assessments."),
        ("emr:assessments:write", "Record and update clinical assessments."),
        ("emr:orders:read", "View clinical orders."),
        ("emr:orders:write", "Place clinical orders and update their status."),
        ("emr:lab-results:read", "View laboratory results."),
        ("emr:lab-results:write", "Record, verify, correct, and acknowledge laboratory results."),
        ("emr:imaging:read", "View imaging studies and reports."),
        ("emr:imaging:write", "Record imaging studies and their reports."),
        ("emr:pathology:read", "View pathology reports."),
        ("emr:pathology:write", "Record, finalize, and amend pathology reports."),
        ("emr:medications:read", "View patient medication history."),
        ("emr:medications:write", "Prescribe medications and update their status."),
        ("emr:medication-reconciliation:read", "View medication reconciliation records."),
        ("emr:medication-reconciliation:write", "Perform medication reconciliation at care transitions."),
        ("emr:care-plans:read", "View patient care plans."),
        ("emr:care-plans:write", "Create, update, and close care plans."),
        ("emr:intake-output:read", "View patient intake/output records."),
        ("emr:intake-output:write", "Record intake/output observations."),
        ("emr:wound-assessments:read", "View wound assessments."),
        ("emr:wound-assessments:write", "Record wound assessments."),
        ("emr:referrals:read", "View patient referrals."),
        ("emr:referrals:write", "Create referrals and update their status."),
        ("emr:consultations:read", "View patient consultations."),
        ("emr:consultations:write", "Request consultations and record their responses."),
        ("emr:documents:read", "View and download patient clinical documents."),
        ("emr:documents:write", "Upload and verify patient clinical documents."),
        ("emr:pregnancy:read", "View patient pregnancy records."),
        ("emr:pregnancy:write", "Create and conclude pregnancy records."),
        ("emr:alerts:read", "View patient clinical decision-support alerts."),
        ("emr:alerts:write", "Acknowledge and override clinical decision-support alerts."),
        ("emr:patients:break-glass", "Record an explicit, audited emergency break-glass access to a patient record."),
        ("emr:dashboard:read", "View the EMR dashboard's cross-patient operational counts.")
    ];

    private static readonly (string Code, string Description)[] HrPermissions =
    [
        ("hr:organizations:read", "View HR organizations (companies/healthcare groups)."),
        ("hr:organizations:write", "Create and update HR organizations."),
        ("hr:facilities:read", "View HR facilities (hospitals, clinics, labs, pharmacies)."),
        ("hr:facilities:write", "Create and update HR facilities."),
        ("hr:org-units:read", "View the HR org unit tree (campus/building/division/department/unit/ward/team)."),
        ("hr:org-units:write", "Create, update, and reparent HR org units."),
        ("hr:cost-centers:read", "View HR cost centers."),
        ("hr:cost-centers:write", "Create and update HR cost centers."),
        ("hr:job-families:read", "View job families."),
        ("hr:job-families:write", "Create and update job families."),
        ("hr:job-grades:read", "View job grades."),
        ("hr:job-grades:write", "Create and update job grades."),
        ("hr:jobs:read", "View jobs."),
        ("hr:jobs:write", "Create and update jobs."),
        ("hr:workforce-establishments:read", "View approved workforce establishment plans."),
        ("hr:workforce-establishments:write", "Create and update approved workforce establishment plans."),
        ("hr:positions:read", "View positions."),
        ("hr:positions:write", "Create, update, freeze/unfreeze, and abolish positions."),
        ("hr:employees:read", "View employee profiles."),
        ("hr:employees:write", "Hire employees and update their profile, assignment, and status."),
        ("hr:employees:pii:read", "View and edit unmasked National ID, Passport Number, and banking details (spec §176/§124 sensitive data segregation)."),
        ("hr:contracts:read", "View employment contracts."),
        ("hr:contracts:write", "Create, revise, sign, and change the status of employment contracts."),
        ("hr:onboarding:read", "View onboarding templates and an employee's onboarding checklist."),
        ("hr:onboarding:write", "Manage onboarding templates and start/progress an employee's onboarding checklist."),
        ("hr:probation:read", "View probation records and reviews."),
        ("hr:probation:write", "Start probation and record probation reviews/decisions."),
        ("hr:documents:read", "View and download employee documents."),
        ("hr:documents:write", "Upload, verify, and delete employee documents."),
        ("hr:documents:restricted:read", "Download an employee document classified Restricted -- a separate tier from the blanket hr:documents:read, since a Restricted document is meant to be gated beyond ordinary HR staff access."),
        ("hr:letters:read", "View letter templates and generated letters."),
        ("hr:letters:write", "Manage letter templates and generate letters."),
        ("hr:requisitions:read", "View job requisitions and their approval history."),
        ("hr:requisitions:write", "Create requisitions and drive them through approval, publication, and closure."),
        ("hr:candidates:read", "View candidate profiles and their documents."),
        ("hr:candidates:write", "Create and update candidates, manage their profile, and upload/delete documents."),
        ("hr:applications:read", "View job applications, pipeline stage history, comparisons, and recruitment analytics."),
        ("hr:applications:write", "Create applications, move them through the pipeline, reject, and hire."),
        ("hr:interviews:read", "View interviews, panels, and scorecards."),
        ("hr:interviews:write", "Schedule, reschedule, cancel, and complete interviews, and submit scorecards."),
        ("hr:offers:read", "View job offers."),
        ("hr:offers:write", "Create, revise, approve, send, and respond to job offers."),
        ("hr:preemployment:read", "View pre-employment check status for an application."),
        ("hr:preemployment:write", "Initiate and record results for pre-employment checks."),
        ("hr:credentials:read", "View credentials and their primary source verification history."),
        ("hr:credentials:write", "Create, verify, suspend/reinstate, revoke, and renew credentials."),
        ("hr:privileges:read", "View the clinical privilege catalog, privilege requests, and privilege grants."),
        ("hr:privileges:write", "Manage the privilege catalog, drive privilege requests through governance approval, and suspend/reinstate/revoke grants."),
        ("hr:oppe:read", "View Ongoing Professional Practice Evaluations."),
        ("hr:oppe:write", "Create, update, and complete Ongoing Professional Practice Evaluations."),
        ("hr:fppe:read", "View Focused Professional Practice Evaluations."),
        ("hr:fppe:write", "Create, record progress on, and complete Focused Professional Practice Evaluations."),
        ("hr:job-descriptions:read", "View job descriptions and employee acknowledgements."),
        ("hr:job-descriptions:write", "Create, activate, and record employee acknowledgement of job descriptions."),
        ("hr:competencies:read", "View the competency framework, position requirements, and employee competency status/assessments."),
        ("hr:competencies:write", "Manage the competency framework, link competencies to positions, and record employee assessments."),
        ("hr:shifts:read", "View shift templates and employee shift assignments."),
        ("hr:shifts:write", "Manage shift templates and assign employees to shifts."),
        ("hr:holidays:read", "View public/company/facility holiday calendars."),
        ("hr:holidays:write", "Manage public/company/facility holiday calendars."),
        ("hr:biometric-devices:read", "View registered attendance-capture devices."),
        ("hr:biometric-devices:write", "Register and manage attendance-capture devices."),
        ("hr:attendance:read", "View raw attendance punches and calculated attendance records."),
        ("hr:attendance:write", "Record device/manual attendance punches and run the Attendance Engine."),
        ("hr:attendance-adjustments:read", "View attendance adjustment requests and their approval history."),
        ("hr:attendance-adjustments:write", "Request attendance adjustments and drive them through manager/HR approval."),
        ("hr:rostering:read", "View roster requirements, periods, entries, and conflict findings."),
        ("hr:rostering:write", "Manage roster requirements, build and publish roster periods, and resolve conflicts."),
        ("hr:shift-marketplace:read", "View shift swap/offer/pickup requests."),
        ("hr:shift-marketplace:write", "Create shift marketplace requests and approve/reject/cancel them."),
        ("hr:scheduling-policies:read", "View minimum-rest and maximum-consecutive-days scheduling policies (spec §12)."),
        ("hr:scheduling-policies:write", "Create, revise, and activate/deactivate scheduling policies."),
        ("hr:work-calendars:read", "View facility/company-wide weekend calendars (spec §46.1)."),
        ("hr:work-calendars:write", "Create, revise, and activate/deactivate work calendars."),
        ("hr:on-call:read", "View on-call assignments and activations."),
        ("hr:on-call:write", "Schedule on-call assignments and record activations."),
        ("hr:call-back:read", "View emergency call-back events."),
        ("hr:call-back:write", "Record and approve emergency call-back events."),
        ("hr:overtime:read", "View overtime requests."),
        ("hr:overtime:write", "Request overtime and drive it through approval and attendance validation."),
        ("hr:leave-types:read", "View the leave type catalog."),
        ("hr:leave-types:write", "Manage the leave type catalog."),
        ("hr:leave-policies:read", "View leave policies."),
        ("hr:leave-policies:write", "Manage leave policies."),
        ("hr:leave-balances:read", "View leave balances and ledger entries."),
        ("hr:leave-balances:write", "Post manual leave balance adjustments and run leave accrual."),
        ("hr:leave-requests:read", "View leave requests and their approval history."),
        ("hr:leave-requests:write", "Request leave and drive it through approval, rejection, or cancellation."),
        ("hr:absences:read", "View absence records."),
        ("hr:absences:write", "Reconcile, reclassify, and escalate absence records."),
        ("hr:payroll-components:read", "View the payroll earning/deduction/employer-contribution catalog."),
        ("hr:payroll-components:write", "Manage the payroll component catalog."),
        ("hr:payroll-runs:read", "View payroll runs, their approval history, and payslips."),
        ("hr:payroll-runs:write", "Drive a payroll run through data collection, calculation, approval, locking, and reversal."),
        ("hr:payslips:read", "View payslip detail and lines."),
        ("hr:payslips:write", "Add manual payslip lines and void payslips."),
        ("hr:bank-payments:read", "View payroll bank payment batches and lines."),
        ("hr:bank-payments:write", "Generate, submit, reconcile, and mark payroll bank payment lines."),
        ("hr:payroll-accounting:read", "View payroll account mappings and journal entries."),
        ("hr:payroll-accounting:write", "Manage payroll account mappings and generate journal entries."),
        ("hr:salary-structures:read", "View salary bands, salary steps, and employee compensation summaries."),
        ("hr:salary-structures:write", "Manage salary bands/steps and advance an employee's salary step."),
        ("hr:compensation:read", "View compensation change requests and their approval history."),
        ("hr:compensation:write", "Propose and drive a compensation change request through approval."),
        ("hr:benefits:read", "View the benefit plan catalog, employee dependents, and benefit enrollments."),
        ("hr:benefits:write", "Manage benefit plans, employee dependents, and benefit enrollments."),
        ("hr:insurance:read", "View insurance providers, plans, and enrollments."),
        ("hr:insurance:write", "Manage insurance providers/plans and drive an insurance enrollment through approval."),
        ("hr:loans:read", "View employee loans and salary/emergency advances."),
        ("hr:loans:write", "Create employee loans/advances and drive them through approval and disbursement."),
        ("hr:expense-claims:read", "View expense claims, their lines, and approval history."),
        ("hr:expense-claims:write", "Submit expense claims and drive them through approval and reimbursement."),
        ("hr:performance-reviews:read", "View performance review cycles and reviews."),
        ("hr:performance-reviews:write", "Manage review cycles and drive a performance review through scoring, submission, and acknowledgement."),
        ("hr:goals:read", "View performance goals and their progress history."),
        ("hr:goals:write", "Create goals and record progress updates and ratings against them."),
        ("hr:calibration:read", "View calibration sessions and score adjustments."),
        ("hr:calibration:write", "Open/close calibration sessions and record calibrated score adjustments."),
        ("hr:performance-improvement-plans:read", "View performance improvement plans and their objectives."),
        ("hr:performance-improvement-plans:write", "Create PIPs, manage objectives, and close a plan's outcome."),
        ("hr:training:read", "View the training catalog, sessions, and enrollments."),
        ("hr:training:write", "Manage the training catalog, schedule sessions, and enroll/record outcomes."),
        ("hr:policy-documents:read", "View and download policy documents, and ask the AI policy assistant."),
        ("hr:policy-documents:write", "Upload, activate, and deactivate policy documents."),
        ("hr:career-development:read", "View career development plans and their activities."),
        ("hr:career-development:write", "Manage career development plans and their activities."),
        ("hr:succession-planning:read", "View succession plans and candidates."),
        ("hr:succession-planning:write", "Manage succession plans and candidate assessments."),
        ("hr:promotions:read", "View promotion history."),
        ("hr:promotions:write", "Promote an employee to a higher-graded position, optionally proposing a compensation change."),
        ("hr:disciplinary:read", "View disciplinary cases and their actions."),
        ("hr:disciplinary:write", "Manage disciplinary cases through investigation, hearing, decision, HR-approved actions, appeal, and closure."),
        ("hr:disciplinary:case-notes:read", "View the free-text notes on a disciplinary case (description, hearing notes, decision summary, closure notes) -- a separate tier from the blanket hr:disciplinary:read (spec §204 case notes security)."),
        ("hr:grievances:read", "View grievances and their investigation notes."),
        ("hr:grievances:write", "File grievances and drive them through investigation, escalation, resolution, dismissal, and appeal."),
        ("hr:grievances:restricted:read", "View the free-text fields and investigation notes on a grievance classified Restricted -- a separate tier from the blanket hr:grievances:read (spec §81/§204-style case notes security)."),
        ("hr:occupational-health:read", "View occupational health assessments."),
        ("hr:occupational-health:write", "Schedule, complete, and cancel occupational health assessments."),
        ("hr:occupational-health:details:read", "View the free-text detail fields (notes, restriction details, cancellation reason) on an occupational health assessment -- a separate tier from the blanket hr:occupational-health:read (spec §82 minimized-vs-detailed access)."),
        ("hr:vaccinations:read", "View employee vaccination records."),
        ("hr:vaccinations:write", "Record vaccination doses and titer/immunity results."),
        ("hr:exposure-incidents:read", "View exposure incidents and their follow-up tests."),
        ("hr:exposure-incidents:write", "Manage exposure incidents through assessment, work restrictions, follow-up testing, clearance, and closure."),
        ("hr:workplace-safety:read", "View workplace safety incidents."),
        ("hr:workplace-safety:write", "Manage workplace safety incidents through investigation, corrective/preventive actions, and closure."),
        ("hr:staffing:read", "View workload-based staffing standards, workload assessments, and computed required staffing."),
        ("hr:staffing:write", "Manage workload-based staffing standards and record workload assessments."),
        ("hr:staffing-pools:read", "View staffing/float pools, their members, eligible departments, and department eligibility results (spec §163)."),
        ("hr:staffing-pools:write", "Manage staffing/float pools, their members, and their eligible departments."),
        ("hr:workforce-planning:read", "View the workforce planning summary (headcount, FTE, vacancies, turnover, absence, overtime, retirement risk, labor cost)."),
        ("hr:workforce-planning:write", "Create, edit, and activate/deactivate workforce-planning what-if scenarios."),
        ("hr:workforce-operations:read", "View the live Workforce Operations dashboard (today's coverage, active on-call, unresolved attendance punches)."),
        ("hr:record-retention-policies:read", "View configured record-retention periods and the employee-file retention compliance review list (spec §52)."),
        ("hr:record-retention-policies:write", "Configure and revise record-retention periods per record category."),
        ("hr:legal-holds:read", "View legal holds placed on employee records (spec §52)."),
        ("hr:legal-holds:write", "Place and lift legal holds on employee records."),
        ("hr:workforce-costing:read", "View the workforce costing report (salary, overtime, allowance, insurance, employer contribution, benefit, and training cost)."),
        ("hr:reports:read", "View standard HR reports (employee, workforce, credentialing, attendance, roster, leave, payroll, performance, training) and export them."),
        ("hr:reports:sensitive:read", "See individually-identifying sensitive figures within reports (per-employee pay amounts, leave liability, peer-review outcomes, PIP details) instead of a redacted placeholder."),
        ("hr:reports:cross-facility:read", "See report data across every facility instead of being restricted to the caller's own -- for corporate/multi-facility HR roles (spec §31 row-level scoping)."),
        ("hr:dashboards:read", "View HR dashboards (Executive HR, Clinical Workforce, Payroll, Compliance)."),
        ("hr:analytics:read", "View predictive HR analytics (turnover risk, credential renewal risk, training gap, understaffing risk, payroll anomaly detection)."),
        ("hr:access-management:read", "View an employee's linked-account (ESS/MSS access) status."),
        ("hr:access-management:write", "Link, unlink, provision, and revoke an employee's Identity user account."),
        ("hr:assets:read", "View employee asset assignments."),
        ("hr:assets:write", "Issue employee assets and record their return."),
        ("hr:service-desk:read", "View HR service desk tickets and their comments."),
        ("hr:service-desk:write", "Assign, escalate, resolve, and close HR service desk tickets."),
        ("hr:ess:access", "Employee Self-Service: view and act on your own HR data."),
        ("hr:mss:access", "Manager Self-Service: view and act on your direct reports' HR data."),
        ("hr:offboarding:read", "View offboarding cases, their clearances, and Final Settlement calculations."),
        ("hr:offboarding:write", "Run the offboarding workflow: acknowledge, review, clearances, Final Settlement, and case closure."),
        ("hr:compliance-exceptions:read", "View compliance exceptions (documented, time-boxed waivers of a compliance requirement, spec §209)."),
        ("hr:compliance-exceptions:write", "Create and revoke compliance exceptions."),
        ("hr:service-breaks:read", "View an employee's recorded service breaks."),
        ("hr:service-breaks:write", "Record and close an employee's service breaks."),
        ("hr:business-rules:manage", "Configure Business Rule Engine definitions."),
        ("hr:integration-hub:read", "View the Integration Hub message log (event-driven HR integration audit trail, spec §137)."),
        ("hr:facility-bank-accounts:read", "View facility bank accounts (spec §129 multi-hospital bank account variance)."),
        ("hr:facility-bank-accounts:write", "Create, update, and activate/deactivate facility bank accounts."),
        ("hr:numbering-sequences:read", "View numbering sequences (spec §129 auto-numbering for employee/requisition/payroll batch numbers)."),
        ("hr:numbering-sequences:write", "Create, update, and activate/deactivate numbering sequences."),
        ("hr:end-of-service-policies:read", "View end-of-service policies (spec §130 configurable gratuity days-per-year)."),
        ("hr:end-of-service-policies:write", "Create, update, and activate/deactivate end-of-service policies."),
        ("hr:work-authorizations:read", "View work authorizations (visas, work permits, residency permits) for international employees."),
        ("hr:work-authorizations:write", "Create, renew, and revoke work authorizations."),
        ("hr:committees:read", "View committees, their members, meetings, and recorded decisions."),
        ("hr:committees:write", "Manage committees and members, schedule/hold/cancel meetings, record attendance, and record decisions."),
        ("hr:surveys:read", "View surveys, their questions, and aggregated (and, where not anonymous, individual) results."),
        ("hr:surveys:write", "Create, publish, and close surveys."),
        ("hr:surveys:respond", "Submit a response to an open survey."),
        ("hr:request-types:read", "View the HR request-type registry (spec §15.3)."),
        ("hr:request-types:write", "Create, update, and activate/deactivate HR request types."),
        ("hr:resignation-requests:read", "View employee-submitted resignation requests."),
        ("hr:resignation-requests:write", "Acknowledge or reject employee-submitted resignation requests.")
    ];

    internal static readonly (string Code, string Description)[] InventoryPermissions =
    [
        ("inventory:items:read", "View inventory items and look them up by barcode."),
        ("inventory:items:write", "Create, update, and retire inventory items."),
        ("inventory:item-categories:read", "View item categories."),
        ("inventory:item-categories:write", "Create, update, and retire item categories."),
        ("inventory:item-tags:read", "View item tags."),
        ("inventory:item-tags:write", "Create, update, retire item tags, and attach/detach them on items."),
        ("inventory:units-of-measure:read", "View units of measure."),
        ("inventory:units-of-measure:write", "Create, update, and retire units of measure."),
        ("inventory:warehouses:read", "View warehouses."),
        ("inventory:warehouses:write", "Create, update, and retire warehouses."),
        ("inventory:warehouse-locations:read", "View warehouse locations."),
        ("inventory:warehouse-locations:write", "Create, update, and retire warehouse locations."),
        ("inventory:suppliers:read", "View suppliers."),
        ("inventory:suppliers:write", "Create, update, and retire suppliers."),
        ("inventory:purchase-orders:read", "View purchase orders."),
        ("inventory:purchase-orders:write", "Create, submit, approve, and cancel purchase orders."),
        ("inventory:purchase-orders:update", "Edit a Draft purchase order's header and lines."),
        ("inventory:purchase-orders:amend", "Record a post-approval amendment to a purchase order (versioned, never a silent overwrite)."),
        ("inventory:asn:read", "View advance shipping notices."),
        ("inventory:asn:write", "Create, edit, announce and cancel advance shipping notices."),
        ("inventory:asn:receive", "Raise a goods receipt from an announced shipment."),
        ("inventory:purchase-orders:confirm", "Record a supplier's confirmation of quantities and delivery dates."),
        ("inventory:purchase-orders:close", "Close a purchase order, including closing one with an explained open quantity."),
        ("inventory:goods-receipts:read", "View goods receipts."),
        ("inventory:goods-receipts:write", "Confirm goods receipts against purchase orders."),
        ("inventory:ledger:read", "View stock balances and the inventory transaction ledger."),
        ("inventory:ledger:write", "Post and reverse inventory transactions."),
        ("inventory:transfers:read", "View warehouse-to-warehouse transfers."),
        ("inventory:transfers:write", "Create warehouse-to-warehouse transfers."),
        ("inventory:reports:read", "View inventory reports (stock overview, movement analysis, shortages)."),
        ("inventory:cost:view", "View inventory cost and stock valuation. Distinct from reports because unit cost is commercially sensitive: seeing what stock is worth is not the same right as seeing how much of it there is."),
        ("inventory:reports:cross-facility:read", "Read inventory reports across every facility rather than only your own. Without it a report is silently narrowed to the caller's facility, which is the safe default; with it a group-level buyer or auditor sees the whole estate."),
        ("inventory:contracts:read", "View supplier contracts, contract prices, and flagged purchase-order price variances."),
        ("inventory:contracts:write", "Draft supplier contracts, price items, and reprice them with effective dating."),
        ("inventory:contracts:approve", "Activate and terminate supplier contracts -- distinct from drafting them, per segregation of duties."),
        ("inventory:replenishment:plan", "Generate replenishment suggestions and accept, override, or dismiss them. Distinct from viewing par levels: a suggestion raises a requisition."),
        ("inventory:cycle-counts:read", "View cycle counts."),
        ("inventory:cycle-counts:write", "Create and manage the cycle counting workflow."),
        ("inventory:issues:read", "View the issue/consumption history report."),
        ("inventory:dashboard:read", "View inventory dashboard analytics (top consumed items, consumption trend, stock movement by warehouse)."),
        ("inventory:integration:read", "View the integration diagnostics: outbox backlog, failed events, and external process references."),
        ("inventory:manufacturers:read", "View manufacturers."),
        ("inventory:manufacturers:write", "Create, update, and retire manufacturers."),
        ("inventory:stock-lots:read", "View stock lots/batches and serial-controlled units."),
        ("inventory:adjustments:read", "View inventory adjustments."),
        ("inventory:adjustments:write", "Create, propose, and cancel inventory adjustments."),
        ("inventory:adjustments:authorize", "Authorize and post inventory adjustments to the ledger (distinct from creating them, per segregation of duties)."),
        ("inventory:inspect:read", "View quality inspections and the pending-inspection worklist."),
        ("inventory:inspect:write", "Record quality inspections and set the disposition of rejected material."),
        ("inventory:quarantine:release", "Release quarantined or rejected stock back into availability (distinct from inspecting it, per segregation of duties)."),
        ("inventory:department-requisitions:read", "View department requisitions."),
        ("inventory:department-requisitions:write", "Create, submit, and close department requisitions."),
        ("inventory:department-requisitions:approve", "Approve or reject department requisitions."),
        ("inventory:picking:read", "View pick lists and the picking worklist."),
        ("inventory:picking:write", "Generate pick lists and confirm picked lots and quantities."),
        ("inventory:picking:issue", "Complete a pick and issue the stock into the department's custody."),
        ("inventory:picking:override", "Pick a batch other than the one the picking strategy suggested."),
        ("inventory:returns:read", "View returns."),
        ("inventory:returns:write", "Raise and cancel returns."),
        ("inventory:returns:post", "Post a return to the ledger, deciding whether the stock becomes usable again."),
        ("inventory:disposals:read", "View disposal requests and destruction records."),
        ("inventory:disposals:write", "Raise and cancel disposal requests."),
        ("inventory:disposals:approve", "Authorize the destruction of stock."),
        ("inventory:disposals:dispose", "Record that stock was physically destroyed and post the write-off."),
        ("inventory:recalls:read", "View product recalls and their patient impact."),
        ("inventory:recalls:write", "Record incoming recall notices."),
        ("inventory:recalls:activate", "Activate, close, and withdraw recalls, blocking or releasing the affected batches."),
        ("inventory:consignment:read", "View consignment agreements, held stock, and settlement status."),
        ("inventory:consignment:write", "Create and amend consignment agreements and mark batches as consigned."),
        ("inventory:consignment:consume", "Record consumption of consigned stock, transferring ownership to the hospital."),
        ("inventory:consignment:settle", "Invoice, settle, and dispute consigned consumption."),
        ("inventory:parlevels:read", "View per-warehouse par levels and kanban bins."),
        ("inventory:parlevels:write", "Set per-warehouse par levels and configure kanban bins."),
        ("inventory:kanban:signal", "Flag a kanban bin empty and record its refill."),
        ("inventory:classification:read", "View ABC/VED item classifications."),
        ("inventory:classification:write", "Set an item's clinical criticality (VED)."),
        ("inventory:classification:run", "Run the ABC consumption-value analysis."),
        ("inventory:barcodes:read", "Resolve scanned barcodes and view registered codes."),
        ("inventory:barcodes:write", "Register and retire item barcodes."),
        ("inventory:equipment:read", "View tracked equipment, its location and its service history."),
        ("inventory:equipment:write", "Register equipment, correct its details, and change its status."),
        ("inventory:equipment:transfer", "Move equipment between departments, rooms and custodians."),
        ("inventory:rfid:read", "Resolve EPCs and view registered RFID tags and reads."),
        ("inventory:rfid:write", "Register, bind and retire RFID tags."),
        ("inventory:rfid:ingest", "Submit batches of RFID reads from a reader."),
        ("inventory:labels:read", "View label templates."),
        ("inventory:labels:write", "Create and configure label templates."),
        ("inventory:coldchain:read", "View temperature readings, excursions, and cold-chain status."),
        ("inventory:coldchain:record", "Record temperature readings."),
        ("inventory:coldchain:review", "Assess whether stock survived a temperature excursion."),
        ("inventory:suppliers:scorecard", "View measured supplier delivery and quality performance."),
        ("inventory:analytics:read", "View inventory KPIs, write-off concentration, and slow-moving stock."),
        ("inventory:ledger:issue-expired", "Issue stock from an expired lot with a written reason (granted to no role by default)."),
        ("inventory:alert-rules:read", "View which roles are notified about inventory alerts."),
        ("inventory:alert-rules:manage", "Create, switch off and delete inventory alert rules."),
        ("inventory:patient-consumption:read", "View patient-level consumption and trace chains (clinical authorization required)."),
        ("inventory:integration:consume", "Accept inbound consumption messages from clinical systems (service-to-service)."),
        ("inventory:procedure-templates:read", "View procedure templates, kits, and material demand."),
        ("inventory:procedure-templates:write", "Draft procedure templates, template versions, and kits."),
        ("inventory:procedure-templates:publish", "Publish a template version into clinical use."),
        ("inventory:picking-policies:read", "View picking strategy and shelf-life policies."),
        ("inventory:picking-policies:write", "Configure picking strategy and minimum shelf-life policies."),
        ("inventory:transfers:approve", "Approve or reject multi-step inter-warehouse transfers."),
        ("inventory:transfers:receive", "Confirm receipt of transferred or issued stock at the destination."),
        ("inventory:reservations:read", "View stock reservations and reservation coverage."),
        ("inventory:reservations:write", "Create, release, and issue against stock reservations."),
        ("inventory:invoice-matching:read", "View three-way match data and the invoice-matching worklist."),
        ("inventory:invoice-matching:write", "Capture supplier invoice references for three-way matching."),
        ("inventory:supplier-returns:read", "View supplier returns."),
        ("inventory:supplier-returns:write", "Create, complete, and cancel supplier returns."),
        ("inventory:supplier-items:read", "View the supplier-item catalog (supplier part numbers, pack sizes, lead times, contract prices)."),
        ("inventory:supplier-items:write", "Maintain the supplier-item catalog."),
        ("inventory:unit-conversions:read", "View item unit conversions."),
        ("inventory:unit-conversions:write", "Define and retire item unit conversions."),
        ("inventory:requisitions:read", "View purchase requisitions."),
        ("inventory:requisitions:write", "Create, edit, and cancel draft purchase requisitions."),
        ("inventory:requisitions:submit", "Submit a purchase requisition for approval (distinct from creating it)."),
        ("inventory:requisitions:approve", "Record the approval decision on a submitted purchase requisition (segregation of duties: not the submitter)."),
        ("inventory:rfqs:read", "View requests for quotation and their invited suppliers."),
        ("inventory:rfqs:write", "Create, send, amend, close, and cancel requests for quotation."),
        ("inventory:quotations:read", "View supplier quotations and the award comparison."),
        ("inventory:quotations:write", "Capture supplier quotations against an RFQ."),
        ("inventory:quotations:award", "Award quotation lines to suppliers (distinct from capturing them, per segregation of duties)."),
        ("inventory:quotations:award-expired", "Award a quotation that is outside its validity period — an authorized exception.")
    ];

    private static readonly (string Code, string Description)[] AuditLogPermissions =
    [
        ("audit:log:read", "View the cross-entity activity log (who did what, when) -- Administrator-level by design.")
    ];

    private static readonly (string Code, string Description)[] BillingPermissions =
    [
        ("billing:accounts:read", "View the Chart of Accounts."),
        ("billing:accounts:write", "Create accounts and activate/deactivate them."),
        ("billing:currencies:read", "View configured currencies."),
        ("billing:currencies:write", "Create currencies and activate/deactivate them."),
        ("billing:fiscal-years:read", "View fiscal years."),
        ("billing:fiscal-years:write", "Create fiscal years and close/lock them."),
        ("billing:fiscal-years:reopen", "Reopen a closed fiscal year -- a distinct, high-trust grant from routine close/lock."),
        ("billing:numbering-sequences:read", "View document numbering sequences (e.g. next Sales/Purchase Invoice number)."),
        ("billing:numbering-sequences:write", "Pre-configure a fiscal year's own document numbering sequence."),
        ("billing:fiscal-periods:read", "View fiscal periods."),
        ("billing:fiscal-periods:write", "Create fiscal periods and soft-close/close/lock them."),
        ("billing:fiscal-periods:reopen", "Reopen a closed fiscal period -- a distinct, high-trust grant from routine close/lock."),
        ("billing:period-closing-checklist:read", "View a fiscal period's month-end closing checklist."),
        ("billing:period-closing-checklist:write", "Create a fiscal period's closing checklist and check off / reopen its tasks."),
        ("billing:journal-entries:read", "View journal entries."),
        ("billing:journal-entries:write", "Create draft journal entries, submit them for approval, and cancel them."),
        ("billing:journal-entries:approve", "Approve and post journal entries -- the checker side of maker-checker, distinct from drafting."),
        ("billing:journal-entries:reverse", "Reverse a posted journal entry."),
        ("billing:exchange-rates:read", "View exchange rates."),
        ("billing:exchange-rates:write", "Record new exchange rates."),
        ("billing:currency-revaluation:read", "View period-end currency revaluation history."),
        ("billing:currency-revaluation:write", "Run period-end currency revaluation, posting an Unrealized FX Gain or Loss."),
        ("billing:cost-centers:read", "View cost centers."),
        ("billing:cost-centers:write", "Create cost centers and activate/deactivate them."),
        ("billing:profit-centers:read", "View profit centers."),
        ("billing:profit-centers:write", "Create profit centers and activate/deactivate them."),
        ("billing:posting-rules:read", "View posting rules (which GL accounts a business event posts to)."),
        ("billing:posting-rules:write", "Configure posting rules and activate/deactivate them."),
        ("billing:asset-categories:read", "View fixed asset categories."),
        ("billing:asset-categories:write", "Create fixed asset categories and activate/deactivate them."),
        ("billing:asset-classes:read", "View fixed asset classes."),
        ("billing:asset-classes:write", "Create fixed asset classes and activate/deactivate them."),
        ("billing:companies:read", "View the company GL accounting dimension."),
        ("billing:companies:write", "Create companies (GL dimension) and activate/deactivate them."),
        ("billing:branches:read", "View the branch GL accounting dimension."),
        ("billing:branches:write", "Create branches (GL dimension) and activate/deactivate them."),
        ("billing:departments:read", "View the department GL accounting dimension."),
        ("billing:departments:write", "Create departments (GL dimension) and activate/deactivate them."),
        ("billing:projects:read", "View the project GL accounting dimension."),
        ("billing:projects:write", "Create projects (GL dimension) and activate/deactivate them."),
        ("billing:business-units:read", "View the business unit GL accounting dimension."),
        ("billing:business-units:write", "Create business units (GL dimension) and activate/deactivate them."),
        ("billing:dimension-employees:read", "View the employee GL accounting dimension (distinct from HR's own employee records)."),
        ("billing:dimension-employees:write", "Create employees (GL dimension) and activate/deactivate them."),
        ("billing:sales-channels:read", "View the sales channel GL accounting dimension."),
        ("billing:sales-channels:write", "Create sales channels (GL dimension) and activate/deactivate them."),
        ("billing:regions:read", "View the region GL accounting dimension."),
        ("billing:regions:write", "Create regions (GL dimension) and activate/deactivate them."),
        ("billing:contracts:read", "View the contract GL accounting dimension."),
        ("billing:contracts:write", "Create contracts (GL dimension) and activate/deactivate them."),
        ("billing:custom-dimensions:read", "View the custom GL accounting dimension."),
        ("billing:custom-dimensions:write", "Create custom dimension values and activate/deactivate them."),
        ("billing:customers:read", "View AR customer accounts."),
        ("billing:customers:write", "Create customers, activate/deactivate them, manage customer groups and assign customers to them."),
        ("billing:sales-invoices:read", "View sales invoices."),
        ("billing:sales-invoices:write", "Create draft sales invoices and cancel them."),
        ("billing:sales-invoices:post", "Post and void sales invoices -- the checker side of maker-checker, distinct from drafting."),
        ("billing:quotations:read", "View sales quotations and their revisions."),
        ("billing:quotations:write", "Create, revise, send and cancel quotations, and record the customer's acceptance or rejection."),
        ("billing:sales-orders:read", "View sales orders, their reservation/delivery/invoicing progress and item availability."),
        ("billing:sales-orders:write", "Create sales orders (directly or from an accepted quotation), submit them, reserve their stock and cancel them."),
        ("billing:sales-orders:approve", "Confirm a submitted sales order -- the checker side of maker-checker, distinct from taking the order."),
        ("billing:delivery-notes:read", "View delivery notes."),
        ("billing:delivery-notes:write", "Record a delivery against a sales order -- issues the goods from stock immediately -- and void one not yet invoiced."),
        ("billing:suppliers:read", "View AP supplier accounts."),
        ("billing:suppliers:write", "Create suppliers and activate/deactivate them."),
        ("billing:purchase-invoices:read", "View purchase invoices."),
        ("billing:purchase-invoices:write", "Create draft purchase invoices and cancel them."),
        ("billing:purchase-invoices:post", "Post and void purchase invoices -- the checker side of maker-checker, distinct from drafting."),
        ("billing:landed-costs:read", "View landed costs and preview how a shipment's charges would be allocated across its goods receipt lines."),
        ("billing:landed-costs:write", "Draft landed costs (shipping, customs, insurance, handling, service fees against goods receipts) and cancel drafts."),
        ("billing:landed-costs:post", "Post a landed cost -- capitalises it into inventory cost and journals it; the checker side of maker-checker."),
        ("billing:intercompany:read", "View intercompany transactions, the intercompany reconciliation and the consolidation worksheet."),
        ("billing:intercompany:write", "Draft intercompany transactions between group companies and cancel drafts."),
        ("billing:intercompany:post", "Post or void an intercompany transaction; the checker side of maker-checker."),
        ("billing:services:manage", "Maintain the hospital's service price list (consultation fees per department, procedures, tests)."),
        ("billing:patient-charges:read", "View a patient's charges, invoices and balance."),
        ("billing:patient-charges:write", "Add and void patient charges, invoice them and take payment at the desk."),
        ("billing:insurance:manage", "Maintain insurance payers (government, private, UNRWA, NGOs) and their plans' coverage, co-pay and ceilings."),
        ("billing:insurance-claims:manage", "Put together insurance claim batches, submit them to the payer as invoices, and record the payer's rejections and payments."),
        ("billing:customer-payments:read", "View payments received from customers."),
        ("billing:customer-payments:write", "Record a payment against a posted sales invoice -- posts its own journal entry immediately, since recording a payment is itself the source financial event."),
        ("billing:customer-payments:cancel", "Cancel a recorded customer payment -- reverses its journal entry and rolls back the allocated invoices' paid amounts. The checker side of maker-checker, distinct from recording."),
        ("billing:supplier-payments:read", "View payments made to suppliers."),
        ("billing:supplier-payments:write", "Record a payment against a posted purchase invoice -- posts its own journal entry immediately, since recording a payment is itself the source financial event."),
        ("billing:supplier-payments:cancel", "Cancel a recorded supplier payment -- reverses its journal entry and rolls back the allocated invoices' paid amounts. The checker side of maker-checker, distinct from recording."),
        ("billing:bank-accounts:read", "View bank/cash subledger accounts."),
        ("billing:bank-accounts:write", "Create bank accounts and activate/deactivate them."),
        ("billing:bank-transactions:read", "View bank account transaction history."),
        ("billing:bank-transactions:write", "Record a bank Deposit, Withdrawal, or Transfer -- posts its own journal entry immediately, since recording one is itself the source financial event."),
        ("billing:bank-reconciliations:read", "View bank reconciliation sessions, their statement lines, and the computed book/adjusted-bank balances."),
        ("billing:bank-reconciliations:write", "Start a reconciliation session, add statement lines, match/unmatch them against bank transactions, and mark a session complete."),
        ("billing:petty-cash:read", "View petty cash funds, their transaction history, and derived balance."),
        ("billing:petty-cash:write", "Create petty cash funds, fund/replenish/settle them, and record expense vouchers against them."),
        ("billing:cheques:read", "View incoming and outgoing cheques."),
        ("billing:cheques:write", "Issue outgoing cheques, record/deposit incoming cheques, and clear/bounce/cancel them."),
        ("billing:price-lists:read", "View price lists, their pricing tiers, and resolve an item's applicable price."),
        ("billing:price-lists:write", "Create price lists, activate/deactivate them, and add pricing tiers."),
        ("billing:salespeople:read", "View salespeople and their revenue/commission performance."),
        ("billing:salespeople:write", "Create salespeople, activate/deactivate them, and assign them to sales invoices."),
        ("billing:fixed-assets:read", "View fixed assets and their depreciation ledger."),
        ("billing:fixed-assets:write", "Register fixed assets, run periodic depreciation, and dispose of assets."),
        ("billing:budgets:read", "View budgets, their line items, and Budget vs Actual variance."),
        ("billing:budgets:write", "Create budgets and add budget lines."),
        ("integrations:client-applications:read", "View client applications, their keys (never the secrets) and the integration audit trail."),
        ("integrations:client-applications:write", "Create, update, activate and deactivate client applications."),
        ("integrations:client-applications:manage-keys", "Issue, rotate and revoke API keys."),
        ("integrations:webhooks:read", "View webhook endpoints and their delivery history (never the signing secrets)."),
        ("integrations:webhooks:write", "Create, change, switch on/off and test webhooks, rotate their signing secrets and retry failed deliveries."),
        ("billing:purchase-invoices:override-match", "Accept a three-way-match variance so a purchase invoice may post."),
        ("billing:suppliers:set-status", "Approve, hold or blacklist a supplier."),
        ("billing:suppliers:set-limit", "Set or remove the most that may be owed to a supplier at once."),
        ("billing:notifications:manage", "Run the Billing notification engine on demand."),
        ("billing:inventory-posting:read", "View inventory movements that have not reached the general ledger."),
        ("billing:inventory-posting:write", "Replay skipped inventory movements into the general ledger."),
        ("billing:tax-codes:read", "View tax codes and their rates."),
        ("billing:tax-codes:write", "Create tax codes and activate/deactivate them."),
        ("billing:discounts:read", "View discount rule sets, their rules, and the discount calculation order."),
        ("billing:discounts:write", "Create discount rule sets, add their rules, activate/deactivate them, and set the discount calculation order."),
        ("billing:tax-transactions:read", "View recorded tax transactions and the Tax Summary (Output/Input/Net Payable)."),
        ("billing:tax-transactions:write", "Record tax transactions -- posts a journal entry for the tax amount immediately."),
        ("billing:sales-territories:read", "View sales territories and their rolled-up revenue performance."),
        ("billing:sales-territories:write", "Create sales territories and activate/deactivate them."),
        ("billing:sales-teams:read", "View sales teams and their rolled-up revenue performance."),
        ("billing:sales-teams:write", "Create sales teams and activate/deactivate them."),
        ("billing:accruals:read", "View recorded accruals."),
        ("billing:accruals:write", "Record an Expense or Revenue accrual -- posts its own journal entry immediately -- and reverse it once the real invoice arrives."),
        ("billing:prepaid-schedules:read", "View prepaid expense/deferred revenue schedules and their recognition lines."),
        ("billing:prepaid-schedules:write", "Create a prepaid expense/deferred revenue schedule and recognize its schedule lines -- each recognition posts its own journal entry."),
        ("billing:credit:read", "View customers' credit exposure (outstanding, overdue, open orders, available credit), the credit policy and credit approvals."),
        ("billing:credit:manage", "Set customers' credit limits and breach action, and the system-wide credit policy (Warn / Block / Require Approval)."),
        ("billing:credit:request", "Send a sales order or invoice that is over its customer's credit limit to the credit approval workflow."),
        ("billing:credit:override", "Confirm a sales order or post an invoice past the customer's credit limit without approval -- a high-trust grant; every use is recorded."),
        ("billing:sales-control:read", "View the sales controls (minimum price and margin, discount ceilings, restricted items) and their approvals."),
        ("billing:sales-control:manage", "Set the sales control policy and per-item minimum prices and restrictions."),
        ("billing:sales-control:request", "Ask the approval workflow to let a sales document that breaks the sales controls go ahead."),
        ("billing:sales-returns:read", "View sales returns (goods customers sent back after invoicing) and their credit notes."),
        ("billing:sales-returns:write", "Record a sales return: puts the goods back in stock and credits the returned lines off the invoice."),
        ("billing:sales-control:override", "Submit, confirm or post a sales document that breaks the sales controls without approval -- a high-trust grant; every use is recorded."),
        ("billing:rounding-policy:read", "View the rounding rules (price, line, invoice, tax, exchange-rate and currency rounding)."),
        ("billing:rounding-policy:write", "Change the rounding rules -- changes every figure priced from then on, so it is an administrator grant."),
        ("billing:cost:view", "See cost of sales and the figures derived from it (spec §61 View Cost) on dashboards and reports."),
        ("billing:margin:view", "See gross profit and gross margin (spec §61 View Gross Profit)."),
        ("billing:net-profit:view", "See net profit / net income and net margin (spec §61 View Net Profit)."),
        ("billing:bank-balance:view", "See cash and bank balances and the positions derived from them (spec §61 View Bank Balance)."),
        ("billing:reports:export", "Download billing lists and reports as files (spec §199) -- separate from being able to view them."),
        ("billing:recurring-journals:read", "View journal templates, their schedules and the entries they generated."),
        ("billing:recurring-journals:write", "Create journal templates and schedules, and pause or resume them."),
        ("billing:recurring-journals:run", "Generate the recurring journals that are due now instead of waiting for the nightly run."),
        ("billing:recurring-invoices:read", "View recurring sales invoices, their schedules and the invoices they raised."),
        ("billing:recurring-invoices:write", "Set up and edit recurring sales invoices, and pause or resume them."),
        ("billing:recurring-invoices:run", "Raise the recurring sales invoices that are due now instead of waiting for the nightly run."),
        ("billing:dashboard:read", "View the CEO/CFO financial dashboard; cost, margin, net profit and cash figures on it need their own grants."),
        ("billing:profitability:read", "View profitability by branch, department, project and other ledger dimensions (spec §76); cost, margin and net profit figures on it need their own grants."),
        ("billing:data-scope:manage", "Restrict a user's own billing document lists to one branch and/or company (spec §60 Data Scope Permissions)."),
        ("billing:data-scope:cross-branch:read", "See every branch's documents regardless of any branch data-scope restriction assigned to you."),
        ("billing:data-scope:cross-company:read", "See every company's documents regardless of any company data-scope restriction assigned to you.")
    ];

    /// <summary>
    /// Pharmacy grants are split by function and by risk class (spec §47): controlled-drug and
    /// hazardous operations are separate from routine dispensing, and formulary governance is
    /// separate from reading the catalog, so segregation of duties can be expressed by role rather
    /// than assumed.
    /// </summary>
    internal static readonly (string Code, string Description)[] PharmacyPermissions =
    [
        ("pharmacy:reference-data:read", "Use pharmacy reference lookups (dose form, storage condition, controlled category) in pharmacy forms."),
        ("pharmacy:locations:read", "View pharmacy service locations and their Inventory warehouse links."),
        ("pharmacy:locations:write", "Create, update, and deactivate pharmacy service locations."),
        ("pharmacy:medications:read", "Search and view the medication concept master."),
        ("pharmacy:medications:write", "Create, update, and deactivate medication concepts, ingredients, routes, and synonyms."),
        ("pharmacy:products:read", "View pharmaceutical products and their Inventory item links."),
        ("pharmacy:products:write", "Create, update, and deactivate pharmaceutical products."),
        ("pharmacy:formulary:read", "View formulary status, restrictions, and decision history."),
        ("pharmacy:formulary:govern", "Record and supersede formulary decisions and their restrictions -- the governance side, distinct from reading the formulary."),
        ("pharmacy:alternatives:read", "View therapeutic and generic substitution relationships."),
        ("pharmacy:alternatives:write", "Maintain therapeutic and generic substitution relationships."),
        ("pharmacy:orders:read", "View the pharmacy order queue and order detail."),
        ("pharmacy:orders:manage", "Map an order to a catalog medication, route it to a pharmacy location, and re-grade its priority."),
        ("pharmacy:orders:progress", "Move an order along the queue board (HIS-062): start its review, mark it prepared, mark it ready for pickup. Verifying and dispensing stay their own grants -- the board refuses those moves."),
        ("pharmacy:orders:cross-facility:read", "See the pharmacy queue board across every facility rather than only the orders at your own site's locations. Without it the board is narrowed to the caller's facility, which is the safe default."),
        ("pharmacy:verification:read", "View the pharmacist verification context, history, and prescriber clarifications."),
        ("pharmacy:verification:perform", "Record a pharmacist verification, override findings, and raise or answer prescriber clarifications."),
        ("pharmacy:verify:override-stale-parameters", "Verify an order although a required patient parameter (weight, renal or hepatic function) is missing or older than the configured limit -- with a reason, per person, never by job title."),
        ("pharmacy:dispensing:read", "View dispenses and dispensable stock lots."),
        ("pharmacy:dispensing:dispense", "Finalize a dispense -- issues stock from Inventory, so it is a distinct grant from reading dispenses."),
        ("pharmacy:dispensing:deliver", "Record the ward hand-off of a dispense."),
        ("pharmacy:dispense:label", "Render dispense labels (one per line, GS1 DataMatrix) and resolve a scanned label to its dispense line."),
        ("pharmacy:dispense:reverse", "Reverse a finalized dispense as a correction inside the reversal window: stock restored, charge credited, controlled register entry witnessed."),
        ("pharmacy:returns:read", "View medication returns, waste, and what is still returnable against a dispense."),
        ("pharmacy:returns:record", "Record a medication return -- restocks or destroys stock, so it is a distinct grant from reading returns."),
        ("pharmacy:interventions:read", "View clinical pharmacy interventions and their acceptance statistics."),
        ("pharmacy:interventions:record", "Record a clinical pharmacy intervention and the prescriber's response."),
        ("pharmacy:controlled:read", "View the controlled-drug register, reconciliations, and discrepancies -- an enhanced-audit read (spec §47)."),
        ("pharmacy:controlled:reconcile", "Record and close a controlled-drug shift or daily count."),
        ("pharmacy:controlled:investigate", "Own, escalate, and resolve a controlled-drug discrepancy -- deliberately separate from counting, so the counter cannot close their own variance."),
        ("pharmacy:compounding:read", "View compounding formulas, orders, and preparation records."),
        ("pharmacy:compounding:author", "Draft and edit compounding formula versions."),
        ("pharmacy:compounding:publish", "Publish or retire a compounding formula version -- only a published version may be produced from, so this is a governance grant."),
        ("pharmacy:compounding:prepare", "Request a compounding order and record the preparation, consuming ingredient stock."),
        ("pharmacy:compounding:release", "Perform the independent final check and release or reject a preparation -- separate from preparing, because a self-check is not a check."),
        ("pharmacy:stock:read", "View real-time medication availability by pharmacy location (available, reserved, quarantined, damaged, expired, in transit), eligible lots, alternative locations and the low-stock, near-expiry and stock-out worklists -- read only; on-hand quantities are Inventory's to edit."),
        ("pharmacy:cds:read", "View how each kind of decision-support finding is presented here, and which rules judged a verification."),
        ("pharmacy:cds:govern", "Set how severe each kind of decision-support finding is treated as, and whether it interrupts the pharmacist."),
        ("pharmacy:break-glass:review", "Read the break-glass access list and record whether each reading was appropriate."),
        ("pharmacy:diagnostics:read", "See whether pharmacy’s outbound events and inbound subscriptions are moving."),
        ("pharmacy:credentials:read", "See which pharmacists are gated from verifying or dispensing, and why."),
        ("pharmacy:credentials:govern", "Suspend a pharmacist from pharmacy work, or lift a suspension once the licence is back."),
        ("pharmacy:substitution:read", "View the hospital's substitution rules and the acknowledgements waiting on prescribers."),
        ("pharmacy:substitution:govern", "Write the rules that say when a pharmacist may dispense an alternative."),
        ("pharmacy:substitution:request", "Ask a prescriber to agree to a substitution."),
        ("pharmacy:substitution:acknowledge", "Answer a pharmacy request to substitute — the prescriber's decision."),
        ("pharmacy:reconciliation:read", "View the pharmacist's medication reconciliation at admission, transfer and discharge."),
        ("pharmacy:reconciliation:record", "Take the medication history and record what happens to each medicine at a care transition."),
        ("pharmacy:discharge:read", "View the take-home medication plan and the discharge board."),
        ("pharmacy:discharge:record", "Build the take-home supply and record each medicine as handed over."),
        ("pharmacy:doses:read", "View the doses a ward did not give and the dose-level reconciliation for an order."),
        ("pharmacy:doses:reconcile", "Say what happened to a dose the ward did not give: returned, wasted, the dispense reversed, or nothing needed."),
        ("pharmacy:returns:govern", "Set what this facility will put back on the shelf: the time out of refrigerated storage, the return window and whether packaging must be confirmed intact."),
        ("pharmacy:attachments:read", "View and download documents attached to pharmacy records. Each download is recorded; a restricted classification also needs its own permission."),
        ("pharmacy:attachments:write", "Attach a document to a pharmacy record, or replace one with a new version. The classification's own permission is needed as well."),
        ("pharmacy:routing:read", "View the service-routing rules and try an order against them without changing anything."),
        ("pharmacy:routing:govern", "Write the rules that decide which pharmacy an order goes to, and set a location's hours and after-hours fallback."),
        ("pharmacy:after-hours:read", "View the report of pharmacy actions taken while a location was closed."),
        ("pharmacy:controlled:authorize", "Grant or withdraw a role's authorization for controlled drugs of a schedule at a location -- the custody matrix, separate from using the screens."),
        ("pharmacy:controlled:destroy", "Collect controlled stock for destruction, move it to the destruction store, and record the witnessed destruction."),
        ("pharmacy:case-supply:read", "View what was supplied to a surgical case and how it was accounted for."),
        ("pharmacy:case-supply:write", "Open a case supply record and issue medicines to a theatre."),
        ("pharmacy:case-supply:count", "Count a case back, reconcile it, and close it. A controlled line reaches the register here."),
        ("pharmacy:destruction:read", "View destruction batches for ordinary waste and the waste report."),
        ("pharmacy:destruction:write", "Open a destruction batch, add lines to it, and file its certificate."),
        ("pharmacy:destruction:authorise", "Authorise a destruction batch and carry it out. The stock leaves the ledger here and does not come back."),
        ("pharmacy:controlled:export", "Export a controlled-drug register report. Every export is itself recorded: who, what range, how many rows."),
        ("pharmacy:stewardship:read", "View the antimicrobial stewardship worklist, the courses behind it and the utilization dashboard."),
        ("pharmacy:stewardship:record", "Record an antimicrobial course -- indication, culture, planned duration -- and stop one with a coded reason."),
        ("pharmacy:stewardship:govern", "Set the stewardship policy: which antimicrobial levels need approval, the review interval and the duration ceiling."),
        ("pharmacy:dose-calculations:read", "View the dose-safety calculations recorded against an order: the inputs, the method, and what the limits said."),
        ("pharmacy:dose-calculations:record", "Run and record a dose-safety calculation -- renal function, paediatric limits and infusion rate -- against an order."),
        ("pharmacy:parameter-policy:govern", "Set how old a weight or a laboratory result may be per risk class, whether a stale one may be overridden, and which renal equation is used."),
        ("pharmacy:high-alert:read", "View look-alike groups, the high-alert control policy and the override history."),
        ("pharmacy:high-alert:govern", "Define look-alike groups and their approved tall-man spellings, and set which control each class of risky medicine needs."),
        ("pharmacy:authorizations:read", "View non-formulary, restricted-medication, formulary-change and emergency-override requests and where they stand."),
        ("pharmacy:authorizations:request", "Raise a request for a decision outside pharmacy -- a non-formulary medicine, a restricted one, or a change to the formulary."),
        ("pharmacy:authorizations:emergency-override", "Set a medication restriction aside now, with a mandatory reason and a review raised after the fact."),
        ("pharmacy:authorizations:return", "Send an authorization request back to the requester for more information. Not a denial: the request stays open and is resubmitted as a new version."),
        ("pharmacy:pickup:read", "View the outpatient pickup queue: who is waiting, for what, and what is ready."),
        ("pharmacy:pickup:board", "Read the waiting-area board -- ticket numbers and readiness only, no patient details."),
        ("pharmacy:pickup:manage", "Issue and call pickup ticket numbers."),
        ("pharmacy:pickup:handover", "Hand a dispense over at the counter, recording who took it and how they were identified."),
        ("pharmacy:counseling:read", "View counselling records and whether a dispense needs counselling."),
        ("pharmacy:counseling:record", "Record a counselling episode, or that the patient declined it."),
        ("pharmacy:counseling:govern", "Set when counselling is required, and write and publish patient leaflets."),
        ("pharmacy:outpatient:read", "View outpatient prescriptions: quantity, refills used and left, validity window and refill history."),
        ("pharmacy:outpatient:manage", "Turn an outpatient order into a prescription -- quantity per fill, repeats and validity -- and void one."),
        ("pharmacy:outpatient:enter-external", "Enter a prescription written outside this hospital from paper, where the facility's policy allows it."),
        ("pharmacy:outpatient:override-refill", "Fill past a refill-too-soon or duplicate-dispense refusal with a coded reason -- a pharmacist's judgement, recorded."),
        ("pharmacy:outpatient:govern", "Set the outpatient dispensing policy: refill tolerance, duplicate window, validity default, refill ceiling and whether paper prescriptions may be entered."),
        ("pharmacy:dispensing:retrospective-correction", "Record a dispense against an order the prescriber has discontinued -- for a dose that physically left the shelf before the stop arrived. Needs a coded reason and is meant to be rare."),
        ("pharmacy:label-templates:read", "View the label layouts configured for each class of pharmacy label."),
        ("pharmacy:label-templates:govern", "Create and edit label layouts: which blocks a class of label carries, its size and language order."),
        ("pharmacy:devices:read", "See the registered pharmacy devices -- label printers, dispensing cabinets, carousels -- and what has been sent to each."),
        ("pharmacy:devices:dispatch", "Send a command to a device, and run the reconciliation that times out one nobody acknowledged."),
        ("pharmacy:devices:acknowledge", "Confirm, as a device or its middleware, that a command was carried out. Held by the integration account, not by a person."),
        ("pharmacy:devices:govern", "Register a device, point it at an endpoint, and set how long it may take to answer."),
        ("pharmacy:oncology-protocols:read", "View the approved chemotherapy regimen library: protocols, their versions, treatment days and dose bands."),
        ("pharmacy:oncology-protocols:author", "Draft and edit a chemotherapy regimen version -- its cycle length, treatment days and dose bands."),
        ("pharmacy:oncology-protocols:publish", "Approve a chemotherapy regimen for treatment, or withdraw one -- only a published version may be treated under, so this is a governance grant."),
        ("pharmacy:oncology-protocols:deviate", "Record the coded clinical reason for a dose outside the regimen's band. The second check that confirms it is a separate grant, held by whoever releases the preparation."),
        ("pharmacy:environment:read", "View clean-room work areas, their limits, the environmental readings taken in them and the excursions those raised."),
        ("pharmacy:environment:record", "Write down what the clean-room gauges said -- temperature, pressure, particle counts -- for a work area."),
        ("pharmacy:environment:decide", "Judge what an out-of-specification clean-room period means for the batches compounded during it: release them, or hold them."),
        ("pharmacy:environment:govern", "Configure clean-room work areas: their limits, how long a reading stays valid, and whether a missing reading stops a release."),
        ("pharmacy:cold-chain:read", "View cold-chain reviews raised by a temperature excursion, and the outpatient hand-off records."),
        ("pharmacy:cold-chain:decide", "Judge whether stock that sat through an excursion is still usable -- release it, or withdraw it from use."),
        ("pharmacy:kits:read", "View emergency carts, code carts and procedure kits: their contents, seals, and what is about to expire inside them."),
        ("pharmacy:kits:assemble", "Fill and seal a cart or kit, issuing its contents out of pharmacy stock."),
        ("pharmacy:kits:use", "Break a kit's seal for a case, and count it back in afterwards."),
        ("pharmacy:kits:govern", "Approve the standard contents of a cart or kit."),
        ("pharmacy:floor-stock:read", "View ward floor-stock lists, what each ward holds against its par levels, and the top-ups sent to it."),
        ("pharmacy:floor-stock:replenish", "Run a floor-stock replenishment (which creates the Inventory transfer) and confirm receipt on the ward."),
        ("pharmacy:floor-stock:govern", "Approve what a ward may hold on the floor: the products, their par and maximum levels, and who answers for them."),
        ("pharmacy:acceptance:read", "View medication lots awaiting a pharmacist's acceptance at goods receipt, and the decisions already recorded."),
        ("pharmacy:acceptance:record", "Accept or reject a received medication lot on pharmaceutical grounds -- an acceptance makes the lot dispensable, a rejection quarantines it."),
        ("pharmacy:acceptance:govern", "Set which medication lines need pharmaceutical acceptance, and what evidence the pharmacist must have seen."),
        ("pharmacy:replenishment:read", "View and recalculate the pharmacy's replenishment recommendations -- what is under its reorder point, at what dispensing velocity, and what it would take to restore par."),
        ("pharmacy:replenishment:request", "Turn selected recommendations into a department requisition addressed to the supplying store -- the request itself, which Inventory then fulfils."),
        ("pharmacy:shortages:read", "View the medication shortage board and its alternatives."),
        ("pharmacy:shortages:manage", "Declare, revise and resolve a medication shortage -- a governance decision, not a stock reading."),
        ("pharmacy:recalls:read", "View which dispensed doses and compounded batches a recall reached."),
        ("pharmacy:recalls:manage", "Trace a recall to the patients who received it and record retrieval, destruction or contact."),
        ("pharmacy:analytics:read", "View the pharmacy dashboards, turnaround, consumption and workload analytics."),
        ("pharmacy:alerts:read", "See which roles an alertable pharmacy event (recall follow-up, restricted antimicrobial, shortage, controlled-drug discrepancy) is routed to.")
    ];

    private const string AdministratorRoleName = "Administrator";

    /// <summary>
    /// Baseline self-service roles (spec §90/§91). Kept separate from the single "Administrator"
    /// role-holds-everything shape used everywhere else in this codebase so ESS/MSS access can be
    /// granted broadly without also granting the full underlying admin permission for every module
    /// ESS/MSS composes -- see the Phase 13 roadmap note on why a role (not a bespoke grant mechanism)
    /// is the cleanest fit for "every authenticated user with a linked employee should have this."
    /// "Manager" includes every ESS permission too, since a manager is also an employee.
    /// </summary>
    internal static readonly (string Name, string Description, string[] PermissionCodes)[] BaselineRoles =
    [
        // The four workflow codes are the ones the personal-inbox handlers actually require, and they
        // replace "hr:workflows:access" (HIS-222). That code described exactly these capabilities --
        // "decide workflow steps assigned to you, delegate your approvals, and view your pending
        // approvals" -- and was enforced NOWHERE, while every handler behind those words is gated on
        // workflow:*. So both baseline roles read as though they granted the inbox and granted nothing:
        // no seeded role held a single workflow:tasks code, and only Administrator (who holds everything
        // by construction) could list, claim, decide, complete or comment on a task assigned to them.
        //
        // Deliberately NOT included: workflow:instances:* and any definitions code. Those are authoring
        // and administrative -- starting or cancelling an instance, publishing a definition -- and the
        // retired code never claimed them. Self-service means acting on what is assigned to you.
        ("Employee", "Baseline self-service access for every employee with a linked account.",
            ["module:hr", "hr:ess:access",
             "workflow:tasks:read", "workflow:tasks:act", "workflow:delegations:manage", "workflow:notifications:read"]),
        ("Manager", "Adds Manager Self-Service access on top of the baseline Employee role.",
            ["module:hr", "hr:ess:access", "hr:mss:access",
             "workflow:tasks:read", "workflow:tasks:act", "workflow:delegations:manage", "workflow:notifications:read"]),

        // Not automatically granted to anyone (spec §90 role model, §51 representative role list): these
        // exist only so an administrator can assign them to real payroll/finance staff, which is what lets
        // the "hr-payroll-run-approval" shared workflow definition actually resolve a task assignee for its
        // two maker/checker stages -- see HrPayrollWorkflowCodes' doc comments. Deliberately excludes any
        // occupational-health/disciplinary/unrelated-HR permission per the spec's role-boundary table.
        ("Payroll Officer", "Reviews a calculated payroll run before it goes to Finance for final authorization.",
            ["module:hr", "hr:payroll-runs:read", "hr:payroll-runs:write", "hr:payslips:read"]),
        ("Payroll Finalizer", "Gives the final authorization on a payroll run before it becomes immutable -- segregated from routine data entry.",
            ["module:hr", "hr:payroll-runs:read", "hr:payroll-runs:write", "hr:payslips:read", "hr:bank-payments:read", "hr:bank-payments:write"]),

        // Not automatically granted to anyone (same rationale as the payroll pair above): these let an
        // administrator assign real HR/finance/executive staff to the three review stages the
        // "hr-requisition-approval" shared workflow definition resolves by role -- see
        // HrRequisitionWorkflowCodes' doc comments. The department-manager stage needs no role since it
        // resolves the hiring manager's own manager from org data instead.
        // Reused unchanged as the HR stage of attendance adjustment requests (see
        // HrAttendanceAdjustmentWorkflowCodes.HrReviewerRole's doc comment) -- one real-world HR Officer
        // role, not a bespoke one per HR entity it reviews.
        ("HR Officer", "Reviews a recruitment requisition after the hiring manager's own manager approves it, and applies HR-cleared attendance adjustments.",
            ["module:hr", "hr:requisitions:read", "hr:requisitions:write", "hr:attendance-adjustments:read", "hr:attendance-adjustments:write"]),
        // One real-world Finance department role reused across every HR entity whose approval chain has a
        // finance stage -- not a bespoke role per entity. Currently backs the requisition budget stage and
        // the expense-claim reimbursement stage (see HrExpenseClaimWorkflowCodes.FinanceReviewerRole's doc
        // comment); grant set grows as more finance-stage entities are migrated onto the platform.
        ("Finance Approver", "Approves the finance stage of recruitment requisitions and expense claims.",
            ["module:hr", "hr:requisitions:read", "hr:requisitions:write", "hr:expense-claims:read", "hr:expense-claims:write"]),
        ("Executive Approver", "Gives the final headcount authorization on a recruitment requisition before it can be published.",
            ["module:hr", "hr:requisitions:read", "hr:requisitions:write"]),

        // Not automatically granted to anyone (same rationale as the two pairs above): these let an
        // administrator assign real credentialing/medical staff to the four role-resolved stages the
        // "hr-privilege-approval" shared workflow definition needs -- see HrPrivilegeWorkflowCodes' doc
        // comments. The department-head stage needs no role since it resolves the employee's own manager
        // from org data instead. "Credentialing Officer" matches the spec's own §51 representative role
        // name exactly.
        ("Credentialing Officer", "Verifies credentials and reviews the first stage of a clinical privilege request.",
            ["module:hr", "hr:credentials:read", "hr:credentials:write", "hr:privileges:read", "hr:privileges:write"]),
        ("Medical Director", "Reviews a clinical privilege request after credentialing and department-head review.",
            ["module:hr", "hr:privileges:read", "hr:privileges:write"]),
        ("Credentials Committee Chair", "Decides the Credentials Committee stage of a clinical privilege request on the committee's behalf.",
            ["module:hr", "hr:privileges:read", "hr:privileges:write"]),
        ("Medical Executive Committee Chair", "Gives the final authorization on a clinical privilege request before the grant is created.",
            ["module:hr", "hr:privileges:read", "hr:privileges:write"]),

        // The remaining seven of spec §51's exact 13-role representative table -- Employee, Direct Manager
        // (seeded above as "Manager"), HR Officer, Payroll Officer, Payroll Finalizer, and Credentialing
        // Officer were already covered by name. None of these seven back a workflow-platform resolver step
        // today (unlike the roles above) -- they exist purely so an administrator can assign the spec's own
        // named role to real staff, granted to nobody by default like every other role in this list. Each
        // permission set is scoped to that row's exact "Typical Capabilities" column and deliberately
        // excludes its "Restricted/Excluded by Default" column.
        ("HR Manager/Director", "Broader HR administration, policy oversight, and reports -- infrastructure/system admin rights do not automatically follow.",
            ["module:hr", "hr:employees:read", "hr:employees:write", "hr:org-units:read", "hr:org-units:write",
             "hr:leave-policies:read", "hr:leave-policies:write", "hr:end-of-service-policies:read", "hr:end-of-service-policies:write",
             "hr:scheduling-policies:read", "hr:scheduling-policies:write", "hr:reports:read", "hr:reports:cross-facility:read"]),
        ("Recruiter", "Vacancies, candidates, interviews, and offers -- no employee payroll/disciplinary data.",
            ["module:hr", "hr:requisitions:read", "hr:candidates:read", "hr:candidates:write", "hr:applications:read", "hr:applications:write",
             "hr:offers:read", "hr:offers:write"]),
        ("Scheduler/Workforce Coordinator", "Rosters, coverage, shifts, and on-call -- no salary/bank data or restricted personnel files.",
            ["module:hr", "hr:shifts:read", "hr:shifts:write", "hr:rostering:read", "hr:rostering:write",
             "hr:on-call:read", "hr:on-call:write", "hr:call-back:read", "hr:call-back:write",
             "hr:shift-marketplace:read", "hr:shift-marketplace:write"]),
        ("Occupational Health User", "Restricted compliance/fitness records -- no payroll or unrelated HR case detail.",
            ["module:hr", "hr:occupational-health:read", "hr:occupational-health:write", "hr:occupational-health:details:read",
             "hr:vaccinations:read", "hr:vaccinations:write", "hr:exposure-incidents:read", "hr:exposure-incidents:write"]),
        ("Employee Relations User", "Restricted cases, grievances, and disciplinary actions -- no occupational health or payroll unless separately authorized.",
            ["module:hr", "hr:disciplinary:read", "hr:disciplinary:write", "hr:disciplinary:case-notes:read",
             "hr:grievances:read", "hr:grievances:write", "hr:grievances:restricted:read"]),
        ("HR Auditor/Read Only", "Authorized read/report/audit scope -- no mutations anywhere; sensitive fields stay out of scope unless separately granted.",
            ["module:hr", "hr:employees:read", "hr:org-units:read", "hr:contracts:read", "hr:requisitions:read",
             "hr:candidates:read", "hr:applications:read", "hr:offers:read", "hr:credentials:read", "hr:privileges:read",
             "hr:payroll-runs:read", "hr:payslips:read", "hr:disciplinary:read", "hr:grievances:read",
             "hr:occupational-health:read", "hr:reports:read", "audit:log:read"]),
        ("Technical Administrator", "Service/infrastructure configuration as assigned -- no implicit business access to payroll, health, discipline, or documents.",
            ["module:shell", "admin:users:create", "admin:users:read", "admin:users:update",
             "admin:roles:create", "admin:roles:read", "admin:roles:update", "admin:roles:assign", "admin:audit:read",
             "module:workflow", "workflow:definitions:manage", "workflow:definitions:publish"]),

        // ---- Inventory ---------------------------------------------------------------------------
        //
        // Not automatically granted to anyone, same as the payroll and requisition roles above: they
        // exist so an administrator can assign real supply-chain staff. Until this block existed the
        // 111 inventory codes were seeded into the catalog and held by nobody but Administrator, so
        // every permission-gated control in the module was invisible to every other user -- the module
        // was effectively single-role.
        //
        // The split across six roles is segregation of duties, not convenience. Four pairs are kept
        // apart on purpose and InventorySeederTests asserts no single role holds both halves:
        // requisitions write/approve, contracts write/approve, quotations write/award, and
        // adjustments write/authorize. The same reasoning splits raising a disposal from approving it.
        ("Storekeeper", "Day-to-day warehouse operations: receive, issue, move, count, and raise the corrections those turn up.",
            ["module:inventory", "inventory:dashboard:read", "facility:map:read",
             "inventory:items:read", "inventory:item-categories:read", "inventory:item-tags:read",
             "inventory:units-of-measure:read", "inventory:unit-conversions:read", "inventory:stock-lots:read",
             "inventory:warehouses:read", "inventory:warehouse-locations:read",
             "inventory:ledger:read", "inventory:issues:read", "inventory:reports:read",
             "inventory:goods-receipts:read", "inventory:goods-receipts:write",
             "inventory:asn:read", "inventory:asn:receive",
             "inventory:transfers:read", "inventory:transfers:write", "inventory:transfers:receive",
             "inventory:department-requisitions:read",
             "inventory:picking:read", "inventory:picking:write", "inventory:picking:issue",
             "inventory:cycle-counts:read", "inventory:cycle-counts:write",
             "inventory:adjustments:read", "inventory:adjustments:write",
             "inventory:disposals:read", "inventory:disposals:write",
             "inventory:returns:read", "inventory:returns:write",
             "inventory:barcodes:read", "inventory:labels:read", "inventory:kanban:signal",
             "inventory:rfid:read", "inventory:rfid:write",
             "inventory:equipment:read", "inventory:equipment:transfer"]),

        // Raises demand and places orders. Deliberately cannot approve a requisition, award a quotation,
        // approve a contract, or amend/confirm/close a PO -- a buyer who can also approve their own
        // orders is the most common purchasing-fraud shape, and those codes live on the manager below.
        ("Purchasing Officer", "Raises requisitions, runs RFQs, captures quotations and places purchase orders -- without approving any of them.",
            ["module:inventory", "inventory:dashboard:read", "facility:map:read",
             "inventory:items:read", "inventory:manufacturers:read", "inventory:reports:read", "inventory:ledger:read",
             "inventory:suppliers:read", "inventory:suppliers:write",
             "inventory:supplier-items:read", "inventory:supplier-items:write",
             "inventory:requisitions:read", "inventory:requisitions:write", "inventory:requisitions:submit",
             "inventory:rfqs:read", "inventory:rfqs:write",
             "inventory:quotations:read", "inventory:quotations:write",
             "inventory:purchase-orders:read", "inventory:purchase-orders:write", "inventory:purchase-orders:update",
             "inventory:asn:read", "inventory:asn:write",
             "inventory:contracts:read", "inventory:contracts:write",
             "inventory:invoice-matching:read", "inventory:invoice-matching:write"]),

        // The approval half of purchasing, and only that half: no :write anywhere it approves. Also
        // holds cost:view, because judging whether a price is acceptable needs the cost basis a buyer
        // does not require. quotations:award-expired stays off it -- see the exception list below.
        ("Purchasing Manager", "Approves requisitions, awards quotations, approves contracts and closes purchase orders -- segregated from raising them.",
            ["module:inventory", "inventory:dashboard:read", "facility:map:read",
             "inventory:items:read", "inventory:reports:read", "inventory:analytics:read", "inventory:cost:view",
             "inventory:suppliers:read", "inventory:suppliers:scorecard",
             "inventory:requisitions:read", "inventory:requisitions:approve",
             "inventory:rfqs:read", "inventory:quotations:read", "inventory:quotations:award",
             "inventory:purchase-orders:read", "inventory:purchase-orders:amend",
             "inventory:purchase-orders:confirm", "inventory:purchase-orders:close",
             "inventory:contracts:read", "inventory:contracts:approve"]),

        // Everything between the delivery arriving and the stock being fit to issue. Holds
        // quarantine:release because releasing quarantined stock is the same judgement as passing the
        // inspection that quarantined it, not a separate approval stage.
        ("Receiving & QA Inspector", "Inspects deliveries, quarantines and releases stock, raises supplier returns, and monitors cold chain.",
            ["module:inventory", "inventory:dashboard:read", "facility:map:read",
             "inventory:items:read", "inventory:warehouses:read", "inventory:stock-lots:read", "inventory:reports:read",
             "inventory:goods-receipts:read", "inventory:goods-receipts:write",
             "inventory:asn:read", "inventory:asn:receive",
             "inventory:inspect:read", "inventory:inspect:write", "inventory:quarantine:release",
             "inventory:supplier-returns:read", "inventory:supplier-returns:write",
             "inventory:coldchain:read", "inventory:coldchain:record", "inventory:coldchain:review",
             "inventory:recalls:read",
             "inventory:equipment:read"]),

        // The narrowest role: a ward or theatre clerk who asks central stores for stock and reserves
        // what a scheduled case needs. Read-only elsewhere, and no access to purchasing at all.
        ("Department Requester", "Requests stock from central stores and reserves it for a patient or procedure.",
            ["module:inventory", "inventory:dashboard:read", "facility:map:read",
             "inventory:items:read", "inventory:reports:read", "inventory:parlevels:read",
             "inventory:department-requisitions:read", "inventory:department-requisitions:write",
             "inventory:reservations:read", "inventory:reservations:write"]),

        // Owns stock integrity and the compliance documents. Authorizes the adjustments and approves the
        // disposals the Storekeeper raises -- holding neither :write -- and owns recalls, classification,
        // par levels and consignment settlement.
        ("Inventory Controller", "Authorizes adjustments, approves disposals, manages recalls, classification and replenishment policy.",
            ["module:inventory", "inventory:dashboard:read", "facility:map:read",
             "inventory:items:read", "inventory:warehouses:read", "inventory:stock-lots:read",
             "inventory:ledger:read", "inventory:ledger:write", "inventory:cycle-counts:read",
             "inventory:reports:read", "inventory:analytics:read", "inventory:cost:view",
             "inventory:adjustments:read", "inventory:adjustments:authorize",
             "inventory:disposals:read", "inventory:disposals:approve", "inventory:disposals:dispose",
             "inventory:recalls:read", "inventory:recalls:write", "inventory:recalls:activate",
             "inventory:classification:read", "inventory:classification:run", "inventory:classification:write",
             "inventory:parlevels:read", "inventory:parlevels:write", "inventory:replenishment:plan",
             "inventory:picking-policies:read", "inventory:picking-policies:write",
             "inventory:consignment:read", "inventory:consignment:write",
             "inventory:consignment:consume", "inventory:consignment:settle",
             "inventory:returns:read", "inventory:returns:post",
             "inventory:alert-rules:read", "inventory:alert-rules:manage",
             "inventory:equipment:read", "inventory:equipment:write"]),

        // ---- Pharmacy (HIS-058; the first two roles began as HIS-057's alert recipients) ----------
        //
        // Four roles, cut along the plan's separation of duties: a technician prepares, a pharmacist
        // verifies and finalizes, a manager governs the catalogue and the registers, infection
        // control watches stewardship. PharmacyRoleModelTests holds the line: every pharmacy:* code
        // is on a role below or listed in IntentionallyUnassignedPharmacyPermissions, and no role may
        // both perform and check the same act (compounding prepare/release, controlled-drug
        // count/investigation) -- "nobody checks their own work".

        // Verifies orders, finalizes dispenses, records returns and interventions, does the
        // controlled-drug counts, and is the independent final check on a compounded preparation.
        // Does not prepare compounds (that would make the check a self-check) and does not
        // investigate count variances (the counter cannot close their own variance).
        ("Pharmacist", "Verifies orders, finalizes dispenses, records returns and interventions, counts controlled drugs and releases compounded preparations.",
            ["module:pharmacy", "pharmacy:reference-data:read", "pharmacy:locations:read",
             "pharmacy:medications:read", "pharmacy:products:read", "pharmacy:formulary:read",
             "pharmacy:alternatives:read",
             "pharmacy:orders:read", "pharmacy:orders:manage", "pharmacy:orders:progress",
             "pharmacy:verification:read", "pharmacy:verification:perform",
             "pharmacy:dispensing:read", "pharmacy:dispensing:dispense", "pharmacy:dispensing:deliver",
             "pharmacy:dispensing:retrospective-correction",
             "pharmacy:outpatient:read", "pharmacy:outpatient:manage",
             "pharmacy:outpatient:enter-external", "pharmacy:outpatient:override-refill",
             "pharmacy:pickup:read", "pharmacy:pickup:board", "pharmacy:pickup:manage", "pharmacy:pickup:handover",
             "pharmacy:counseling:read", "pharmacy:counseling:record",
             "pharmacy:authorizations:read", "pharmacy:authorizations:request",
             "pharmacy:authorizations:emergency-override", "pharmacy:authorizations:return",
             "pharmacy:high-alert:read", "pharmacy:cds:read",
             "pharmacy:dose-calculations:read", "pharmacy:dose-calculations:record",
             "pharmacy:stewardship:read", "pharmacy:stewardship:record",
             "pharmacy:routing:read", "pharmacy:after-hours:read",
             "pharmacy:attachments:read", "pharmacy:attachments:write",
             "pharmacy:doses:read", "pharmacy:doses:reconcile",
             "pharmacy:reconciliation:read", "pharmacy:reconciliation:record",
             "pharmacy:substitution:read", "pharmacy:substitution:request",
             "pharmacy:discharge:read", "pharmacy:discharge:record",
             "pharmacy:dispense:label",
             "pharmacy:returns:read", "pharmacy:returns:record",
             "pharmacy:interventions:read", "pharmacy:interventions:record",
             "pharmacy:controlled:read", "pharmacy:controlled:reconcile", "pharmacy:controlled:destroy",
             // Ordinary waste is a pharmacist's own work and deliberately does NOT need the
             // controlled-drug rights above it (HIS-124): requiring those to bin expired
             // paracetamol would push controlled-drug access at people who do not need it.
             "pharmacy:case-supply:read", "pharmacy:case-supply:write", "pharmacy:case-supply:count",
             "pharmacy:destruction:read", "pharmacy:destruction:write", "pharmacy:destruction:authorise",
             "pharmacy:compounding:read", "pharmacy:compounding:release",
             "pharmacy:stock:read",
             "pharmacy:replenishment:read", "pharmacy:replenishment:request",
             "pharmacy:acceptance:read", "pharmacy:acceptance:record",
             "pharmacy:floor-stock:read", "pharmacy:floor-stock:replenish",
             "pharmacy:kits:read", "pharmacy:kits:assemble", "pharmacy:kits:use",
             "pharmacy:cold-chain:read", "pharmacy:cold-chain:decide",
             "pharmacy:environment:read", "pharmacy:environment:decide",
             "pharmacy:oncology-protocols:read", "pharmacy:oncology-protocols:deviate",
             "pharmacy:devices:read", "pharmacy:devices:dispatch",
             "pharmacy:label-templates:read",
             "pharmacy:shortages:read", "pharmacy:recalls:read", "pharmacy:analytics:read",
             "pharmacy:alerts:read"]),

        // Prepares: fills under a pharmacist's verification, hands dispenses to the ward, prints
        // labels, does the shift counts, compounds what a formula says. Never verifies, never
        // finalizes a dispense, never releases a preparation -- those are the pharmacist's checks on
        // the technician's work.
        ("Pharmacy Technician", "Prepares and delivers dispenses, prints labels, counts controlled drugs and compounds preparations under a pharmacist's check.",
            ["module:pharmacy", "pharmacy:reference-data:read", "pharmacy:locations:read",
             "pharmacy:medications:read", "pharmacy:products:read",
             "pharmacy:orders:read", "pharmacy:orders:progress",
             "pharmacy:dispensing:read", "pharmacy:dispensing:deliver",
             "pharmacy:dispense:label",
             "pharmacy:returns:read",
             "pharmacy:controlled:read", "pharmacy:controlled:reconcile",
             "pharmacy:compounding:read", "pharmacy:compounding:prepare",
             "pharmacy:attachments:read", "pharmacy:attachments:write",
             "pharmacy:stock:read", "pharmacy:replenishment:read", "pharmacy:acceptance:read",
             "pharmacy:floor-stock:read", "pharmacy:floor-stock:replenish",
             "pharmacy:kits:read", "pharmacy:kits:assemble", "pharmacy:kits:use",
             "pharmacy:cold-chain:read", "pharmacy:label-templates:read",
             "pharmacy:environment:read", "pharmacy:environment:record",
             "pharmacy:oncology-protocols:read",
             "pharmacy:devices:read", "pharmacy:devices:dispatch",
             "pharmacy:outpatient:read",
             "pharmacy:pickup:read", "pharmacy:pickup:board", "pharmacy:pickup:manage", "pharmacy:pickup:handover",
             "pharmacy:counseling:read", "pharmacy:high-alert:read", "pharmacy:cds:read",
             "pharmacy:shortages:read", "pharmacy:recalls:read"]),

        // Governs: the medication catalogue, products, locations, formulary and substitution rules,
        // formula authoring and publication, shortages, recalls, controlled-drug investigations and
        // who is alerted about what. Reads the operational screens; does not count (would collide
        // with investigating) and does not verify or dispense. The alert rules live on the inventory
        // settings page, hence the module:inventory entry.
        ("Pharmacy Manager", "Governs the medication catalogue, formulary, compounding formulas, shortages, recalls, controlled-drug investigations and alert routing.",
            ["module:pharmacy", "pharmacy:reference-data:read",
             "pharmacy:locations:read", "pharmacy:locations:write",
             "pharmacy:medications:read", "pharmacy:medications:write",
             "pharmacy:products:read", "pharmacy:products:write",
             "pharmacy:formulary:read", "pharmacy:formulary:govern",
             "pharmacy:alternatives:read", "pharmacy:alternatives:write",
             "pharmacy:orders:read", "pharmacy:orders:cross-facility:read", "pharmacy:verification:read",
             "pharmacy:dispensing:read", "pharmacy:returns:read", "pharmacy:returns:govern", "pharmacy:interventions:read",
             "pharmacy:doses:read", "pharmacy:reconciliation:read", "pharmacy:discharge:read",
             "pharmacy:substitution:read", "pharmacy:substitution:govern",
             "pharmacy:credentials:read", "pharmacy:credentials:govern",
             "pharmacy:break-glass:review", "pharmacy:diagnostics:read",
             "pharmacy:controlled:read", "pharmacy:controlled:investigate",
             "pharmacy:controlled:authorize", "pharmacy:controlled:export",
             "pharmacy:compounding:read", "pharmacy:compounding:author", "pharmacy:compounding:publish",
             "pharmacy:analytics:read", "pharmacy:stock:read",
             "pharmacy:replenishment:read", "pharmacy:replenishment:request",
             "pharmacy:acceptance:read", "pharmacy:acceptance:record", "pharmacy:acceptance:govern",
             "pharmacy:floor-stock:read", "pharmacy:floor-stock:replenish", "pharmacy:floor-stock:govern",
             "pharmacy:kits:read", "pharmacy:kits:assemble", "pharmacy:kits:use", "pharmacy:kits:govern",
             "pharmacy:cold-chain:read", "pharmacy:cold-chain:decide",
             "pharmacy:environment:read", "pharmacy:environment:govern", "pharmacy:environment:decide",
             "pharmacy:oncology-protocols:read", "pharmacy:oncology-protocols:author", "pharmacy:oncology-protocols:publish",
             "pharmacy:devices:read", "pharmacy:devices:govern",
             "pharmacy:label-templates:read", "pharmacy:label-templates:govern",
             "pharmacy:outpatient:read", "pharmacy:outpatient:govern",
             "pharmacy:pickup:read", "pharmacy:pickup:board",
             "pharmacy:counseling:read", "pharmacy:counseling:govern",
             "pharmacy:authorizations:read", "pharmacy:authorizations:request",
             "pharmacy:authorizations:return",
             "pharmacy:high-alert:read", "pharmacy:high-alert:govern",
             "pharmacy:cds:read", "pharmacy:cds:govern",
             "pharmacy:dose-calculations:read", "pharmacy:parameter-policy:govern",
             "pharmacy:stewardship:read", "pharmacy:stewardship:govern",
             "pharmacy:routing:read", "pharmacy:routing:govern", "pharmacy:after-hours:read",
             "pharmacy:attachments:read", "pharmacy:attachments:write",
             "pharmacy:shortages:read", "pharmacy:shortages:manage",
             "pharmacy:recalls:read", "pharmacy:recalls:manage",
             "pharmacy:alerts:read",
             "module:inventory", "inventory:dashboard:read",
             "inventory:alert-rules:read", "inventory:alert-rules:manage"]),

        // Antimicrobial stewardship and outbreak follow-up: sees the queue and the recall trace, acts
        // on neither directly -- the authorization is recorded by the verifying pharmacist.
        ("Infection Control", "Antimicrobial stewardship and recall follow-up oversight.",
            ["module:pharmacy", "pharmacy:reference-data:read", "pharmacy:medications:read",
             "pharmacy:orders:read", "pharmacy:verification:read",
             "pharmacy:stewardship:read", "pharmacy:interventions:read",
             "pharmacy:recalls:read", "pharmacy:shortages:read", "pharmacy:analytics:read",
             "pharmacy:alerts:read"])
    ];

    /// <summary>
    /// Pharmacy codes deliberately held by no baseline role (HIS-058). Each is an authorized
    /// exception granted per person and audited, never bundled into a job title.
    /// PharmacyRoleModelTests asserts every pharmacy code is either reachable from a baseline role
    /// or listed here.
    /// </summary>
    /// <summary>
    /// Every permission this seeder creates, in one place so it can be checked (HIS-202).
    ///
    /// <para>
    /// It was an inline <c>Concat</c> chain inside the seeding method, which meant a guard asserting that
    /// every demanded permission exists would have had to write the chain out a second time -- and a second
    /// copy of a list is a list that can disagree with the first. <c>GetPharmacyStatusForPatientQuery</c>
    /// demanded <c>emr:medication-orders:read</c>, a code nothing here creates, and was therefore 403 for
    /// every user including Administrator; <c>DemandedPermissionCodeSeedingTests</c> is what makes that
    /// impossible to merge again, and it reads this property.
    /// </para>
    /// </summary>
    internal static IEnumerable<(string Code, string Description)> PermissionCatalog =>
        ModulePermissions.Concat(AdminPermissions).Concat(FacilityPermissions).Concat(EmrPermissions).Concat(HrPermissions).Concat(InventoryPermissions)
            .Concat(BillingPermissions).Concat(AuditLogPermissions).Concat(WorkflowPermissions).Concat(PharmacyPermissions);

    internal static readonly string[] IntentionallyUnassignedPharmacyPermissions =
    [
        // Verifying an order although a required patient parameter is stale (HIS-055): a documented
        // clinical override per verification, not something a job title carries.
        "pharmacy:verify:override-stale-parameters",
        // Reversing a finalized dispense as a correction (HIS-056): undoes stock, charge and register
        // in one act, so it is granted per person to a named senior pharmacist.
        "pharmacy:dispense:reverse",
        // Agreeing to a substitution (HIS-097) is the PRESCRIBER's act, and no pharmacy job title
        // carries it -- the whole point of the record is that somebody outside pharmacy answered.
        // It belongs on the clinical roles, which are not pharmacy's to write.
        "pharmacy:substitution:acknowledge",
        // Confirming that a device carried out a command (HIS-115) is the MACHINE's act, not a
        // person's. It belongs to the integration account a printer or a cabinet authenticates as,
        // and putting it on a job title would let a technician mark a label printed by hand -- which
        // is precisely the "sent quietly means fine" failure the whole contract exists to prevent.
        "pharmacy:devices:acknowledge",
    ];

    /// <summary>
    /// Non-pharmacy codes a pharmacy role may carry, with the reason. PharmacyRoleModelTests refuses
    /// anything else, so a copy-paste from an inventory role cannot quietly give a pharmacist stock
    /// authority.
    /// </summary>
    /// <summary>
    /// Non-inventory codes an inventory role may carry, with the reason. InventoryRoleModelTests refuses
    /// anything else.
    /// </summary>
    internal static readonly string[] InventoryRoleCrossModuleAllowance =
    [
        // The hospital building map, so stores and departments can be found where they physically are
        // (read-only: floors, rooms, their use and the plans; no bed status, which needs emr:adt:read).
        "facility:map:read",
    ];

    internal static readonly string[] PharmacyRoleCrossModuleAllowance =
    [
        // The shared alert rules (HIS-041/057) are managed on the inventory settings page.
        "module:inventory", "inventory:dashboard:read",
        "inventory:alert-rules:read", "inventory:alert-rules:manage",
    ];

    /// <summary>
    /// Inventory codes deliberately held by no baseline role. Each is an authorized exception, a
    /// machine-to-machine hook, or master data that no single supply-chain job owns -- so an
    /// administrator grants it deliberately rather than it arriving with a job title.
    ///
    /// InventorySeederTests asserts every inventory code is either reachable from a baseline role or
    /// listed here, so a code added later cannot quietly end up granted to nobody the way all 111
    /// were before the roles above existed.
    /// </summary>
    internal static readonly string[] IntentionallyUnassignedInventoryPermissions =
    [
        // Overrides. Each exists to break a rule the role model otherwise enforces, so it is granted
        // per person and audited, never bundled into a job title.
        "inventory:quotations:award-expired",
        // Issuing an expired lot from the manual ledger page (HIS-046): a clinical decision written
        // down per posting, never something a job title carries.
        "inventory:ledger:issue-expired",
        // Deliberately unassigned: every seeded role belongs to one facility, so granting this by
        // job title would quietly undo the scoping it exists to lift. A group buyer or an auditor
        // gets it per person.
        "inventory:reports:cross-facility:read",
        "inventory:picking:override",

        // Machine-to-machine: the integration inbox consumer is a service account, not a person.
        "inventory:integration:consume",
        // Reader estates post their own sightings; a person never submits a batch of RFID reads.
        "inventory:rfid:ingest",

        // Clinical data reached through an inventory door. It belongs to whoever owns patient-record
        // access, so no supply-chain role grants it.
        "inventory:patient-consumption:read",

        // Master data with no single owning job. Every operational role above reads these; writing
        // them is an administrator or data-steward task.
        "inventory:items:write",
        "inventory:item-categories:write",
        "inventory:item-tags:write",
        "inventory:units-of-measure:write",
        "inventory:unit-conversions:write",
        "inventory:manufacturers:write",
        "inventory:warehouses:write",
        "inventory:warehouse-locations:write",
        "inventory:barcodes:write",
        "inventory:labels:write",
        "inventory:procedure-templates:read",
        "inventory:procedure-templates:write",
        "inventory:procedure-templates:publish",

        // Approval that belongs to a specific warehouse's manager rather than a central role, so it is
        // assigned per warehouse alongside one of the roles above.
        "inventory:department-requisitions:approve",
        "inventory:transfers:approve",

        // Operator/support diagnostics, not a supply-chain job.
        "inventory:integration:read"
    ];

    /// <summary>
    /// Spec §33.2 Segregation of Duties would normally keep payroll, occupational health, employee
    /// relations/investigation, and credentialing (§33.1) separated from general HR administration, and this
    /// codebase enforced exactly that for most of this session. Deliberately reverted to an empty list at the
    /// user's explicit request (2026-08-29) so their own local Administrator account has unrestricted access
    /// across every HR area for exploration/demo purposes -- a real access-control policy decision, not a bug
    /// fix, made the same way the original restriction was: confirmed with the user before changing it. A real
    /// production deployment that wants the segregation back should repopulate this list with the category
    /// prefixes below (kept here for that purpose, not because they are currently enforced).
    /// </summary>
    private static readonly string[] RestrictedFromAdministratorPermissionPrefixes =
    [
        // Reference list only -- currently unused (see the class remarks above). If segregation-of-duties is
        // reinstated, these are the four §33.1 categories (plus the report sensitive-data tier that surfaces
        // the same data through a different door) to restore:
        // "hr:payroll-components", "hr:payroll-runs", "hr:payslips", "hr:bank-payments", "hr:payroll-accounting",
        // "hr:salary-structures", "hr:compensation", "hr:benefits", "hr:insurance", "hr:loans", "hr:expense-claims",
        // "hr:facility-bank-accounts", "hr:end-of-service-policies",
        // "hr:occupational-health", "hr:vaccinations", "hr:exposure-incidents",
        // "hr:disciplinary", "hr:grievances",
        // "hr:credentials", "hr:privileges", "hr:oppe", "hr:fppe",
        // "hr:reports:sensitive",
    ];

    private static bool IsRestrictedFromAdministrator(string permissionCode) =>
        RestrictedFromAdministratorPermissionPrefixes.Any(prefix => permissionCode.StartsWith(prefix + ":", StringComparison.Ordinal));

    /// <summary>
    /// Codes this seeder once declared and no longer does. **Dropping an entry from the catalogue arrays
    /// does not, on its own, undo anything** -- this seeder only ever adds what is missing, so a database
    /// any previous startup touched keeps the row and every <c>RolePermissions</c> link pointing at it.
    /// The result would be a permission nobody can find in the catalogue still being granted by a role,
    /// which is worse than the promise it replaced.
    ///
    /// <para>
    /// So retirement is explicit, and the list is deliberately a list rather than "anything not in
    /// <c>PermissionCatalog</c>": that rule would delete a code a future array has not been merged in yet,
    /// and it would give no reader any idea why a row vanished.
    /// </para>
    /// </summary>
    // internal, not private, for consistency with PermissionCatalog and BaselineRoles beside it (HIS-215):
    // the two InternalsVisibleTo projects can read every other seeded array, and a retirement list that
    // only the seeder can see is the one piece of the catalogue no guard could ever assert against.
    internal static readonly string[] RetiredPermissionCodes =
    [
        // HIS-222. Both were declared in HrPermissions and enforced in no backend handler, no controller
        // and no frontend route -- a namespace migration moved enforcement onto workflow:* and left the
        // grants behind. "hr:workflows:access" was granted to Employee and Manager, which is the lockout
        // this task fixes; "hr:workflows:manage" was granted to no role at all and so was wholly inert.
        "hr:workflows:access",
        "hr:workflows:manage",
    ];

    public static async Task SeedAsync(
        ApplicationDbContext dbContext,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var existingCodes = await dbContext.Permissions.Select(p => p.Code).ToListAsync(cancellationToken);

        var missingPermissions = PermissionCatalog
            .Where(p => !existingCodes.Contains(p.Code))
            .Select(p => Permission.Create(p.Code, p.Description))
            .ToList();

        if (missingPermissions.Count > 0)
        {
            dbContext.Permissions.AddRange(missingPermissions);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var administrator = await dbContext.Roles
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Name == AdministratorRoleName, cancellationToken);

        if (administrator is null)
        {
            administrator = Role.Create(
                AdministratorRoleName,
                "Full access to every Al-Rahma HIS module, admin capability, and business-content permission.");
            dbContext.Roles.Add(administrator);
        }

        var allPermissions = await dbContext.Permissions.ToListAsync(cancellationToken);

        foreach (var permission in allPermissions.Where(p => !IsRestrictedFromAdministrator(p.Code)))
            administrator.AddPermission(permission);

        // Idempotent self-correction, not just a one-time grant: re-running this seeder (it runs on every
        // startup) against a database seeded before this restriction existed must actually revoke these
        // codes from Administrator, not just stop adding new ones.
        foreach (var permission in administrator.Permissions.Where(p => IsRestrictedFromAdministrator(p.Code)).ToList())
            administrator.RemovePermission(permission.Id);

        // Idempotent retirement, the same self-correction shape as the IsRestrictedFromAdministrator loop
        // just above: the seeder runs on every startup, so a database seeded before a code was retired
        // must actually lose it here. The role links go first -- the permission row is the principal end
        // of the many-to-many, and removing it while a link still points at it is a foreign-key error,
        // not a silent no-op.
        var retiredPermissions = allPermissions
            .Where(p => RetiredPermissionCodes.Contains(p.Code, StringComparer.Ordinal))
            .ToList();

        if (retiredPermissions.Count > 0)
        {
            var retiredIds = retiredPermissions.Select(p => p.Id).ToHashSet();

            // Every role, not only the baseline ones: an administrator may have assigned a retired code
            // to a role of their own through the role editor, and that link has to go too.
            var rolesHoldingRetired = await dbContext.Roles
                .Include(r => r.Permissions)
                .ToListAsync(cancellationToken);

            foreach (var role in rolesHoldingRetired)
            {
                foreach (var retiredId in retiredIds)
                    role.RemovePermission(retiredId);
            }

            // Remove, not delete: AuditableEntitySaveChangesInterceptor turns this into IsDeleted = true
            // and the global soft-delete filter hides it from every query, including the existingCodes
            // read at the top of the next startup -- so nothing re-adds it either.
            dbContext.Permissions.RemoveRange(retiredPermissions);

            allPermissions = allPermissions.Except(retiredPermissions).ToList();
        }

        var permissionsByCode = allPermissions.ToDictionary(p => p.Code);

        foreach (var (name, description, permissionCodes) in BaselineRoles)
        {
            var role = await dbContext.Roles
                .Include(r => r.Permissions)
                .FirstOrDefaultAsync(r => r.Name == name, cancellationToken);

            if (role is null)
            {
                role = Role.Create(name, description);
                dbContext.Roles.Add(role);
            }

            foreach (var code in permissionCodes)
            {
                if (permissionsByCode.TryGetValue(code, out var permission))
                    role.AddPermission(permission);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await SeedDefaultNumberingSequencesAsync(dbContext, cancellationToken);

        await SeedBootstrapAdminAsync(dbContext, passwordHasher, configuration, administrator, logger, cancellationToken);
    }

    private static readonly (NumberingSequenceType Type, string Prefix, int Padding)[] DefaultNumberingSequences =
    [
        (NumberingSequenceType.EmployeeNumber, "EMP-", 5),
        (NumberingSequenceType.RequisitionNumber, "REQ-", 5),
        (NumberingSequenceType.PayrollBatchNumber, "BATCH-", 5),
        (NumberingSequenceType.PayrollJournalBatchNumber, "JRNL-", 5)
    ];

    /// <summary>
    /// Spec §129 "Numbering Sequences" -- a company-wide (FacilityId null) default for each of the three
    /// numbered fields this phase made optional (Employee/Requisition/PayrollBankBatch), so a fresh dev
    /// environment doesn't immediately hit "no numbering sequence configured" the first time a caller omits
    /// the number. Idempotent like every other block in this seeder: only adds what's missing.
    /// </summary>
    private static async Task SeedDefaultNumberingSequencesAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var existingTypes = await dbContext.NumberingSequences
            .Where(s => s.FacilityId == null)
            .Select(s => s.SequenceType)
            .ToListAsync(cancellationToken);

        var missing = DefaultNumberingSequences.Where(d => !existingTypes.Contains(d.Type)).ToList();

        if (missing.Count == 0)
            return;

        foreach (var (type, prefix, padding) in missing)
            dbContext.NumberingSequences.Add(NumberingSequence.Create(null, type, prefix, padding));

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Once app-user endpoints require admin:users:create, nothing can create the first account —
    /// so this creates exactly one, only while the table is empty, from Seed:Admin* configuration
    /// (never a hardcoded value; see appsettings.Development.json for the local-only default and
    /// docker-compose.yml/deploy.yml for how the real value reaches production).
    /// </summary>
    private static async Task SeedBootstrapAdminAsync(
        ApplicationDbContext dbContext,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        Role administrator,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await dbContext.AppUsers.AnyAsync(cancellationToken))
            return;

        var username = configuration["Seed:AdminUsername"];
        var email = configuration["Seed:AdminEmail"];
        var password = configuration["Seed:AdminPassword"];

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "No app users exist and Seed:AdminUsername/AdminEmail/AdminPassword are not fully configured — " +
                "skipping bootstrap admin creation. The system has no way to create its first user until this is set.");
            return;
        }

        var admin = AppUser.Create(
            username,
            passwordHasher.Hash(password),
            PersonName.Create("System", "Administrator"),
            ContactInfo.Create(email));

        admin.AssignRole(administrator);

        dbContext.AppUsers.Add(admin);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Bootstrap admin account '{Username}' created.", username);
    }
}
