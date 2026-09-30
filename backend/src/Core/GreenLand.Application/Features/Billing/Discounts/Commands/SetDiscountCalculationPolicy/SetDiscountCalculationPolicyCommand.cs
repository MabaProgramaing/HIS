using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.SetDiscountCalculationPolicy;

/// <summary>Sets spec §43's calculation order for one direction, creating its policy the first time.</summary>
public sealed record SetDiscountCalculationPolicyCommand(
    DiscountDirection Direction,
    DiscountStage FirstStage,
    DiscountStage SecondStage,
    DiscountStage ThirdStage,
    DiscountTaxBase TaxBase) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:discounts:write";
}
