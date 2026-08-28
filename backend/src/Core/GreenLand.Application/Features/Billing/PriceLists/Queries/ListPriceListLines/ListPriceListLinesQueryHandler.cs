using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PriceLists.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PriceLists.Queries.ListPriceListLines;

public sealed class ListPriceListLinesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPriceListLinesQuery, Result<IReadOnlyList<PriceListLineDto>>>
{
    public async Task<Result<IReadOnlyList<PriceListLineDto>>> Handle(ListPriceListLinesQuery request, CancellationToken cancellationToken)
    {
        var lines = await dbContext.PriceListLines.AsNoTracking()
            .Where(l => l.PriceListId == request.PriceListId)
            .OrderBy(l => l.ItemId).ThenBy(l => l.MinimumQuantity).ThenBy(l => l.EffectiveFrom)
            .ToListAsync(cancellationToken);

        var itemIds = lines.Select(l => l.ItemId).Distinct().ToList();
        var itemsById = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => (i.Code, i.Name), cancellationToken);

        var dtos = lines.Select(l => new PriceListLineDto(
            l.Id, l.PriceListId, l.ItemId, itemsById[l.ItemId].Code, itemsById[l.ItemId].Name,
            l.Price, l.MinimumQuantity, l.EffectiveFrom, l.EffectiveTo))
            .ToList();

        return Result.Success<IReadOnlyList<PriceListLineDto>>(dtos);
    }
}
