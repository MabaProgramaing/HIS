namespace GreenLand.Application.Features.Hr.Dashboards.DTOs;

public sealed record TurnoverAnalyticsDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    int TotalTerminations,
    IReadOnlyList<TurnoverReasonCategoryDto> ByReasonCategory,
    IReadOnlyList<TurnoverDimensionRowDto> ByFacility,
    IReadOnlyList<TurnoverDimensionRowDto> ByDepartment,
    IReadOnlyList<TurnoverDimensionRowDto> ByJob,
    IReadOnlyList<TurnoverDimensionRowDto> ByManager,
    IReadOnlyList<TurnoverDimensionRowDto> ByEmployeeType,
    IReadOnlyList<TurnoverDimensionRowDto> ByTenureBucket);

/// <summary>One of the four honest reason categories <see cref="Domain.Entities.Hr.TerminationReason"/>'s
/// seven real values map onto (see <c>TurnoverAnalyticsCalculator</c> for the exact mapping) -- plus
/// "Other" for the one value (Death) that genuinely fits none of the four.</summary>
public sealed record TurnoverReasonCategoryDto(string Category, int Count, decimal PercentOfTotal);

/// <summary>One row of a turnover breakdown by a single dimension (facility/department/job/manager/employee
/// type/tenure bucket). <see cref="TurnoverRatePercent"/> is null when <see cref="CurrentHeadcount"/> is
/// zero -- a dimension value with terminations but no current headcount (e.g. a since-vacated job) has no
/// honest rate to report.</summary>
public sealed record TurnoverDimensionRowDto(string Key, Guid? Id, int TerminationCount, int CurrentHeadcount, decimal? TurnoverRatePercent);
