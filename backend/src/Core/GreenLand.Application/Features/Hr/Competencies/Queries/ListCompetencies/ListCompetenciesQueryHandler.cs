using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Competencies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Competencies.Queries.ListCompetencies;

public sealed class ListCompetenciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCompetenciesQuery, Result<IReadOnlyList<CompetencyDto>>>
{
    public async Task<Result<IReadOnlyList<CompetencyDto>>> Handle(ListCompetenciesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Competencies.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(c => c.IsActive);

        var competencies = await query
            .OrderBy(c => c.Name)
            .Select(c => new CompetencyDto(c.Id, c.Code, c.Name, c.Description, c.Type.ToString(), c.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CompetencyDto>>(competencies);
    }
}
