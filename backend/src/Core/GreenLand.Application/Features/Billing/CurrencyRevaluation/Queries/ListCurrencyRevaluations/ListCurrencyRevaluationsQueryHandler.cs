using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CurrencyRevaluation.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CurrencyRevaluation.Queries.ListCurrencyRevaluations;

public sealed class ListCurrencyRevaluationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCurrencyRevaluationsQuery, Result<IReadOnlyList<CurrencyRevaluationDto>>>
{
    public async Task<Result<IReadOnlyList<CurrencyRevaluationDto>>> Handle(ListCurrencyRevaluationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CurrencyRevaluationEntries.AsNoTracking().AsQueryable();

        if (request.AccountId is not null)
            query = query.Where(e => e.AccountId == request.AccountId);

        if (request.CompanyId is { } companyId)
            query = query.Where(e => e.CompanyId == companyId);

        var entries = await query
            .OrderByDescending(e => e.PeriodEndDate)
            .Join(dbContext.Accounts.AsNoTracking(), e => e.AccountId, a => a.Id, (e, a) => new { Entry = e, Account = a })
            .Select(x => new CurrencyRevaluationDto(
                x.Entry.Id, x.Entry.AccountId, x.Account.Code, x.Account.Name, x.Entry.CurrencyCode,
                x.Entry.PeriodEndDate, x.Entry.ForeignBalance, x.Entry.RateUsed, x.Entry.AdjustmentAmount, x.Entry.JournalEntryId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CurrencyRevaluationDto>>(entries);
    }
}
