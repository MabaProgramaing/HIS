using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Application.Features.Hr.Training.Queries.GetTrainingComplianceMatrix;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Mss.Training;

/// <summary>Scoped by the manager's own org unit (their position's <c>OrgUnitId</c>) rather than the exact direct-report id list -- the underlying compliance matrix is computed per org unit, the same granularity Phase 12's dashboards already use for team/unit-level views.</summary>
public sealed record MssGetTeamTrainingComplianceQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<TrainingComplianceRowDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:mss:access";
}

public sealed class MssGetTeamTrainingComplianceQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MssGetTeamTrainingComplianceQuery, Result<PagedResult<TrainingComplianceRowDto>>>
{
    public async Task<Result<PagedResult<TrainingComplianceRowDto>>> Handle(MssGetTeamTrainingComplianceQuery request, CancellationToken cancellationToken)
    {
        var teamResult = await employeeResolver.ResolveManagerTeamAsync(cancellationToken);

        if (teamResult.IsFailure)
            return Result.Failure<PagedResult<TrainingComplianceRowDto>>(teamResult.FirstError);

        var orgUnitId = await dbContext.Positions.AsNoTracking()
            .Where(p => p.Id == teamResult.Value.Manager.CurrentPositionId)
            .Select(p => (Guid?)p.OrgUnitId)
            .FirstOrDefaultAsync(cancellationToken);

        var query = new GetTrainingComplianceMatrixQuery(orgUnitId, null, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new GetTrainingComplianceMatrixQueryHandler(dbContext, dateTimeProvider).Handle(query, cancellationToken);
    }
}
