using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Discounts.Queries.ListDiscountCalculationPolicies;

public sealed class ListDiscountCalculationPoliciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDiscountCalculationPoliciesQuery, Result<IReadOnlyList<DiscountCalculationPolicyDto>>>
{
    public async Task<Result<IReadOnlyList<DiscountCalculationPolicyDto>>> Handle(
        ListDiscountCalculationPoliciesQuery request, CancellationToken cancellationToken)
    {
        var configured = await dbContext.DiscountCalculationPolicies.AsNoTracking().ToDictionaryAsync(p => p.Direction, cancellationToken);
        var fallback = DiscountCalculationOrder.Default;

        var dtos = Enum.GetValues<DiscountDirection>()
            .Select(direction => configured.TryGetValue(direction, out var p)
                ? new DiscountCalculationPolicyDto(direction, p.FirstStage, p.SecondStage, p.ThirdStage, p.TaxBase, IsConfigured: true)
                : new DiscountCalculationPolicyDto(direction, fallback.Stages[0], fallback.Stages[1], fallback.Stages[2], fallback.TaxBase, IsConfigured: false))
            .ToList();

        return Result.Success<IReadOnlyList<DiscountCalculationPolicyDto>>(dtos);
    }
}
