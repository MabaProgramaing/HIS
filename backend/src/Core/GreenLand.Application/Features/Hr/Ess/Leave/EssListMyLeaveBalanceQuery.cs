using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances.DTOs;
using GreenLand.Application.Features.Hr.LeaveBalances.Queries.ListLeaveBalances;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Leave;

public sealed record EssListMyLeaveBalanceQuery(Guid? LeaveTypeId = null, int? PolicyYear = null)
    : IQuery<Result<IReadOnlyList<LeaveBalanceDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyLeaveBalanceQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyLeaveBalanceQuery, Result<IReadOnlyList<LeaveBalanceDto>>>
{
    public async Task<Result<IReadOnlyList<LeaveBalanceDto>>> Handle(EssListMyLeaveBalanceQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<IReadOnlyList<LeaveBalanceDto>>(employeeResult.FirstError);

        var query = new ListLeaveBalancesQuery(employeeResult.Value.Id, request.LeaveTypeId, request.PolicyYear);

        return await new ListLeaveBalancesQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
