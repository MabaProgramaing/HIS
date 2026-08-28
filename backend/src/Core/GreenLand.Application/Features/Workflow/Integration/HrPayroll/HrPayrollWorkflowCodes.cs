namespace GreenLand.Application.Features.Workflow.Integration.HrPayroll;

/// <summary>The HR payroll-run onboarding contract, mirroring <c>HrLeaveWorkflowCodes</c>: stable codes both
/// sides agree on.</summary>
public static class HrPayrollWorkflowCodes
{
    public const string DefinitionCode = "hr-payroll-run-approval";
    public const string SourceModule = "hr";
    public const string EntityType = "PayrollRun";

    /// <summary>First stage: reviews the calculated run before it goes to Finance. Not seeded as an
    /// AppUser role membership by default -- an administrator must assign it to actual payroll staff (the
    /// same one-time bootstrapping "Manager" role assignment already requires) before this stage can
    /// resolve an assignee; until then the platform instance fails to start and HR's own Approve/Reject
    /// screens remain the path, same as an unlinked manager degrades leave approval.</summary>
    public const string HrReviewerRole = "Payroll Officer";

    /// <summary>Second stage: the final authorization boundary before a run is immutable (spec §51
    /// "Payroll Finalizer... segregated from unchecked data-entry").</summary>
    public const string FinalizerRole = "Payroll Finalizer";
}
