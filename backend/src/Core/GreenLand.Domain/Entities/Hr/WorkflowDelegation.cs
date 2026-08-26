using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A self-service "while I'm away, route my approvals to X" record (spec §100). Deliberately
/// unscoped by role or entity type -- an active delegation within its date range covers every workflow
/// step the delegator would otherwise be eligible to decide.</summary>
public sealed class WorkflowDelegation : AuditableEntity
{
    public Guid DelegatorEmployeeId { get; private set; }

    public Guid DelegateEmployeeId { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public bool IsActive { get; private set; }

    public string? Reason { get; private set; }

    private WorkflowDelegation()
    {
    }

    public static WorkflowDelegation Create(Guid delegatorEmployeeId, Guid delegateEmployeeId, DateOnly startDate, DateOnly endDate, string? reason)
    {
        if (delegatorEmployeeId == Guid.Empty)
            throw new ArgumentException("Delegator is required.", nameof(delegatorEmployeeId));

        if (delegateEmployeeId == Guid.Empty)
            throw new ArgumentException("Delegate is required.", nameof(delegateEmployeeId));

        if (delegatorEmployeeId == delegateEmployeeId)
            throw new ArgumentException("An employee cannot delegate their approvals to themselves.", nameof(delegateEmployeeId));

        if (endDate < startDate)
            throw new ArgumentException("End date cannot be before the start date.", nameof(endDate));

        return new WorkflowDelegation
        {
            DelegatorEmployeeId = delegatorEmployeeId,
            DelegateEmployeeId = delegateEmployeeId,
            StartDate = startDate,
            EndDate = endDate,
            IsActive = true,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        };
    }

    public bool CoversDate(DateOnly date) => IsActive && date >= StartDate && date <= EndDate;

    public void Deactivate()
    {
        if (!IsActive)
            throw new InvalidOperationException("This delegation is already inactive.");

        IsActive = false;
    }
}
