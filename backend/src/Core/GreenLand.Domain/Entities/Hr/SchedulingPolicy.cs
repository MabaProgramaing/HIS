using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>P2 gap-analysis finding (spec §12): the roster rule engine's minimum-rest-between-shifts and
/// maximum-consecutive-scheduled-days rules (<c>RosterConflictDetector</c>, also reused unchanged by
/// <c>ShiftMarketplace.ShiftSwapEligibilityChecker</c>) were hardcoded constants (11 hours, 6 days) with no
/// way to configure them per facility. Deliberately minimal -- two fixed fields, no rules engine -- matching
/// this codebase's own established "fixed fields, never a DSL" precedent already used for
/// <see cref="EndOfServicePolicy"/>/<see cref="LeavePolicy"/>. Versioned the same way: a rule change is a
/// new row effective from <see cref="EffectiveFrom"/>, never an edit, so a roster period already published
/// under the old rule is never silently reinterpreted.</summary>
public sealed class SchedulingPolicy : AuditableEntity
{
    public Guid? FacilityId { get; private set; }

    public decimal MinimumRestHours { get; private set; }

    public int MaxConsecutiveDays { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public bool IsActive { get; private set; }

    private SchedulingPolicy()
    {
    }

    public static SchedulingPolicy Create(Guid? facilityId, DateOnly effectiveFrom, decimal minimumRestHours = 11m, int maxConsecutiveDays = 6)
    {
        if (minimumRestHours <= 0)
            throw new ArgumentException("Minimum rest hours must be greater than zero.", nameof(minimumRestHours));

        if (maxConsecutiveDays <= 0)
            throw new ArgumentException("Maximum consecutive days must be greater than zero.", nameof(maxConsecutiveDays));

        return new SchedulingPolicy
        {
            FacilityId = facilityId,
            MinimumRestHours = minimumRestHours,
            MaxConsecutiveDays = maxConsecutiveDays,
            EffectiveFrom = effectiveFrom,
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
