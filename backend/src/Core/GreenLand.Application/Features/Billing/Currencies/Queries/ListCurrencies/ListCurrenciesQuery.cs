using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies.DTOs;

namespace GreenLand.Application.Features.Billing.Currencies.Queries.ListCurrencies;

public sealed record ListCurrenciesQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<CurrencyDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:currencies:read";
}
