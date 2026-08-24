using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One finding from the Roster Rule Engine's conflict-detection pass over a
/// <see cref="RosterPeriod"/> (spec §40) -- regenerated wholesale each time the check runs (old
/// unresolved findings for the period are cleared first), except <see cref="ResolvedAt"/> which a human
/// can set directly to acknowledge/dismiss a finding without it being auto-cleared by the next run.</summary>
public sealed class RosterConflict : AuditableEntity
{
    public Guid RosterPeriodId { get; private set; }

    public Guid? RosterEntryId { get; private set; }

    public Guid? EmployeeId { get; private set; }

    public RosterConflictType Type { get; private set; }

    public RosterConflictSeverity Severity { get; private set; }

    public string Description { get; private set; } = null!;

    public DateTimeOffset? ResolvedAt { get; private set; }

    private RosterConflict()
    {
    }

    public static RosterConflict Create(
        Guid rosterPeriodId, Guid? rosterEntryId, Guid? employeeId, RosterConflictType type, RosterConflictSeverity severity, string description)
    {
        if (rosterPeriodId == Guid.Empty)
            throw new ArgumentException("Roster period is required.", nameof(rosterPeriodId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        return new RosterConflict
        {
            RosterPeriodId = rosterPeriodId,
            RosterEntryId = rosterEntryId,
            EmployeeId = employeeId,
            Type = type,
            Severity = severity,
            Description = description.Trim()
        };
    }

    public void Resolve(DateTimeOffset resolvedAt) => ResolvedAt = resolvedAt;
}
