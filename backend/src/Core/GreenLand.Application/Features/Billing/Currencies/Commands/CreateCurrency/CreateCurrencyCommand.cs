using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Currencies.Commands.CreateCurrency;

public sealed record CreateCurrencyCommand(string Code, string Name, string Symbol, int DecimalPlaces, bool IsBaseCurrency)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:currencies:write";
}
