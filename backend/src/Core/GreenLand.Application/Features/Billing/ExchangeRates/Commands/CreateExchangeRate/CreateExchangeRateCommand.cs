using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.ExchangeRates.Commands.CreateExchangeRate;

public sealed record CreateExchangeRateCommand(
    string CurrencyCode, decimal Rate, DateOnly EffectiveDate, ExchangeRateSource Source, ExchangeRateType RateType = ExchangeRateType.Average)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:exchange-rates:write";
}
