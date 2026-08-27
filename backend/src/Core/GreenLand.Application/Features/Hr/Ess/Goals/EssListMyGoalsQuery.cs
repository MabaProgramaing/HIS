using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Goals.DTOs;
using GreenLand.Application.Features.Hr.Goals.Queries.ListGoals;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Goals;

public sealed record EssListMyGoalsQuery(Guid? CycleId = null, PerformanceGoalStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<PerformanceGoalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyGoalsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyGoalsQuery, Result<PagedResult<PerformanceGoalDto>>>
{
    public async Task<Result<PagedResult<PerformanceGoalDto>>> Handle(EssListMyGoalsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<PerformanceGoalDto>>(employeeResult.FirstError);

        var query = new ListGoalsQuery(
            employeeResult.Value.Id, request.CycleId, null, request.Status, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListGoalsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
