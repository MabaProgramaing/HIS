using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PriceLists.DTOs;

namespace GreenLand.Application.Features.Billing.PriceLists.Queries.GetItemPrice;

public sealed record GetItemPriceQuery(Guid PriceListId, Guid ItemId, decimal Quantity, DateOnly AsOfDate)
    : IQuery<Result<ResolvedItemPriceDto>>, IRequirePermission
{
    public string PermissionCode => "billing:price-lists:read";
}
