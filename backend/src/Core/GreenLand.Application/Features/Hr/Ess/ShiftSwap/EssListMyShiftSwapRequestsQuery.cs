using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ShiftMarketplace.DTOs;
using GreenLand.Application.Features.Hr.ShiftMarketplace.Queries.ListShiftSwapRequests;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.ShiftSwap;

public sealed record EssListMyShiftSwapRequestsQuery(ShiftSwapStatus? Status = null)
    : IQuery<Result<List<ShiftSwapRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyShiftSwapRequestsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyShiftSwapRequestsQuery, Result<List<ShiftSwapRequestDto>>>
{
    public async Task<Result<List<ShiftSwapRequestDto>>> Handle(EssListMyShiftSwapRequestsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<List<ShiftSwapRequestDto>>(employeeResult.FirstError);

        var query = new ListShiftSwapRequestsQuery(employeeResult.Value.Id, request.Status);

        return await new ListShiftSwapRequestsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
