using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceBreaks.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ServiceBreaks.Queries.ListServiceBreaks;

public sealed class ListServiceBreaksQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListServiceBreaksQuery, Result<IReadOnlyList<ServiceBreakDto>>>
{
    public async Task<Result<IReadOnlyList<ServiceBreakDto>>> Handle(ListServiceBreaksQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.ServiceBreaks.AsNoTracking()
            .Where(b => b.EmployeeId == request.EmployeeId)
            .OrderByDescending(b => b.BreakStart)
            .Select(b => new ServiceBreakDto(
                b.Id, b.EmployeeId, b.BreakStart, b.BreakEnd, b.Reason,
                b.CountsAgainstSeniority, b.CountsAgainstLeave, b.CountsAgainstBenefits, b.CountsAgainstEndOfService, b.Notes))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ServiceBreakDto>>(items);
    }
}
