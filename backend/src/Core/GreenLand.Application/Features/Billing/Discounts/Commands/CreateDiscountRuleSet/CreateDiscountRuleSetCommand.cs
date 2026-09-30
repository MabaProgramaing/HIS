using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Discounts.Commands.CreateDiscountRuleSet;

/// <summary>Creates an empty discount program (spec §42) -- add its rules afterward via
/// <c>AddDiscountRuleCommand</c>. The party fields narrow who it applies to; leave them null for everyone.</summary>
public sealed record CreateDiscountRuleSetCommand(
    string Code,
    string NameEn,
    string? NameAr,
    DiscountKind Kind,
    DiscountDirection Direction,
    DiscountApplication Application,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    Guid? CustomerId,
    Guid? CustomerGroupId,
    Guid? SupplierId,
    Guid? ContractId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:discounts:write";
}
