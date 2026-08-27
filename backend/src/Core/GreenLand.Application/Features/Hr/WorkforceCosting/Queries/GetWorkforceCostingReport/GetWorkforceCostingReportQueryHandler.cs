using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforceCosting.DTOs;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkforceCosting.Queries.GetWorkforceCostingReport;

/// <summary>Thin wrapper around <see cref="WorkforceCostingCalculator"/> -- see that class for the full
/// computation and its documented simplifications.</summary>
public sealed class GetWorkforceCostingReportQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWorkforceCostingReportQuery, Result<WorkforceCostingReportDto>>
{
    public async Task<Result<WorkforceCostingReportDto>> Handle(GetWorkforceCostingReportQuery request, CancellationToken cancellationToken)
    {
        var report = await WorkforceCostingCalculator.ComputeAsync(
            dbContext, request.PeriodStart, request.PeriodEnd, request.FacilityId, request.OrgUnitId, request.CostCenterId, cancellationToken);

        return Result.Success(report);
    }
}
