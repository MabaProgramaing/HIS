using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Competencies.Queries.ListPositionCompetencies;

public sealed class ListPositionCompetenciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPositionCompetenciesQuery, Result<List<PositionCompetencyDto>>>
{
    public async Task<Result<List<PositionCompetencyDto>>> Handle(ListPositionCompetenciesQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from p in dbContext.PositionCompetencies.AsNoTracking()
            where p.PositionId == request.PositionId
            join c in dbContext.Competencies.AsNoTracking() on p.CompetencyId equals c.Id
            orderby c.Name
            select new PositionCompetencyDto(p.Id, p.PositionId, p.CompetencyId, c.Name, c.Type.ToString(), p.IsMandatory, p.RequiredLevel.ToString()))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
