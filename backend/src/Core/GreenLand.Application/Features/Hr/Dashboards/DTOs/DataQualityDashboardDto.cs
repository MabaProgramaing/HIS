namespace GreenLand.Application.Features.Hr.Dashboards.DTOs;

/// <summary>One data-quality check's result -- a count plus the drill-down entity ids behind it, the same "count + drill-down list" shape spec §210's Dashboard Drill-Down principle establishes elsewhere.</summary>
public sealed record DataQualityCheckDto(string CheckCode, string Description, int Count, List<Guid> EntityIds);

/// <summary>The Data Quality Dashboard (spec §233) -- see <see cref="Queries.GetDataQualityDashboard.GetDataQualityDashboardQueryHandler"/> for exactly which already-nullable/optional field or already-possible inconsistency each check surfaces.</summary>
public sealed record DataQualityDashboardDto(List<DataQualityCheckDto> Checks);
