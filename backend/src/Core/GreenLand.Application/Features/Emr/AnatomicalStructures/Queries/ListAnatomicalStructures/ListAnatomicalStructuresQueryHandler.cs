using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.AnatomicalStructures.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.AnatomicalStructures.Queries.ListAnatomicalStructures;

public sealed class ListAnatomicalStructuresQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAnatomicalStructuresQuery, Result<IReadOnlyList<AnatomicalStructureDto>>>
{
    public async Task<Result<IReadOnlyList<AnatomicalStructureDto>>> Handle(ListAnatomicalStructuresQuery request, CancellationToken cancellationToken)
    {
        var structures = await dbContext.AnatomicalStructures.AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.DisplayName)
            .Select(s => new AnatomicalStructureDto(
                s.Id, s.Code, s.DisplayName, s.AnatomicalSystem.ToString(), s.AnatomicalRegion.ToString(),
                s.SupportsLaterality, s.ParentStructureId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AnatomicalStructureDto>>(structures);
    }
}
