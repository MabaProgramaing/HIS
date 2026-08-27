using GreenLand.Application.Common.Interfaces;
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
        ("module:shell", "Open the GreenLand HIS application launcher."),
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

    private static readonly (string Code, string Description)[] EmrPermissions =
    [
        ("emr:patients:read", "View patient demographics and search patients."),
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
        ("hr:contracts:read", "View employment contracts."),
        ("hr:contracts:write", "Create, revise, sign, and change the status of employment contracts."),
        ("hr:onboarding:read", "View onboarding templates and an employee's onboarding checklist."),
        ("hr:onboarding:write", "Manage onboarding templates and start/progress an employee's onboarding checklist."),
        ("hr:probation:read", "View probation records and reviews."),
        ("hr:probation:write", "Start probation and record probation reviews/decisions."),
        ("hr:documents:read", "View and download employee documents."),
        ("hr:documents:write", "Upload, verify, and delete employee documents."),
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
        ("hr:career-development:read", "View career development plans and their activities."),
        ("hr:career-development:write", "Manage career development plans and their activities."),
        ("hr:succession-planning:read", "View succession plans and candidates."),
        ("hr:succession-planning:write", "Manage succession plans and candidate assessments."),
        ("hr:promotions:read", "View promotion history."),
        ("hr:promotions:write", "Promote an employee to a higher-graded position, optionally proposing a compensation change."),
        ("hr:disciplinary:read", "View disciplinary cases and their actions."),
        ("hr:disciplinary:write", "Manage disciplinary cases through investigation, hearing, decision, HR-approved actions, appeal, and closure."),
        ("hr:grievances:read", "View grievances and their investigation notes."),
        ("hr:grievances:write", "File grievances and drive them through investigation, escalation, resolution, dismissal, and appeal."),
        ("hr:occupational-health:read", "View occupational health assessments."),
        ("hr:occupational-health:write", "Schedule, complete, and cancel occupational health assessments."),
        ("hr:vaccinations:read", "View employee vaccination records."),
        ("hr:vaccinations:write", "Record vaccination doses and titer/immunity results."),
        ("hr:exposure-incidents:read", "View exposure incidents and their follow-up tests."),
        ("hr:exposure-incidents:write", "Manage exposure incidents through assessment, work restrictions, follow-up testing, clearance, and closure."),
        ("hr:workplace-safety:read", "View workplace safety incidents."),
        ("hr:workplace-safety:write", "Manage workplace safety incidents through investigation, corrective/preventive actions, and closure.")
    ];

    private static readonly (string Code, string Description)[] InventoryPermissions =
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
        ("inventory:goods-receipts:read", "View goods receipts."),
        ("inventory:goods-receipts:write", "Confirm goods receipts against purchase orders."),
        ("inventory:ledger:read", "View stock balances and the inventory transaction ledger."),
        ("inventory:ledger:write", "Post and reverse inventory transactions."),
        ("inventory:transfers:read", "View warehouse-to-warehouse transfers."),
        ("inventory:transfers:write", "Create warehouse-to-warehouse transfers."),
        ("inventory:reports:read", "View inventory reports (stock overview, movement analysis, shortages)."),
        ("inventory:cycle-counts:read", "View cycle counts."),
        ("inventory:cycle-counts:write", "Create and manage the cycle counting workflow."),
        ("inventory:issues:read", "View the issue/consumption history report."),
        ("inventory:dashboard:read", "View inventory dashboard analytics (top consumed items, consumption trend, stock movement by warehouse).")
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
        ("billing:fiscal-periods:read", "View fiscal periods."),
        ("billing:fiscal-periods:write", "Create fiscal periods and soft-close/close/lock them."),
        ("billing:fiscal-periods:reopen", "Reopen a closed fiscal period -- a distinct, high-trust grant from routine close/lock."),
        ("billing:journal-entries:read", "View journal entries."),
        ("billing:journal-entries:write", "Create draft journal entries, submit them for approval, and cancel them."),
        ("billing:journal-entries:approve", "Approve and post journal entries -- the checker side of maker-checker, distinct from drafting."),
        ("billing:journal-entries:reverse", "Reverse a posted journal entry."),
        ("billing:exchange-rates:read", "View exchange rates."),
        ("billing:exchange-rates:write", "Record new exchange rates."),
        ("billing:cost-centers:read", "View cost centers."),
        ("billing:cost-centers:write", "Create cost centers and activate/deactivate them."),
        ("billing:profit-centers:read", "View profit centers."),
        ("billing:profit-centers:write", "Create profit centers and activate/deactivate them."),
        ("billing:customers:read", "View AR customer accounts."),
        ("billing:customers:write", "Create customers and activate/deactivate them."),
        ("billing:sales-invoices:read", "View sales invoices."),
        ("billing:sales-invoices:write", "Create draft sales invoices and cancel them."),
        ("billing:sales-invoices:post", "Post and void sales invoices -- the checker side of maker-checker, distinct from drafting."),
        ("billing:suppliers:read", "View AP supplier accounts."),
        ("billing:suppliers:write", "Create suppliers and activate/deactivate them."),
        ("billing:purchase-invoices:read", "View purchase invoices."),
        ("billing:purchase-invoices:write", "Create draft purchase invoices and cancel them."),
        ("billing:purchase-invoices:post", "Post and void purchase invoices -- the checker side of maker-checker, distinct from drafting."),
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
        ("billing:tax-codes:read", "View tax codes and their rates."),
        ("billing:tax-codes:write", "Create tax codes and activate/deactivate them."),
        ("billing:tax-transactions:read", "View recorded tax transactions and the Tax Summary (Output/Input/Net Payable)."),
        ("billing:tax-transactions:write", "Record tax transactions -- posts a journal entry for the tax amount immediately.")
    ];

    private const string AdministratorRoleName = "Administrator";

    public static async Task SeedAsync(
        ApplicationDbContext dbContext,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var existingCodes = await dbContext.Permissions.Select(p => p.Code).ToListAsync(cancellationToken);
        var catalog = ModulePermissions.Concat(AdminPermissions).Concat(EmrPermissions).Concat(HrPermissions).Concat(InventoryPermissions)
            .Concat(BillingPermissions).Concat(AuditLogPermissions).Concat(WorkflowPermissions);

        var missingPermissions = catalog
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
            administrator = Role.Create(AdministratorRoleName, "Full access to every GreenLand HIS module and admin capability.");
            dbContext.Roles.Add(administrator);
        }

        var allPermissions = await dbContext.Permissions.ToListAsync(cancellationToken);

        foreach (var permission in allPermissions)
            administrator.AddPermission(permission);

        await dbContext.SaveChangesAsync(cancellationToken);

        await SeedBootstrapAdminAsync(dbContext, passwordHasher, configuration, administrator, logger, cancellationToken);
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
