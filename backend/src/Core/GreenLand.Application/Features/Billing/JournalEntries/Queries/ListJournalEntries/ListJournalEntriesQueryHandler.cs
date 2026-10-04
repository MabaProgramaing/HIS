using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Queries.ListJournalEntries;

public sealed class ListJournalEntriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListJournalEntriesQuery, Result<IReadOnlyList<JournalEntrySummaryDto>>>
{
    public async Task<Result<IReadOnlyList<JournalEntrySummaryDto>>> Handle(ListJournalEntriesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.JournalEntries.AsNoTracking();

        if (request.FiscalPeriodId is { } fiscalPeriodId)
            query = query.Where(e => e.FiscalPeriodId == fiscalPeriodId);

        if (request.BranchId is { } branchId)
            query = query.Where(e => e.Lines.Any(l => l.BranchId == branchId));

        if (request.CompanyId is { } companyId)
            query = query.Where(e => e.Lines.Any(l => l.CompanyId == companyId));

        var entries = await query
            .OrderByDescending(e => e.EntryDate)
            .ThenByDescending(e => e.Number)
            .Select(e => new JournalEntrySummaryDto(
                e.Id, e.Number, e.FiscalPeriodId, e.EntryDate, e.Description, e.Status,
                e.Lines.Sum(l => l.BaseCurrencyDebitAmount),
                e.Lines.Sum(l => l.BaseCurrencyCreditAmount)))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<JournalEntrySummaryDto>>(entries);
    }
}
