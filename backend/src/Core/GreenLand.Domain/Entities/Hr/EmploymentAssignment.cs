using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One effective-dated period of an employee's position/manager/FTE (spec §8, §127, §142's
/// Employment + EmploymentHistory combined into a single ledger). The current period is the row with
/// <see cref="EffectiveTo"/> null; there is deliberately no separate "current" entity to keep in sync
/// with it -- <see cref="Employee"/>'s own CurrentPositionId/CurrentManagerId/Fte fields are that
/// projection, updated in lockstep by the handler whenever a new period opens.
/// </summary>
public sealed class EmploymentAssignment : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid PositionId { get; private set; }

    public Guid? ManagerId { get; private set; }

    public decimal Fte { get; private set; }

    public string? ChangeReason { get; private set; }

    /// <summary>Why this period opened (spec §77-78) -- null for the row a hire opens (not a transfer or
    /// promotion at all) and optional on a transfer, for backward compatibility with callers that don't
    /// classify it. See <see cref="Entities.Hr.AssignmentChangeType"/>.</summary>
    public AssignmentChangeType? ChangeType { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    private EmploymentAssignment()
    {
    }

    public static EmploymentAssignment Open(
        Guid employeeId, Guid positionId, Guid? managerId, decimal fte, DateOnly effectiveFrom, string? changeReason,
        AssignmentChangeType? changeType = null)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (positionId == Guid.Empty)
            throw new ArgumentException("Position is required.", nameof(positionId));

        return new EmploymentAssignment
        {
            EmployeeId = employeeId,
            PositionId = positionId,
            ManagerId = managerId,
            Fte = fte,
            ChangeReason = string.IsNullOrWhiteSpace(changeReason) ? null : changeReason.Trim(),
            ChangeType = changeType,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = null
        };
    }

    public void Close(DateOnly effectiveTo)
    {
        if (effectiveTo < EffectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before the period's effective-from date.", nameof(effectiveTo));

        EffectiveTo = effectiveTo;
    }
}
