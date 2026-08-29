using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.RecordRetentionPolicies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.RecordRetentionPolicies.Queries.ListRecordRetentionPolicies;

public sealed class ListRecordRetentionPoliciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRecordRetentionPoliciesQuery, Result<IReadOnlyList<RecordRetentionPolicyDto>>>
{
    public async Task<Result<IReadOnlyList<RecordRetentionPolicyDto>>> Handle(ListRecordRetentionPoliciesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RecordRetentionPolicies.AsNoTracking();

        if (request.Category is not null)
            query = query.Where(p => p.Category == request.Category);

        if (request.FacilityId is not null)
            query = query.Where(p => p.FacilityId == request.FacilityId);

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        var joined =
            from p in query
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            orderby p.Category, p.FacilityId, p.EffectiveFrom descending
            select new RecordRetentionPolicyDto(p.Id, p.Category, p.FacilityId, f == null ? null : f.Name, p.RetentionYears, p.EffectiveFrom, p.IsActive, p.CreatedAt);

        var policies = await joined.ToListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<RecordRetentionPolicyDto>>(policies);
    }
}
