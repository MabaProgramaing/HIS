using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PriceLists.Commands.AddPriceListLine;

public sealed record AddPriceListLineCommand(
    Guid PriceListId,
    Guid ItemId,
    decimal Price,
    decimal MinimumQuantity,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:price-lists:write";
}
