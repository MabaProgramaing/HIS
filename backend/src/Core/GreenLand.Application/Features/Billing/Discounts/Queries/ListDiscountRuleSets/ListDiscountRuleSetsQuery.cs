using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts.DTOs;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Discounts.Queries.ListDiscountRuleSets;

/// <summary>Discount rule sets, for the admin page and for the invoice pickers' auto-complete. Given
/// <paramref name="ApplicableOn"/> and a party, only sets that could discount that invoice are returned --
/// active, in date, for that direction and party -- so a picker never offers a discount that would be refused.</summary>
/// <param name="Search">Matched against the code and both names.</param>
public sealed record ListDiscountRuleSetsQuery(
    bool IncludeInactive = false,
    DiscountDirection? Direction = null,
    string? Search = null,
    DateOnly? ApplicableOn = null,
    Guid? CustomerId = null,
    Guid? SupplierId = null,
    Guid? ContractId = null) : IQuery<Result<IReadOnlyList<DiscountRuleSetDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:discounts:read";
}
