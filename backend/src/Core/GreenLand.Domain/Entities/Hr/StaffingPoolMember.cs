using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's membership in a <see cref="StaffingPool"/> (spec §163). Deactivated, never deleted, so a
/// pool's historical roster is never lost -- matching this codebase's established deactivate-don't-delete
/// convention for <see cref="CommitteeMember"/>-style records.
/// </summary>
public sealed class StaffingPoolMember : AuditableEntity
{
    public Guid StaffingPoolId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public bool IsActive { get; private set; }

    private StaffingPoolMember()
    {
    }

    public static StaffingPoolMember Create(Guid staffingPoolId, Guid employeeId, DateTimeOffset joinedAt)
    {
        if (staffingPoolId == Guid.Empty)
            throw new ArgumentException("Staffing pool is required.", nameof(staffingPoolId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new StaffingPoolMember
        {
            StaffingPoolId = staffingPoolId,
            EmployeeId = employeeId,
            JoinedAt = joinedAt,
            IsActive = true
        };
    }

    public void Deactivate()
    {
        if (!IsActive)
            throw new InvalidOperationException("This staffing pool member is already inactive.");

        IsActive = false;
    }

    public void Reactivate()
    {
        if (IsActive)
            throw new InvalidOperationException("This staffing pool member is already active.");

        IsActive = true;
    }
}
