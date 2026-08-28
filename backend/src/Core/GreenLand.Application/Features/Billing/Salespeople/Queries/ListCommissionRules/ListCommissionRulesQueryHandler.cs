using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.ListCommissionRules;

public sealed class ListCommissionRulesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCommissionRulesQuery, Result<IReadOnlyList<CommissionRuleDto>>>
{
    public async Task<Result<IReadOnlyList<CommissionRuleDto>>> Handle(ListCommissionRulesQuery request, CancellationToken cancellationToken)
    {
        var rules = await dbContext.CommissionRules.AsNoTracking()
            .Where(r => r.SalespersonId == request.SalespersonId)
            .OrderBy(r => r.MinimumRevenue)
            .Select(r => new CommissionRuleDto(r.Id, r.SalespersonId, r.MinimumRevenue, r.CommissionPercentage))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CommissionRuleDto>>(rules);
    }
}
