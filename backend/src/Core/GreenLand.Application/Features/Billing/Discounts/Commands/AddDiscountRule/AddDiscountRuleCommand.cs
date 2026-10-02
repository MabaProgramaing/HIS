using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.AddDiscountRule;

/// <summary>Appends a rule to a discount rule set. A tier is another rule with a higher breakpoint:
/// <paramref name="MinimumQuantity"/> for Line/Item rules, <paramref name="MinimumAmount"/> for Invoice rules.</summary>
public sealed record AddDiscountRuleCommand(
    Guid DiscountRuleSetId,
    DiscountStage Stage,
    InvoiceDiscountType ValueType,
    decimal Value,
    Guid? ItemId,
    Guid? ItemCategoryId,
    decimal MinimumQuantity,
    decimal MinimumAmount) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:discounts:write";
}
