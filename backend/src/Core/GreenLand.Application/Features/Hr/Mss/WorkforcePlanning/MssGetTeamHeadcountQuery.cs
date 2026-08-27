using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforcePlanning.DTOs;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Queries.GetWorkforcePlanningSummary;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.WorkforcePlanning;

/// <summary>Headcount/Vacancies (spec §91) for the manager's own org unit -- reuses Phase 12's workforce planning summary directly, scoped by <c>OrgUnitId</c>.</summary>
public sealed record MssGetTeamHeadcountQuery(DateOnly PeriodStart, DateOnly PeriodEnd)
    : IQuery<Result<WorkforcePlanningSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssGetTeamHeadcountQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MssGetTeamHeadcountQuery, Result<WorkforcePlanningSummaryDto>>
{
    public async Task<Result<WorkforcePlanningSummaryDto>> Handle(MssGetTeamHeadcountQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<WorkforcePlanningSummaryDto>(employeeResult.FirstError);

        var orgUnitId = await dbContext.Positions.AsNoTracking()
            .Where(p => p.Id == employeeResult.Value.CurrentPositionId)
            .Select(p => (Guid?)p.OrgUnitId)
            .FirstOrDefaultAsync(cancellationToken);

        var query = new GetWorkforcePlanningSummaryQuery(request.PeriodStart, request.PeriodEnd, null, orgUnitId);

        return await new GetWorkforcePlanningSummaryQueryHandler(dbContext, dateTimeProvider).Handle(query, cancellationToken);
    }
}
