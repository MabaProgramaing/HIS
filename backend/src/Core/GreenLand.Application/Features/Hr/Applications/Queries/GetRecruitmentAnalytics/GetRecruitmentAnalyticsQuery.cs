using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Applications.Queries.GetRecruitmentAnalytics;

/// <summary>Recruitment analytics computed from data this build actually captures (spec §15). Cost per Hire and diversity analytics are deliberately out of scope -- no cost tracking or demographic capture exists to compute them honestly.</summary>
public sealed record SourceEffectivenessDto(string Source, int ApplicationCount, int HireCount);

public sealed record RecruitmentAnalyticsDto(
    double? AverageTimeToFillDays,
    double? AverageTimeToHireDays,
    int TotalApplications,
    int TotalHires,
    double? ConversionRatePercent,
    double? OfferAcceptanceRatePercent,
    List<SourceEffectivenessDto> SourceEffectiveness);

public sealed record GetRecruitmentAnalyticsQuery : IQuery<Result<RecruitmentAnalyticsDto>>, IRequirePermission
{
    public string PermissionCode => "hr:applications:read";
}
