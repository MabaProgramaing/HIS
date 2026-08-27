using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PriceLists.Commands.CreatePriceList;

public sealed record CreatePriceListCommand(string Code, string Name, Guid CurrencyId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:price-lists:write";
}
