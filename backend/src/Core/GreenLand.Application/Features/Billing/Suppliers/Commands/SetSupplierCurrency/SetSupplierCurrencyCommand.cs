using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierCurrency;

/// <summary>Sets the currency the supplier is invoiced in by default (spec §44), or with null the base currency.</summary>
public sealed record SetSupplierCurrencyCommand(Guid SupplierId, string? CurrencyCode) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:suppliers:write";
}
