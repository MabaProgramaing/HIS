using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Overtime.DTOs;
using GreenLand.Application.Features.Hr.Overtime.Queries.ListOvertimeRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Overtime;

public sealed record EssListMyOvertimeRequestsQuery(OvertimeStatus? Status = null) : IQuery<Result<List<OvertimeRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyOvertimeRequestsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyOvertimeRequestsQuery, Result<List<OvertimeRequestDto>>>
{
    public async Task<Result<List<OvertimeRequestDto>>> Handle(EssListMyOvertimeRequestsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<List<OvertimeRequestDto>>(employeeResult.FirstError);

        var query = new ListOvertimeRequestsQuery(employeeResult.Value.Id, request.Status);

        return await new ListOvertimeRequestsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
