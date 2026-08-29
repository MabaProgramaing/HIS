using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesTerritories.Commands.CreateSalesTerritory;

public sealed record CreateSalesTerritoryCommand(string Code, string Name) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-territories:write";
}
