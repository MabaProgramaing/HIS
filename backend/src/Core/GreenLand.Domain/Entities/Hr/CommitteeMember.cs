using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's membership on a <see cref="Committee"/> (spec §207). Membership is deactivated, never
/// deleted, so a committee's historical roster (who sat on it when a past decision was made) is never
/// lost -- matching this codebase's established deactivate-don't-delete convention for
/// <see cref="Credential"/>/<see cref="EmploymentContract"/>-style records.
/// </summary>
public sealed class CommitteeMember : AuditableEntity
{
    public Guid CommitteeId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public CommitteeMemberRole Role { get; private set; }

    public bool IsActive { get; private set; }

    private CommitteeMember()
    {
    }

    public static CommitteeMember Create(Guid committeeId, Guid employeeId, CommitteeMemberRole role)
    {
        if (committeeId == Guid.Empty)
            throw new ArgumentException("Committee is required.", nameof(committeeId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new CommitteeMember
        {
            CommitteeId = committeeId,
            EmployeeId = employeeId,
            Role = role,
            IsActive = true
        };
    }

    public void Deactivate()
    {
        if (!IsActive)
            throw new InvalidOperationException("This committee member is already inactive.");

        IsActive = false;
    }

    public void Reactivate()
    {
        if (IsActive)
            throw new InvalidOperationException("This committee member is already active.");

        IsActive = true;
    }
}
