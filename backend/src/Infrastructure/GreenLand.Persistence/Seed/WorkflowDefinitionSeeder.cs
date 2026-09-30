using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// Seeds and publishes the platform's first onboarded workflow: HR leave approval, routed to the
/// requester's direct manager from org data (spec J.1). Idempotent — the definition is created
/// once and never overwritten, so later revisions happen through the definitions admin screen as
/// new versions.
/// </summary>
public static class WorkflowDefinitionSeeder
{
    private const string HrLeaveApprovalSteps = """
        {
          "start": "managerApproval",
          "steps": [
            {
              "key": "managerApproval",
              "type": "Approval",
              "name": "Direct manager approval",
              "taskTitle": "Approve leave request for {{employeeName}}",
              "assignee": { "resolver": "DirectManager", "contextKey": "employeeId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// HR compensation change approval: routes to the subject employee's direct manager, the same shape as
    /// <see cref="HrLeaveApprovalSteps"/> -- replacing the earlier retrofit onto the removed HR-local generic
    /// workflow engine (see the HR spec gap-analysis doc). "Returned" (send back for revision) is a real,
    /// distinct outcome a manager can choose here even though the engine advances the instance the same way
    /// it does for "Approved" -- ApplyCompensationWorkflowOutcomeHandler disambiguates from the actual
    /// recorded decision, not from the instance's terminal status.
    /// </summary>
    private const string HrCompensationChangeApprovalSteps = """
        {
          "start": "managerApproval",
          "steps": [
            {
              "key": "managerApproval",
              "type": "Approval",
              "name": "Direct manager approval",
              "taskTitle": "Approve compensation change for {{employeeName}}",
              "assignee": { "resolver": "DirectManager", "contextKey": "employeeId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 72,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// HR payroll run approval: a genuine 2-department sequential chain (Payroll Officer role reviews the
    /// calculated run, then Payroll Finalizer role gives the final authorization before it becomes
    /// immutable) -- replacing the earlier hardcoded HR-then-Finance stage enum on
    /// <c>PayrollRun.AdvanceApproval</c> with a real maker/checker boundary the platform enforces
    /// structurally (a role-resolved task assignee, not a client-supplied approver id; the requester is
    /// excluded from the candidate pool by <c>disallowSelfApproval</c>). Neither role is granted to any
    /// AppUser by this seeder -- an administrator must assign them to actual payroll/finance staff (see
    /// <c>HrPayrollWorkflowCodes.HrReviewerRole</c>'s doc comment) before this can route; until then HR's
    /// own Approve/Reject screens remain the path.
    /// </summary>
    private const string HrPayrollRunApprovalSteps = """
        {
          "start": "hrReview",
          "steps": [
            {
              "key": "hrReview",
              "type": "Approval",
              "name": "Payroll Officer review",
              "taskTitle": "Review payroll run {{payrollRunNumber}} ({{payPeriodStart}} to {{payPeriodEnd}})",
              "assignee": { "resolver": "Role", "roleName": "Payroll Officer" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 24,
              "reminderAtPercent": 50,
              "next": "financeApproval"
            },
            {
              "key": "financeApproval",
              "type": "Approval",
              "name": "Payroll Finalizer authorization",
              "taskTitle": "Finalize payroll run {{payrollRunNumber}} ({{payPeriodStart}} to {{payPeriodEnd}})",
              "assignee": { "resolver": "Role", "roleName": "Payroll Finalizer" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 24,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// HR requisition approval (spec §11): a genuine 4-stage sequential chain (Department Manager — the
    /// hiring manager's own manager, resolved from org data under the "hiringManagerId" context key rather
    /// than the default "employeeId" since the subject employee here is the vacancy, not the approval's
    /// context — then HR Officer, Finance Approver, and Executive Approver roles in turn) -- replacing the
    /// earlier hardcoded <see cref="Domain.Entities.Hr.RequisitionApprovalStage"/> progression driven purely
    /// by whichever employee id the client passed in. None of the three role stages are granted to any
    /// AppUser by this seeder -- an administrator must assign "HR Officer", "Finance Approver", and
    /// "Executive Approver" to actual staff (see <c>HrRequisitionWorkflowCodes</c>'s doc comments) before
    /// this can route past the department-manager stage; until then HR's own Approve/Reject screens remain
    /// the path.
    /// </summary>
    private const string HrRequisitionApprovalSteps = """
        {
          "start": "departmentManagerReview",
          "steps": [
            {
              "key": "departmentManagerReview",
              "type": "Approval",
              "name": "Department manager review",
              "taskTitle": "Approve requisition {{requisitionNumber}}",
              "assignee": { "resolver": "DirectManager", "contextKey": "hiringManagerId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "hrReview"
            },
            {
              "key": "hrReview",
              "type": "Approval",
              "name": "HR Officer review",
              "taskTitle": "Review requisition {{requisitionNumber}}",
              "assignee": { "resolver": "Role", "roleName": "HR Officer" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "financeReview"
            },
            {
              "key": "financeReview",
              "type": "Approval",
              "name": "Finance Approver review",
              "taskTitle": "Approve budget for requisition {{requisitionNumber}}",
              "assignee": { "resolver": "Role", "roleName": "Finance Approver" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "executiveReview"
            },
            {
              "key": "executiveReview",
              "type": "Approval",
              "name": "Executive Approver authorization",
              "taskTitle": "Authorize headcount for requisition {{requisitionNumber}}",
              "assignee": { "resolver": "Role", "roleName": "Executive Approver" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 72,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// HR privilege governance approval (spec §11.3): a genuine 5-stage sequential chain (Credentialing
    /// Officer role reviews credentials, then the employee's own department head via org data, then Medical
    /// Director, Credentials Committee Chair, and Medical Executive Committee Chair roles in turn) --
    /// replacing the earlier hardcoded <see cref="Domain.Entities.Hr.PrivilegeApprovalStage"/> progression
    /// driven purely by whichever employee id the client passed in. The two committee-backed stages replay
    /// as bare single-approver decisions on the platform -- it has no notion of the
    /// <see cref="Domain.Entities.Hr.CommitteeDecision"/> substrate (spec §207/§208), exactly like a
    /// deployment not yet using real committee tracking. None of the four role stages are granted to any
    /// AppUser by this seeder -- an administrator must assign them to actual credentialing/medical staff
    /// (see <c>HrPrivilegeWorkflowCodes</c>'s doc comments) before this can route past the department-head
    /// stage; until then HR's own Approve/Reject screens remain the path.
    /// </summary>
    private const string HrPrivilegeApprovalSteps = """
        {
          "start": "credentialingReview",
          "steps": [
            {
              "key": "credentialingReview",
              "type": "Approval",
              "name": "Credentialing Officer review",
              "taskTitle": "Review credentials for privilege request {{employeeNumber}}",
              "assignee": { "resolver": "Role", "roleName": "Credentialing Officer" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "departmentHeadReview"
            },
            {
              "key": "departmentHeadReview",
              "type": "Approval",
              "name": "Department head review",
              "taskTitle": "Approve privilege request for {{employeeNumber}}",
              "assignee": { "resolver": "DirectManager", "contextKey": "employeeId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "medicalDirectorReview"
            },
            {
              "key": "medicalDirectorReview",
              "type": "Approval",
              "name": "Medical Director review",
              "taskTitle": "Approve privilege request for {{employeeNumber}}",
              "assignee": { "resolver": "Role", "roleName": "Medical Director" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 72,
              "reminderAtPercent": 50,
              "next": "credentialsCommitteeReview"
            },
            {
              "key": "credentialsCommitteeReview",
              "type": "Approval",
              "name": "Credentials Committee review",
              "taskTitle": "Credentials Committee review for {{employeeNumber}}",
              "assignee": { "resolver": "Role", "roleName": "Credentials Committee Chair" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 120,
              "reminderAtPercent": 50,
              "next": "medicalExecutiveCommitteeReview"
            },
            {
              "key": "medicalExecutiveCommitteeReview",
              "type": "Approval",
              "name": "Medical Executive Committee authorization",
              "taskTitle": "Medical Executive Committee authorization for {{employeeNumber}}",
              "assignee": { "resolver": "Role", "roleName": "Medical Executive Committee Chair" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 120,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// HR expense claim approval: the same shape as <see cref="HrPayrollRunApprovalSteps"/> -- a genuine
    /// 2-stage sequential chain (the claimant's own direct manager, then the Finance Approver role, the same
    /// role Requisition's finance stage uses) -- replacing the earlier hardcoded
    /// <see cref="Domain.Entities.Hr.ExpenseApprovalStage"/> progression driven purely by whichever employee
    /// id the client passed in.
    /// </summary>
    private const string HrExpenseClaimApprovalSteps = """
        {
          "start": "managerReview",
          "steps": [
            {
              "key": "managerReview",
              "type": "Approval",
              "name": "Direct manager review",
              "taskTitle": "Approve expense claim {{claimNumber}}",
              "assignee": { "resolver": "DirectManager", "contextKey": "employeeId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "financeReview"
            },
            {
              "key": "financeReview",
              "type": "Approval",
              "name": "Finance Approver review",
              "taskTitle": "Approve reimbursement for expense claim {{claimNumber}}",
              "assignee": { "resolver": "Role", "roleName": "Finance Approver" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// HR attendance adjustment approval (spec §35): the same shape as <see cref="HrExpenseClaimApprovalSteps"/>
    /// -- a genuine 2-stage sequential chain (the requesting employee's own direct manager, then the HR
    /// Officer role, the same role Requisition's HR stage uses) -- replacing the earlier hardcoded
    /// <see cref="Domain.Entities.Hr.AttendanceAdjustmentStage"/> progression driven purely by whichever
    /// employee id the client passed in.
    /// </summary>
    private const string HrAttendanceAdjustmentApprovalSteps = """
        {
          "start": "managerReview",
          "steps": [
            {
              "key": "managerReview",
              "type": "Approval",
              "name": "Direct manager review",
              "taskTitle": "Approve attendance correction for {{employeeNumber}}",
              "assignee": { "resolver": "DirectManager", "contextKey": "employeeId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 24,
              "reminderAtPercent": 50,
              "next": "hrReview"
            },
            {
              "key": "hrReview",
              "type": "Approval",
              "name": "HR Officer review",
              "taskTitle": "Apply attendance correction for {{employeeNumber}}",
              "assignee": { "resolver": "Role", "roleName": "HR Officer" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 24,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// Inventory adjustment approval (spec §24): the proposing user's supervisor (supplied by
    /// Inventory in the start context as the "proposerUserId" — the module computes the approver
    /// identity, keeping the engine out of Inventory's org tables) approves any adjustment that
    /// reaches this workflow. A small-variance policy can leave the definition unpublished so those
    /// are authorized inline instead.
    /// </summary>
    private const string InventoryAdjustmentApprovalSteps = """
        {
          "start": "approval",
          "steps": [
            {
              "key": "approval",
              "type": "Approval",
              "name": "Inventory adjustment approval",
              "taskTitle": "Approve inventory adjustment {{number}}",
              "assignee": { "resolver": "ContextUser", "contextKey": "proposerUserId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 24,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// Purchase requisition approval (spec §6.2): the requestor's supervisor (supplied by Inventory
    /// as "requestorUserId" — the module computes the approver identity) approves any requisition
    /// that reaches this workflow. Amount / department / controlled-item facts are placed in the
    /// start context so a future multi-step graph can branch on them; the seeded version keeps a
    /// single approval step. Leaving the definition unpublished authorizes requisitions inline.
    /// </summary>
    private const string PurchaseRequisitionApprovalSteps = """
        {
          "start": "approval",
          "steps": [
            {
              "key": "approval",
              "type": "Approval",
              "name": "Purchase requisition approval",
              "taskTitle": "Approve purchase requisition {{number}}",
              "assignee": { "resolver": "ContextUser", "contextKey": "requestorUserId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// Disposal approval (spec §21.2). Unlike the purchase-order and quarantine seams this one is
    /// seeded published, because destruction is irreversible: the safe default is that someone other
    /// than the requester signs it off, not that it goes through unchecked. Self-approval is
    /// disallowed for the same reason. Quantity, reason, method and estimated value are all in the
    /// start context so a facility can later branch on spend or on regulated waste streams without a
    /// contract change.
    /// </summary>
    private const string DisposalApprovalSteps = """
        {
          "start": "approval",
          "steps": [
            {
              "key": "approval",
              "type": "Approval",
              "name": "Disposal approval",
              "taskTitle": "Authorize disposal {{number}}",
              "assignee": { "resolver": "ContextUser", "contextKey": "requesterUserId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 48,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// Purchase order approval (spec §6.5). Optional by policy — many facilities approve the
    /// requisition and treat the resulting order as already authorized, so leaving this definition
    /// unpublished lets orders be approved inline. The order value and currency are placed in the
    /// start context so a future graph can branch on spend thresholds.
    /// </summary>
    private const string PurchaseOrderApprovalSteps = """
        {
          "start": "approval",
          "steps": [
            {
              "key": "approval",
              "type": "Approval",
              "name": "Purchase order approval",
              "taskTitle": "Approve purchase order {{number}}",
              "assignee": { "resolver": "ContextUser", "contextKey": "submitterUserId" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 24,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        await SeedEntityTypesAsync(dbContext, cancellationToken);

        // Ordered by Id (time-ordered Guid v7) rather than CreatedAt — SQLite, used by the test
        // fixture, cannot ORDER BY DateTimeOffset columns.
        var publisher = await dbContext.AppUsers.AsNoTracking()
            .OrderBy(u => u.Id)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (publisher is null)
            return;

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "hr-leave-approval", "HR Leave Approval", "hr", "LeaveRequest",
            "Routes a submitted leave request to the requester's direct manager. HR finalizes the request after approval.",
            HrLeaveApprovalSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "hr-compensation-change-approval", "HR Compensation Change Approval", "hr", "CompensationChangeRequest",
            "Routes a submitted compensation change request to the subject employee's direct manager. HR finalizes the request after approval.",
            HrCompensationChangeApprovalSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "hr-payroll-run-approval", "HR Payroll Run Approval", "hr", "PayrollRun",
            "Routes a submitted payroll run through Payroll Officer review, then Payroll Finalizer authorization, before it is finalized.",
            HrPayrollRunApprovalSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "hr-requisition-approval", "HR Requisition Approval", "hr", "RecruitmentRequisition",
            "Routes a submitted recruitment requisition through the hiring manager's own manager, then HR Officer, Finance Approver, and Executive Approver review, before the position can be published.",
            HrRequisitionApprovalSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "hr-privilege-approval", "HR Privilege Approval", "hr", "PrivilegeRequest",
            "Routes a submitted clinical privilege request through Credentialing Officer review, the employee's own department head, Medical Director, Credentials Committee, and Medical Executive Committee review, before the grant is created.",
            HrPrivilegeApprovalSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "hr-expense-claim-approval", "HR Expense Claim Approval", "hr", "ExpenseClaim",
            "Routes a submitted expense claim to the claimant's own direct manager, then the Finance Approver role, before reimbursement.",
            HrExpenseClaimApprovalSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "hr-attendance-adjustment-approval", "HR Attendance Adjustment Approval", "hr", "AttendanceAdjustmentRequest",
            "Routes a created attendance adjustment request to the requesting employee's own direct manager, then the HR Officer role, before it is applied.",
            HrAttendanceAdjustmentApprovalSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "inventory-adjustment-approval", "Inventory Adjustment Approval", "inventory", "InventoryAdjustment",
            "Routes a proposed inventory adjustment to the proposer's supervisor for authorization before it is posted.",
            InventoryAdjustmentApprovalSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "inventory-purchase-requisition-approval", "Purchase Requisition Approval", "inventory", "PurchaseRequisition",
            "Routes a submitted purchase requisition to the requestor's supervisor for approval before sourcing begins.",
            PurchaseRequisitionApprovalSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "inventory-disposal-approval", "Disposal Approval", "inventory", "DisposalRequest",
            "Routes a submitted disposal request for authorization. Approval permits the destruction; the goods are destroyed and the write-off posted in a separate, separately permissioned step.",
            DisposalApprovalSteps, cancellationToken);

        // Pharmacy's four authorization definitions (spec §3.3, §6; HIS-085). Sensible defaults: the
        // routing is the platform admin's to re-cut, and a hospital that leaves them alone still gets
        // a decision on the record rather than nothing at all.
        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "pharmacy-non-formulary-request", "Non-Formulary Medication Request", "pharmacy", "PharmacyAuthorizationRequest",
            "Routes a request for a medicine that is not on the formulary, for one patient, to a pharmacy manager. Approval authorizes that order only.",
            PharmacyNonFormularySteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "pharmacy-restricted-medication-authorization", "Restricted Medication Authorization", "pharmacy", "PharmacyAuthorizationRequest",
            "Routes a request to use a restricted formulary medicine for one patient. Approval satisfies the restriction for that order.",
            PharmacyRestrictedMedicationSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "pharmacy-formulary-change-request", "Formulary Change Request", "pharmacy", "PharmacyAuthorizationRequest",
            "Routes a request to add, remove or re-restrict a formulary entry through pharmacy review and then the formulary committee. Approval records the decision on the entry.",
            PharmacyFormularyChangeSteps, cancellationToken);

        await SeedDefinitionAsync(
            dbContext, publisher.Value,
            "pharmacy-emergency-override-review", "Emergency Override Review", "pharmacy", "PharmacyAuthorizationRequest",
            "Reviews an override of a medication restriction that has already been taken. The supply has gone; this decides whether it should have.",
            PharmacyEmergencyOverrideReviewSteps, cancellationToken);
    }

    /// <summary>
    /// A non-formulary medicine for one patient (spec §3.3). One clinical-pharmacist signature: this
    /// decision is usually needed within the hour, and a committee ladder would make it useless.
    /// </summary>
    private const string PharmacyNonFormularySteps = """
        {
          "start": "pharmacistReview",
          "steps": [
            {
              "key": "pharmacistReview",
              "type": "Approval",
              "name": "Clinical pharmacist review",
              "taskTitle": "Non-formulary medication request",
              "assignee": { "resolver": "Role", "roleName": "Pharmacy Manager" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 4,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>Authorization to use a restricted formulary medicine (spec §3.3, §6).</summary>
    private const string PharmacyRestrictedMedicationSteps = """
        {
          "start": "authorization",
          "steps": [
            {
              "key": "authorization",
              "type": "Approval",
              "name": "Restricted medication authorization",
              "taskTitle": "Authorize a restricted medication",
              "assignee": { "resolver": "Role", "roleName": "Pharmacy Manager" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 4,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// A change to the formulary itself (spec §6). Two steps, because a committee decision that one
    /// person can make alone is not a committee decision.
    /// </summary>
    private const string PharmacyFormularyChangeSteps = """
        {
          "start": "pharmacyReview",
          "steps": [
            {
              "key": "pharmacyReview",
              "type": "Approval",
              "name": "Pharmacy review",
              "taskTitle": "Review a formulary change request",
              "assignee": { "resolver": "Role", "roleName": "Pharmacy Manager" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 72,
              "reminderAtPercent": 50,
              "next": "committee"
            },
            {
              "key": "committee",
              "type": "Approval",
              "name": "Formulary committee decision",
              "taskTitle": "Formulary committee decision",
              "assignee": { "resolver": "Role", "roleName": "Medical Director" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 336,
              "reminderAtPercent": 75,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    /// <summary>
    /// The review of an override already taken (spec §6). The medicine has gone; what is decided is
    /// whether it should have, so this is a judgement on the record rather than a gate on the supply.
    /// </summary>
    private const string PharmacyEmergencyOverrideReviewSteps = """
        {
          "start": "review",
          "steps": [
            {
              "key": "review",
              "type": "Approval",
              "name": "Emergency override review",
              "taskTitle": "Review an emergency override of a medication restriction",
              "assignee": { "resolver": "Role", "roleName": "Pharmacy Manager" },
              "policy": "Any",
              "disallowSelfApproval": true,
              "slaHours": 24,
              "reminderAtPercent": 50,
              "next": "done"
            },
            { "key": "done", "type": "Terminal", "outcome": "Completed" }
          ]
        }
        """;

    private static async Task SeedDefinitionAsync(
        ApplicationDbContext dbContext, Guid publisher, string code, string name, string module, string entityType,
        string description, string stepsJson, CancellationToken cancellationToken)
    {
        if (await dbContext.PlatformWorkflowDefinitions.AnyAsync(d => d.Code == code, cancellationToken))
            return;

        var definition = WorkflowDefinition.Create(code, name, module, entityType, description);
        dbContext.PlatformWorkflowDefinitions.Add(definition);

        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, stepsJson, "Seeded initial version.");
        version.Publish(publisher, DateTimeOffset.UtcNow);
        dbContext.WorkflowDefinitionVersions.Add(version);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The starter entity-type catalog (spec §9); admins extend it from the definitions screen.</summary>
    private static async Task SeedEntityTypesAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        (string Module, string Code, string DisplayName)[] catalog =
        [
            ("hr", "LeaveRequest", "Leave Request"),
            ("hr", "OvertimeRequest", "Overtime Request"),
            ("hr", "EmployeeTransfer", "Employee Transfer"),
            ("hr", "CompensationChangeRequest", "Compensation Change Request"),
            ("hr", "PayrollRun", "Payroll Run"),
            ("hr", "RecruitmentRequisition", "Recruitment Requisition"),
            ("hr", "PrivilegeRequest", "Clinical Privilege Request"),
            ("hr", "ExpenseClaim", "Expense Claim"),
            ("hr", "AttendanceAdjustmentRequest", "Attendance Adjustment Request"),
            ("inventory", "PurchaseOrder", "Purchase Order"),
            ("inventory", "PurchaseRequisition", "Purchase Requisition"),
            ("inventory", "WarehouseTransfer", "Warehouse Transfer"),
            ("inventory", "DepartmentRequisition", "Department Requisition"),
            ("inventory", "InventoryAdjustment", "Inventory Adjustment"),
            ("inventory", "QuarantineRelease", "Quarantine Release"),
            ("inventory", "DisposalRequest", "Disposal Request"),
            ("emr", "RecordCorrection", "Record Correction"),
            ("pharmacy", "PharmacyAuthorizationRequest", "Pharmacy Authorization Request"),
        ];

        var existing = await dbContext.WorkflowEntityTypes.AsNoTracking()
            .Select(t => t.SourceModule + "/" + t.Code)
            .ToListAsync(cancellationToken);

        var missing = catalog
            .Where(entry => !existing.Contains(entry.Module + "/" + entry.Code))
            .Select(entry => WorkflowEntityType.Create(entry.Module, entry.Code, entry.DisplayName))
            .ToList();

        if (missing.Count > 0)
        {
            dbContext.WorkflowEntityTypes.AddRange(missing);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
