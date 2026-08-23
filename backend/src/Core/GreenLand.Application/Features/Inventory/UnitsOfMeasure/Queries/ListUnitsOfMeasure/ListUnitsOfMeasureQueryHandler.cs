using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.UnitsOfMeasure.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Queries.ListUnitsOfMeasure;

public sealed class ListUnitsOfMeasureQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListUnitsOfMeasureQuery, Result<IReadOnlyList<UnitOfMeasureDto>>>
{
    public async Task<Result<IReadOnlyList<UnitOfMeasureDto>>> Handle(ListUnitsOfMeasureQuery request, CancellationToken cancellationToken)
    {
        var uoms = await dbContext.UnitsOfMeasure
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.Code)
            .Select(u => new UnitOfMeasureDto(u.Id, u.Code, u.Name, u.ArabicName, u.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<UnitOfMeasureDto>>(uoms);
    }
}
