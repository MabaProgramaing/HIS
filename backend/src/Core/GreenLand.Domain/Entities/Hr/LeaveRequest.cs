using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An employee's request for time off (spec §46), routed through the same fixed
/// sequential-approval-chain shape as <see cref="AttendanceAdjustmentRequest"/>. <see cref="TotalDays"/> and
/// <see cref="RequiresHrApproval"/> are both snapshotted once at <see cref="SubmitForApproval"/> time, from
/// the <see cref="LeavePolicy"/> matched at that moment -- a later policy edit or holiday-calendar change
/// never retroactively changes an already-submitted request, the same principle
/// <see cref="OnboardingInstance"/> already applies to its snapshotted tasks. Approving reserves-then-consumes
/// balance via the ledger (see <c>LeaveLedgerPoster</c> in the Application layer); this entity itself never
/// touches <see cref="LeaveBalance"/> directly.</summary>
public sealed class LeaveRequest : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid LeaveTypeId { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public decimal TotalDays { get; private set; }

    public bool IsHalfDay { get; private set; }

    public string? Reason { get; private set; }

    public Guid? AttachmentDocumentId { get; private set; }

    public LeaveRequestStatus Status { get; private set; }

    public LeaveRequestApprovalStage? CurrentStage { get; private set; }

    public bool RequiresHrApproval { get; private set; }

    public string? RejectionReason { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? CancelledReason { get; private set; }

    private LeaveRequest()
    {
    }

    public static LeaveRequest Create(
        Guid employeeId, Guid leaveTypeId, DateOnly startDate, DateOnly endDate, bool isHalfDay, string? reason, Guid? attachmentDocumentId)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (leaveTypeId == Guid.Empty)
            throw new ArgumentException("Leave type is required.", nameof(leaveTypeId));

        if (endDate < startDate)
            throw new ArgumentException("End date cannot be before start date.", nameof(endDate));

        if (isHalfDay && endDate != startDate)
            throw new ArgumentException("A half-day request must have the same start and end date.", nameof(isHalfDay));

        return new LeaveRequest
        {
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            StartDate = startDate,
            EndDate = endDate,
            IsHalfDay = isHalfDay,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            AttachmentDocumentId = attachmentDocumentId,
            Status = LeaveRequestStatus.Draft
        };
    }

    /// <summary><paramref name="totalDays"/> is computed by the caller (working days between Start/End,
    /// per the employee's facility calendar) and snapshotted here for good. <paramref name="requiresHrApproval"/>
    /// comes from the matched <see cref="LeavePolicy"/> and likewise snapshotted, so
    /// <see cref="AdvanceApproval"/> never needs to re-resolve the policy later.</summary>
    public void SubmitForApproval(decimal totalDays, bool requiresHrApproval)
    {
        if (Status != LeaveRequestStatus.Draft)
            throw new InvalidOperationException("Only a draft request can be submitted for approval.");

        AddDomainEvent(new Events.LeaveRequestSubmittedDomainEvent(Id, EmployeeId));

        if (totalDays <= 0)
            throw new ArgumentException("Total days must be greater than zero.", nameof(totalDays));

        TotalDays = totalDays;
        RequiresHrApproval = requiresHrApproval;
        Status = LeaveRequestStatus.Pending;
        CurrentStage = LeaveRequestApprovalStage.ManagerReview;
    }

    /// <summary>Advances to the next stage, or to <see cref="LeaveRequestStatus.Approved"/> once the chain
    /// clears -- straight from Manager Review when <see cref="RequiresHrApproval"/> is false.</summary>
    public void AdvanceApproval()
    {
        if (Status != LeaveRequestStatus.Pending || CurrentStage is null)
            throw new InvalidOperationException("This request is not awaiting approval.");

        if (CurrentStage == LeaveRequestApprovalStage.ManagerReview && RequiresHrApproval)
        {
            CurrentStage = LeaveRequestApprovalStage.HrReview;
        }
        else
        {
            Status = LeaveRequestStatus.Approved;
            CurrentStage = null;
        }
    }

    public void Reject(string reason)
    {
        if (Status != LeaveRequestStatus.Pending)
            throw new InvalidOperationException("Only a request still awaiting approval can be rejected.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A rejection reason is required.", nameof(reason));

        Status = LeaveRequestStatus.Rejected;
        CurrentStage = null;
        RejectionReason = reason.Trim();
    }

    /// <summary>Withdraws the request -- while still Draft/Pending, or while Approved but not yet started
    /// (<paramref name="now"/> is still before <see cref="StartDate"/>). Once leave has actually begun,
    /// it can no longer be cancelled outright; that would need a correction workflow instead.</summary>
    public void Cancel(DateTimeOffset now, string? reason)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var canCancel = Status is LeaveRequestStatus.Draft or LeaveRequestStatus.Pending
            || (Status == LeaveRequestStatus.Approved && today < StartDate);

        if (!canCancel)
            throw new InvalidOperationException("This request can no longer be cancelled.");

        Status = LeaveRequestStatus.Cancelled;
        CurrentStage = null;
        CancelledAt = now;
        CancelledReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
