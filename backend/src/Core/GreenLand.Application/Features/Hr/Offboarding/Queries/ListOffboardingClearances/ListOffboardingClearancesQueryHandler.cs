using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.ListOffboardingClearances;

public sealed class ListOffboardingClearancesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOffboardingClearancesQuery, Result<IReadOnlyList<OffboardingClearanceDto>>>
{
    public async Task<Result<IReadOnlyList<OffboardingClearanceDto>>> Handle(ListOffboardingClearancesQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.OffboardingClearances.AsNoTracking()
            .Where(c => c.OffboardingCaseId == request.CaseId)
            .OrderBy(c => c.Area)
            .Select(c => new OffboardingClearanceDto(
                c.Id, c.OffboardingCaseId, c.Area.ToString(), c.Status.ToString(), c.Notes, c.CompletedBy, c.CompletedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<OffboardingClearanceDto>>(items);
    }
}
