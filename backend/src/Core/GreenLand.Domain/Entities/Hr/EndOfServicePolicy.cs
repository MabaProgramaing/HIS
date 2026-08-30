using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §130 "End-of-Service" -- makes <c>FinalSettlementCalculator</c>'s previously-hardcoded
/// <c>EndOfServiceDaysPerYear</c> (21m, a common regional gratuity convention) configurable per facility, or
/// company-wide when <see cref="FacilityId"/> is null (matching <see cref="LeavePolicy"/>'s own nullable-
/// FacilityId convention). Deliberately minimal -- one rate, no tiered brackets by years of service -- since
/// neither the spec nor this pass calls for a rules engine here, matching this codebase's "fixed fields, never
/// a DSL" precedent already used for <see cref="EmployeeLoan"/>'s flat-interest formula. Versioned like
/// <see cref="LeavePolicy"/> (P1 gap-analysis finding) -- a rate change is a new row effective from
/// <see cref="EffectiveFrom"/>, never an edit, so a settlement for a past <c>LastWorkingDate</c> always
/// resolves the rate that was actually in effect then, not whatever is active today.</summary>
public sealed class EndOfServicePolicy : AuditableEntity
{
    public Guid? FacilityId { get; private set; }

    public decimal DaysPerYear { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public bool IsActive { get; private set; }

    private EndOfServicePolicy()
    {
    }

    public static EndOfServicePolicy Create(Guid? facilityId, DateOnly effectiveFrom, decimal daysPerYear = 21m)
    {
        if (daysPerYear <= 0)
            throw new ArgumentException("Days per year must be greater than zero.", nameof(daysPerYear));

        return new EndOfServicePolicy
        {
            FacilityId = facilityId,
            DaysPerYear = daysPerYear,
            EffectiveFrom = effectiveFrom,
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
