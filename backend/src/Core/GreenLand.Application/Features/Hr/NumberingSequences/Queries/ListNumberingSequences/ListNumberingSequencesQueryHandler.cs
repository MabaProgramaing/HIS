using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.NumberingSequences.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.NumberingSequences.Queries.ListNumberingSequences;

public sealed class ListNumberingSequencesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListNumberingSequencesQuery, Result<List<NumberingSequenceDto>>>
{
    public async Task<Result<List<NumberingSequenceDto>>> Handle(ListNumberingSequencesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.NumberingSequences.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(s => s.FacilityId == request.FacilityId);

        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        var items = await (
            from s in query
            join f in dbContext.Facilities.AsNoTracking() on s.FacilityId equals f.Id into facilityJoin
            from f in facilityJoin.DefaultIfEmpty()
            orderby s.SequenceType, s.FacilityId
            select new NumberingSequenceDto(s.Id, s.FacilityId, f == null ? null : f.Name, s.SequenceType, s.Prefix, s.NextValue, s.Padding, s.IsActive, s.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
