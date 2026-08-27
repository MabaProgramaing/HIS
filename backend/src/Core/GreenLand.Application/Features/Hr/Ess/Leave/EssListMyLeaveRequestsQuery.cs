using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.DTOs;
using GreenLand.Application.Features.Hr.LeaveRequests.Queries.ListLeaveRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Leave;

public sealed record EssListMyLeaveRequestsQuery(LeaveRequestStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<LeaveRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyLeaveRequestsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyLeaveRequestsQuery, Result<PagedResult<LeaveRequestDto>>>
{
    public async Task<Result<PagedResult<LeaveRequestDto>>> Handle(EssListMyLeaveRequestsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<LeaveRequestDto>>(employeeResult.FirstError);

        var query = new ListLeaveRequestsQuery(
            employeeResult.Value.Id, request.Status, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListLeaveRequestsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
