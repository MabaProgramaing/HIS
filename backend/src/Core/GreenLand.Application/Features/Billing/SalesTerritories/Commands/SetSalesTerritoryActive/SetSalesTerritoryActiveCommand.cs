using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesTerritories.Commands.SetSalesTerritoryActive;

public sealed record SetSalesTerritoryActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-territories:write";
}
