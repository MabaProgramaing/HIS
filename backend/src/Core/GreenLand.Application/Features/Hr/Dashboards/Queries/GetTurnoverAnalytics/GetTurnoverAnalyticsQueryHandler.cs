using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using MediatR;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetTurnoverAnalytics;

/// <summary>Turnover Analytics (spec §201) -- a dedicated query rather than an extension of
/// <see cref="GetExecutiveHrDashboard.GetExecutiveHrDashboardQueryHandler"/>, so that dashboard's response
/// shape stays unchanged for its existing consumers. See <see cref="TurnoverAnalyticsCalculator"/> for the
/// full breakdown methodology.</summary>
public sealed class GetTurnoverAnalyticsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetTurnoverAnalyticsQuery, Result<TurnoverAnalyticsDto>>
{
    public async Task<Result<TurnoverAnalyticsDto>> Handle(GetTurnoverAnalyticsQuery request, CancellationToken cancellationToken)
    {
        var dto = await TurnoverAnalyticsCalculator.ComputeAsync(
            dbContext, dateTimeProvider, request.PeriodStart, request.PeriodEnd, request.FacilityId, cancellationToken);

        return Result.Success(dto);
    }
}
