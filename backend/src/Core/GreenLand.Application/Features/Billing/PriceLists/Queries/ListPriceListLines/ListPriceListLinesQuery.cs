using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PriceLists.DTOs;

namespace GreenLand.Application.Features.Billing.PriceLists.Queries.ListPriceListLines;

public sealed record ListPriceListLinesQuery(Guid PriceListId) : IQuery<Result<IReadOnlyList<PriceListLineDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:price-lists:read";
}
