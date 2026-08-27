using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Workflow;

/// <summary>
/// A time-boxed redirection of one principal's new workflow tasks to a delegate (spec §20).
/// Applies a single hop at task-creation time — chained delegation is deliberately not followed
/// (SWF-DEL-005) — and never rewrites existing assignments or historical decisions. Status is
/// derived from the validity window and the revoked flag rather than stored.
/// </summary>
public sealed class WorkflowDelegation : AuditableEntity
{
    public Guid DelegatorId { get; private set; }

    public Guid DelegateId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>Optional scope: only tasks from this source module are redirected; null covers all modules.</summary>
    public string? SourceModule { get; private set; }

    public string? Reason { get; private set; }

    public bool IsRevoked { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    private WorkflowDelegation()
    {
    }

    public static WorkflowDelegation Create(
        Guid delegatorId,
        Guid delegateId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        string? sourceModule,
        string? reason)
    {
        if (delegatorId == Guid.Empty)
            throw new ArgumentException("Delegator is required.", nameof(delegatorId));

        if (delegateId == Guid.Empty)
            throw new ArgumentException("Delegate is required.", nameof(delegateId));

        if (delegatorId == delegateId)
            throw new ArgumentException("A user cannot delegate to themselves.", nameof(delegateId));

        if (endsAt <= startsAt)
            throw new ArgumentException("The delegation window must end after it starts.", nameof(endsAt));

        return new WorkflowDelegation
        {
            DelegatorId = delegatorId,
            DelegateId = delegateId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            SourceModule = string.IsNullOrWhiteSpace(sourceModule) ? null : sourceModule.Trim().ToLowerInvariant(),
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
        };
    }

    public bool IsActiveAt(DateTimeOffset moment) =>
        !IsRevoked && StartsAt <= moment && moment < EndsAt;

    public void Revoke(DateTimeOffset revokedAt)
    {
        if (IsRevoked)
            throw new InvalidOperationException("This delegation has already been revoked.");

        IsRevoked = true;
        RevokedAt = revokedAt;
    }
}
