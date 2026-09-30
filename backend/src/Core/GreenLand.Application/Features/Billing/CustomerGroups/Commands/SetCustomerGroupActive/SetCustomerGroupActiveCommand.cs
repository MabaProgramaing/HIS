using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomerGroups.Commands.SetCustomerGroupActive;

/// <summary>A deactivated group keeps its members but stops earning them its discounts.</summary>
public sealed record SetCustomerGroupActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:customers:write";
}
