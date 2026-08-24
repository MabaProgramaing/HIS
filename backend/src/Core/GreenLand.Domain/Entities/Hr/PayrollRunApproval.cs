using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One recorded decision in a <see cref="PayrollRun"/>'s HR/Finance approval chain -- an
/// append-only audit trail, mirroring <see cref="LeaveRequestApproval"/>/<see cref="AttendanceAdjustmentApproval"/>.</summary>
public sealed class PayrollRunApproval : AuditableEntity
{
    public Guid PayrollRunId { get; private set; }

    public PayrollApprovalStage Stage { get; private set; }

    public Guid ApproverId { get; private set; }

    public ApprovalDecision Decision { get; private set; }

    public string? Comments { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    private PayrollRunApproval()
    {
    }

    public static PayrollRunApproval Create(
        Guid payrollRunId, PayrollApprovalStage stage, Guid approverId, ApprovalDecision decision, string? comments, DateTimeOffset decidedAt)
    {
        if (payrollRunId == Guid.Empty)
            throw new ArgumentException("Payroll run is required.", nameof(payrollRunId));

        if (approverId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approverId));

        return new PayrollRunApproval
        {
            PayrollRunId = payrollRunId,
            Stage = stage,
            ApproverId = approverId,
            Decision = decision,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            DecidedAt = decidedAt
        };
    }
}
