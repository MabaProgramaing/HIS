using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Customers.Commands.SetCustomerCurrency;

/// <summary>Sets the currency the customer is invoiced in by default (spec §44), or with null the base currency.</summary>
public sealed record SetCustomerCurrencyCommand(Guid CustomerId, string? CurrencyCode) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:customers:write";
}
