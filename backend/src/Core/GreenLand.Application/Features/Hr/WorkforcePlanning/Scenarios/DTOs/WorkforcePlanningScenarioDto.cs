namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.DTOs;

public sealed record WorkforcePlanningScenarioDto(
    Guid Id,
    string Name,
    Guid? FacilityId,
    string? FacilityName,
    Guid? OrgUnitId,
    string? OrgUnitName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal AssumedAnnualAttritionRatePercent,
    int PlannedNetHeadcountChange,
    decimal? AssumedAverageAnnualSalary,
    string? Notes,
    bool IsActive,
    DateTimeOffset CreatedAt);

/// <summary>One scenario's projected outcome, alongside the same-scope real current baseline it was
/// projected from -- so a comparison view can show "current vs. projected" per scenario, not just the
/// projected numbers in isolation.</summary>
public sealed record WorkforcePlanningScenarioComparisonDto(
    Guid ScenarioId,
    string Name,
    Guid? FacilityId,
    string? FacilityName,
    Guid? OrgUnitId,
    string? OrgUnitName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal AssumedAnnualAttritionRatePercent,
    int PlannedNetHeadcountChange,
    decimal? AssumedAverageAnnualSalary,
    int CurrentHeadcount,
    decimal CurrentAnnualLaborCost,
    int ProjectedHeadcount,
    decimal ProjectedAnnualLaborCost);
