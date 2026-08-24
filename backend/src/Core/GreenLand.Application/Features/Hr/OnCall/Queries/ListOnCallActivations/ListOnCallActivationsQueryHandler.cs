using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OnCall.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OnCall.Queries.ListOnCallActivations;

public sealed class ListOnCallActivationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOnCallActivationsQuery, Result<List<OnCallActivationDto>>>
{
    public async Task<Result<List<OnCallActivationDto>>> Handle(ListOnCallActivationsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from a in dbContext.OnCallActivations.AsNoTracking()
            where a.OnCallAssignmentId == request.OnCallAssignmentId
            orderby a.CallTime descending
            select new OnCallActivationDto(
                a.Id, a.OnCallAssignmentId, a.CallTime, a.ResponseTime, a.ArrivalTime, a.WorkDurationMinutes, a.Allowance))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
