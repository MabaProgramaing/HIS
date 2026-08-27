using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforceCosting.DTOs;
using GreenLand.Application.Features.Hr.WorkforceCosting.Queries.GetWorkforceCostingReport;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.WorkforceCosting;

public sealed record MssGetTeamWorkforceCostQuery(DateOnly PeriodStart, DateOnly PeriodEnd)
    : IQuery<Result<WorkforceCostingReportDto>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssGetTeamWorkforceCostQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<MssGetTeamWorkforceCostQuery, Result<WorkforceCostingReportDto>>
{
    public async Task<Result<WorkforceCostingReportDto>> Handle(MssGetTeamWorkforceCostQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<WorkforceCostingReportDto>(employeeResult.FirstError);

        var orgUnitId = await dbContext.Positions.AsNoTracking()
            .Where(p => p.Id == employeeResult.Value.CurrentPositionId)
            .Select(p => (Guid?)p.OrgUnitId)
            .FirstOrDefaultAsync(cancellationToken);

        var query = new GetWorkforceCostingReportQuery(request.PeriodStart, request.PeriodEnd, null, orgUnitId, null);

        return await new GetWorkforceCostingReportQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
