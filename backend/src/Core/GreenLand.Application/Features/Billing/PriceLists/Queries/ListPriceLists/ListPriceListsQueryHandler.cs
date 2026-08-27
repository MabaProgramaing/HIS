using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PriceLists.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PriceLists.Queries.ListPriceLists;

public sealed class ListPriceListsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPriceListsQuery, Result<IReadOnlyList<PriceListDto>>>
{
    public async Task<Result<IReadOnlyList<PriceListDto>>> Handle(ListPriceListsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PriceLists.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        var priceLists = await query.OrderBy(p => p.Code).ToListAsync(cancellationToken);

        var currencyIds = priceLists.Select(p => p.CurrencyId).Distinct().ToList();
        var currencyCodesById = await dbContext.Currencies.AsNoTracking()
            .Where(c => currencyIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var dtos = priceLists.Select(p => new PriceListDto(p.Id, p.Code, p.Name, p.CurrencyId, currencyCodesById[p.CurrencyId], p.IsActive)).ToList();

        return Result.Success<IReadOnlyList<PriceListDto>>(dtos);
    }
}
