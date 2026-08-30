using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveTypes.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LeaveTypes.Queries.ListLeaveTypes;

public sealed class ListLeaveTypesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLeaveTypesQuery, Result<IReadOnlyList<LeaveTypeDto>>>
{
    public async Task<Result<IReadOnlyList<LeaveTypeDto>>> Handle(ListLeaveTypesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LeaveTypes.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        var leaveTypes = await query
            .OrderBy(t => t.Name)
            .Select(t => new LeaveTypeDto(t.Id, t.Code, t.Name, t.ArabicName, t.IsPaid, t.IsActive, t.IsUsedForLateArrivalDeduction))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<LeaveTypeDto>>(leaveTypes);
    }
}
