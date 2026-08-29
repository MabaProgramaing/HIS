using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>P2 gap-analysis finding (spec §86): "no cross-scenario workforce-planning comparison" -- the
/// existing Workforce Planning summary (<see cref="WorkforcePlanningCalculator"/>) is an honest, real-time
/// snapshot of TODAY's headcount/cost with no forecasting at all, so there was nothing to compare across
/// scenarios in the first place. A scenario is a saved, named set of what-if assumptions (attrition, planned
/// net hiring, an optional overridden average salary) over a future horizon -- deliberately just fixed
/// fields, no rules engine, matching this codebase's own "fixed fields, never a DSL" precedent already used
/// for <see cref="SchedulingPolicy"/>/<see cref="EndOfServicePolicy"/>. Unlike those entities, a scenario is
/// a hypothetical planning draft, not a fact anything else's historical calculation depends on -- editing one
/// via <see cref="Update"/> is an ordinary in-place edit, never a revise-only/effective-dated row.</summary>
public sealed class WorkforcePlanningScenario : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public Guid? FacilityId { get; private set; }

    public Guid? OrgUnitId { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    /// <summary>Assumed annual attrition rate, applied linearly over the horizon's span in years -- not a
    /// compounding/actuarial model, an honest first-order approximation matching the simplicity of every
    /// other calculator in this codebase.</summary>
    public decimal AssumedAnnualAttritionRatePercent { get; private set; }

    /// <summary>Net planned headcount change over the whole horizon from hiring/reduction plans -- positive
    /// for net hiring, negative for a planned reduction. Applied on top of attrition, not instead of it.</summary>
    public int PlannedNetHeadcountChange { get; private set; }

    /// <summary>Null means "use the current real average annual cost per head" (from live payslip data) --
    /// set this only when the scenario assumes a genuinely different average (e.g. a planned raise round).</summary>
    public decimal? AssumedAverageAnnualSalary { get; private set; }

    public string? Notes { get; private set; }

    public bool IsActive { get; private set; }

    private WorkforcePlanningScenario()
    {
    }

    public static WorkforcePlanningScenario Create(
        string name, Guid? facilityId, Guid? orgUnitId, DateOnly periodStart, DateOnly periodEnd,
        decimal assumedAnnualAttritionRatePercent, int plannedNetHeadcountChange, decimal? assumedAverageAnnualSalary, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Scenario name is required.", nameof(name));

        if (periodEnd <= periodStart)
            throw new ArgumentException("Period end must be after the period start.", nameof(periodEnd));

        if (assumedAnnualAttritionRatePercent < 0)
            throw new ArgumentException("Assumed attrition rate cannot be negative.", nameof(assumedAnnualAttritionRatePercent));

        if (assumedAverageAnnualSalary is <= 0)
            throw new ArgumentException("Assumed average annual salary must be greater than zero when provided.", nameof(assumedAverageAnnualSalary));

        return new WorkforcePlanningScenario
        {
            Name = name.Trim(),
            FacilityId = facilityId,
            OrgUnitId = orgUnitId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            AssumedAnnualAttritionRatePercent = assumedAnnualAttritionRatePercent,
            PlannedNetHeadcountChange = plannedNetHeadcountChange,
            AssumedAverageAnnualSalary = assumedAverageAnnualSalary,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true
        };
    }

    public void Update(
        string name, DateOnly periodStart, DateOnly periodEnd, decimal assumedAnnualAttritionRatePercent,
        int plannedNetHeadcountChange, decimal? assumedAverageAnnualSalary, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Scenario name is required.", nameof(name));

        if (periodEnd <= periodStart)
            throw new ArgumentException("Period end must be after the period start.", nameof(periodEnd));

        if (assumedAnnualAttritionRatePercent < 0)
            throw new ArgumentException("Assumed attrition rate cannot be negative.", nameof(assumedAnnualAttritionRatePercent));

        if (assumedAverageAnnualSalary is <= 0)
            throw new ArgumentException("Assumed average annual salary must be greater than zero when provided.", nameof(assumedAverageAnnualSalary));

        Name = name.Trim();
        PeriodStart = periodStart;
        PeriodEnd = periodEnd;
        AssumedAnnualAttritionRatePercent = assumedAnnualAttritionRatePercent;
        PlannedNetHeadcountChange = plannedNetHeadcountChange;
        AssumedAverageAnnualSalary = assumedAverageAnnualSalary;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
