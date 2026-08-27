using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Currencies.Queries.ListCurrencies;

public sealed class ListCurrenciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCurrenciesQuery, Result<IReadOnlyList<CurrencyDto>>>
{
    public async Task<Result<IReadOnlyList<CurrencyDto>>> Handle(ListCurrenciesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Currencies.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(c => c.IsActive);

        var currencies = await query
            .OrderBy(c => c.Code)
            .Select(c => new CurrencyDto(c.Id, c.Code, c.Name, c.Symbol, c.DecimalPlaces, c.IsBaseCurrency, c.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CurrencyDto>>(currencies);
    }
}
