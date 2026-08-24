namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §54's exact processing lifecycle -- <see cref="PendingApproval"/> covers both the HR and
/// Finance stages (see <see cref="PayrollRun.CurrentApprovalStage"/>), the same "one Pending status + a
/// current-stage field" shape <see cref="LeaveRequestStatus"/> already uses. <see cref="Cancelled"/> is
/// only reachable before <see cref="Finalized"/> (nothing consequential has happened yet); once
/// <see cref="Locked"/>, the only way to correct a run is a new run referencing it
/// (<see cref="PayrollRun.AdjustsPayrollRunId"/>) or <see cref="PayrollRun.Reverse"/> -- the business-actions-
/// not-deletion rule spec §128 requires for payroll results.</summary>
public enum PayrollRunStatus
{
    Draft = 1,
    DataCollection = 2,
    Calculated = 3,
    Validated = 4,
    ExceptionReview = 5,
    PendingApproval = 6,
    Rejected = 7,
    Finalized = 8,
    Locked = 9,
    BankPaymentGenerated = 10,
    Posted = 11,
    Cancelled = 12,
    Reversed = 13
}
