using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A scheduled on-call coverage window (spec §12.4: "On-call assignment, period, service,
/// location, priority and backup person"). Zero or more real <see cref="OnCallActivation"/> events can
/// happen during it. <see cref="Priority"/> and <see cref="BackupEmployeeId"/> (P2 gap-analysis finding:
/// this entity was missing both) are independent of <see cref="Type"/> -- <see cref="Type"/> already
/// covers the spec's "location" concept via its Home/Hospital members, but has no way to express call
/// order or a named backup, which is what these two fields add.</summary>
public sealed class OnCallAssignment : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid OrgUnitId { get; private set; }

    public OnCallType Type { get; private set; }

    /// <summary>Call order within the coverage window -- 1 is called first, 2 next, and so on. Distinct
    /// from <see cref="Type"/>'s Primary/Secondary/Backup members, which label a *role*, not a numeric
    /// rank two people in the same role could still need to be distinguished by.</summary>
    public int Priority { get; private set; }

    /// <summary>A specific named backup for this assignment, when one is designated -- separate from
    /// <see cref="Type"/> being <see cref="OnCallType.Backup"/> (a whole assignment slot dedicated to
    /// backup coverage) or from a lower-<see cref="Priority"/> assignment (a different person scheduled
    /// to be called next); this is "if this specific person doesn't respond, call this specific other
    /// person," which nothing else on this entity expresses.</summary>
    public Guid? BackupEmployeeId { get; private set; }

    public DateTimeOffset ScheduledStart { get; private set; }

    public DateTimeOffset ScheduledEnd { get; private set; }

    private OnCallAssignment()
    {
    }

    public static OnCallAssignment Create(
        Guid employeeId, Guid orgUnitId, OnCallType type, DateTimeOffset scheduledStart, DateTimeOffset scheduledEnd,
        int priority = 1, Guid? backupEmployeeId = null)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        if (scheduledEnd <= scheduledStart)
            throw new ArgumentException("Scheduled end must be after scheduled start.", nameof(scheduledEnd));

        if (priority < 1)
            throw new ArgumentException("Priority must be 1 or greater.", nameof(priority));

        if (backupEmployeeId == employeeId)
            throw new ArgumentException("An employee cannot be their own backup.", nameof(backupEmployeeId));

        return new OnCallAssignment
        {
            EmployeeId = employeeId,
            OrgUnitId = orgUnitId,
            Type = type,
            Priority = priority,
            BackupEmployeeId = backupEmployeeId,
            ScheduledStart = scheduledStart,
            ScheduledEnd = scheduledEnd
        };
    }
}
