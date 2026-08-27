using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PriceLists.DTOs;

namespace GreenLand.Application.Features.Billing.PriceLists.Queries.ListPriceLists;

public sealed record ListPriceListsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<PriceListDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:price-lists:read";
}
