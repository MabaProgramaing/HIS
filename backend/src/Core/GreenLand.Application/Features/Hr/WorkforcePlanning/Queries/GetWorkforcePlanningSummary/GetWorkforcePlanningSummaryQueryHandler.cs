using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforcePlanning.DTOs;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Queries.GetWorkforcePlanningSummary;

/// <summary>Thin wrapper around <see cref="WorkforcePlanningCalculator"/> -- see that class for the full
/// computation and its documented simplifications.</summary>
public sealed class GetWorkforcePlanningSummaryQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetWorkforcePlanningSummaryQuery, Result<WorkforcePlanningSummaryDto>>
{
    public async Task<Result<WorkforcePlanningSummaryDto>> Handle(
        GetWorkforcePlanningSummaryQuery request, CancellationToken cancellationToken)
    {
        var summary = await WorkforcePlanningCalculator.ComputeAsync(
            dbContext, dateTimeProvider, request.PeriodStart, request.PeriodEnd, request.FacilityId, request.OrgUnitId,
            request.RetirementAge, request.RetirementRiskWindowYears, cancellationToken);

        return Result.Success(summary);
    }
}
