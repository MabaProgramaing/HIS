using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SchedulingPolicies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.SchedulingPolicies.Queries.ListSchedulingPolicies;

public sealed class ListSchedulingPoliciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSchedulingPoliciesQuery, Result<IReadOnlyList<SchedulingPolicyDto>>>
{
    public async Task<Result<IReadOnlyList<SchedulingPolicyDto>>> Handle(ListSchedulingPoliciesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SchedulingPolicies.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(p => p.FacilityId == request.FacilityId);

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        var joined =
            from p in query
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            orderby p.FacilityId, p.EffectiveFrom descending
            select new SchedulingPolicyDto(p.Id, p.FacilityId, f == null ? null : f.Name, p.MinimumRestHours, p.MaxConsecutiveDays, p.EffectiveFrom, p.IsActive, p.CreatedAt);

        var policies = await joined.ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SchedulingPolicyDto>>(policies);
    }
}
