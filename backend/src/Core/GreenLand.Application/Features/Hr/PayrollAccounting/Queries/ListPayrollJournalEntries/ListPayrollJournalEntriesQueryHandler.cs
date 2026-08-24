using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollAccounting.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Queries.ListPayrollJournalEntries;

public sealed class ListPayrollJournalEntriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayrollJournalEntriesQuery, Result<List<PayrollJournalEntryDto>>>
{
    public async Task<Result<List<PayrollJournalEntryDto>>> Handle(ListPayrollJournalEntriesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PayrollJournalEntries.AsNoTracking();

        if (request.PayrollRunId is not null)
            query = query.Where(e => e.PayrollRunId == request.PayrollRunId);

        var entries = await (
            from e in query
            join r in dbContext.PayrollRuns.AsNoTracking() on e.PayrollRunId equals r.Id
            orderby e.PostedAt descending
            select new { e.Id, e.PayrollRunId, r.PayrollRunNumber, e.PostedAt })
            .ToListAsync(cancellationToken);

        var result = new List<PayrollJournalEntryDto>();

        foreach (var entry in entries)
        {
            var totals = await dbContext.PayrollJournalLines.AsNoTracking()
                .Where(l => l.PayrollJournalEntryId == entry.Id)
                .Select(l => new { l.DebitAmount, l.CreditAmount })
                .ToListAsync(cancellationToken);

            result.Add(new PayrollJournalEntryDto(
                entry.Id, entry.PayrollRunId, entry.PayrollRunNumber, entry.PostedAt,
                totals.Sum(t => t.DebitAmount), totals.Sum(t => t.CreditAmount)));
        }

        return Result.Success(result);
    }
}
