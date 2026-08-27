namespace GreenLand.Application.Features.Hr.WorkforcePlanning.DTOs;

/// <summary>One org unit's row in the Workforce Planning summary (spec §86). Several fields are honest
/// simplifications over data this build actually captures rather than a true historical time series --
/// see the handler's doc comment for exactly what each one measures and why.</summary>
public sealed record WorkforcePlanningRowDto(
    Guid OrgUnitId,
    string OrgUnitName,
    Guid FacilityId,
    string? FacilityName,
    int CurrentHeadcount,
    decimal CurrentFte,
    int RequiredHeadcount,
    decimal? RequiredFte,
    int Vacancies,
    decimal? TurnoverRatePercent,
    decimal? AbsenceRatePercent,
    decimal OvertimeHours,
    decimal OvertimeCost,
    int RetirementRiskHeadcount,
    decimal LaborCost);

public sealed record WorkforcePlanningSummaryDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    int RetirementAge,
    int RetirementRiskWindowYears,
    IReadOnlyList<WorkforcePlanningRowDto> Rows);
