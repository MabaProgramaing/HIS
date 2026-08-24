using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A scheduled on-call coverage window (spec §43). Zero or more real
/// <see cref="OnCallActivation"/> events can happen during it.</summary>
public sealed class OnCallAssignment : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid OrgUnitId { get; private set; }

    public OnCallType Type { get; private set; }

    public DateTimeOffset ScheduledStart { get; private set; }

    public DateTimeOffset ScheduledEnd { get; private set; }

    private OnCallAssignment()
    {
    }

    public static OnCallAssignment Create(Guid employeeId, Guid orgUnitId, OnCallType type, DateTimeOffset scheduledStart, DateTimeOffset scheduledEnd)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        if (scheduledEnd <= scheduledStart)
            throw new ArgumentException("Scheduled end must be after scheduled start.", nameof(scheduledEnd));

        return new OnCallAssignment
        {
            EmployeeId = employeeId,
            OrgUnitId = orgUnitId,
            Type = type,
            ScheduledStart = scheduledStart,
            ScheduledEnd = scheduledEnd
        };
    }
}
