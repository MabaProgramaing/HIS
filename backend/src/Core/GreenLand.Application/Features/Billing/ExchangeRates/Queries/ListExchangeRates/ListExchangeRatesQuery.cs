using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.ExchangeRates.DTOs;

namespace GreenLand.Application.Features.Billing.ExchangeRates.Queries.ListExchangeRates;

public sealed record ListExchangeRatesQuery(string? CurrencyCode = null) : IQuery<Result<IReadOnlyList<ExchangeRateDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:exchange-rates:read";
}
