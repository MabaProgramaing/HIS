using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierPurchaseLimit;

/// <summary>Sets, or with a null limit removes, the most that may be owed to a supplier at once (spec §122).</summary>
public sealed record SetSupplierPurchaseLimitCommand(Guid Id, decimal? Limit) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:suppliers:set-limit";
}
