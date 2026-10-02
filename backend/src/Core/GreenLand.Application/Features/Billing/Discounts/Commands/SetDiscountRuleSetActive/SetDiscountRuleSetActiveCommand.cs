using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.SetDiscountRuleSetActive;

public sealed record SetDiscountRuleSetActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:discounts:write";
}
