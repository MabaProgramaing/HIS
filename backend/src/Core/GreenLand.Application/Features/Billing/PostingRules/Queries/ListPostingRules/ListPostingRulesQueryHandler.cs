using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PostingRules.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PostingRules.Queries.ListPostingRules;

public sealed class ListPostingRulesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPostingRulesQuery, Result<IReadOnlyList<PostingRuleDto>>>
{
    public async Task<Result<IReadOnlyList<PostingRuleDto>>> Handle(ListPostingRulesQuery request, CancellationToken cancellationToken)
    {
        var rules = await dbContext.PostingRules.AsNoTracking().OrderBy(r => r.Event).ToListAsync(cancellationToken);

        var accountIds = rules
            .SelectMany(r => new[] { r.DebitAccountId, r.CreditAccountId, r.TaxAccountId })
            .Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();

        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Code, cancellationToken);

        var dtos = rules
            .Select(r => new PostingRuleDto(
                r.Id, r.Event,
                r.DebitAccountId, r.DebitAccountId is { } dId ? accountsById[dId] : null,
                r.CreditAccountId, r.CreditAccountId is { } cId ? accountsById[cId] : null,
                r.TaxAccountId, r.TaxAccountId is { } tId ? accountsById[tId] : null,
                r.IsActive))
            .ToList();

        return Result.Success<IReadOnlyList<PostingRuleDto>>(dtos);
    }
}
