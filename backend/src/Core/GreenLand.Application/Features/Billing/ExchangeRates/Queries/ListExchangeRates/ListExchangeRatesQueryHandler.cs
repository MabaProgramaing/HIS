using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.ExchangeRates.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.ExchangeRates.Queries.ListExchangeRates;

public sealed class ListExchangeRatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListExchangeRatesQuery, Result<IReadOnlyList<ExchangeRateDto>>>
{
    public async Task<Result<IReadOnlyList<ExchangeRateDto>>> Handle(ListExchangeRatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ExchangeRates.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.CurrencyCode))
        {
            var currencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
            query = query.Where(r => r.CurrencyCode == currencyCode);
        }

        var rates = await query
            .OrderByDescending(r => r.EffectiveDate)
            .Select(r => new ExchangeRateDto(r.Id, r.CurrencyCode, r.Rate, r.EffectiveDate, r.Source, r.RateType))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ExchangeRateDto>>(rates);
    }
}
