using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts.DTOs;

namespace GreenLand.Application.Features.Billing.Discounts.Queries.ListDiscountCalculationPolicies;

/// <summary>The calculation order in force for every direction -- the configured one, or the default.</summary>
public sealed record ListDiscountCalculationPoliciesQuery : IQuery<Result<IReadOnlyList<DiscountCalculationPolicyDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:discounts:read";
}
