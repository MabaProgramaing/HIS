using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>P2 gap-analysis finding (spec §46.1): weekend definitions lived per-<see cref="Shift"/>
/// (<c>WeekendDay1</c>/<c>WeekendDay2</c>), so two shifts at the same facility could disagree on which days
/// count as the weekend. Moves the weekend definition to a real facility-or-company-wide calendar instead,
/// mirroring <see cref="SchedulingPolicy"/>'s exact minimal-fields, effective-dated shape: a rule change is
/// a new row effective from <see cref="EffectiveFrom"/>, never an in-place edit, so attendance already
/// calculated under the old definition is never silently reinterpreted.</summary>
public sealed class WorkCalendar : AuditableEntity
{
    public Guid? FacilityId { get; private set; }

    public DayOfWeek WeekendDay1 { get; private set; }

    public DayOfWeek? WeekendDay2 { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public bool IsActive { get; private set; }

    private WorkCalendar()
    {
    }

    public static WorkCalendar Create(Guid? facilityId, DateOnly effectiveFrom, DayOfWeek weekendDay1, DayOfWeek? weekendDay2)
    {
        if (weekendDay2 is not null && weekendDay2 == weekendDay1)
            throw new ArgumentException("The second weekend day cannot be the same as the first.", nameof(weekendDay2));

        return new WorkCalendar
        {
            FacilityId = facilityId,
            WeekendDay1 = weekendDay1,
            WeekendDay2 = weekendDay2,
            EffectiveFrom = effectiveFrom,
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
