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
            // Order by Id (time-ordered GUID v7) not PostedAt -- the SQLite test fixture cannot ORDER BY a
            // DateTimeOffset column, and Id preserves creation order anyway.
            orderby e.Id descending
            select new { e.Id, e.PayrollRunId, r.PayrollRunNumber, e.BatchNumber, e.Checksum, e.Status, e.PostedAt, e.ExportedAt })
            .ToListAsync(cancellationToken);

        var result = new List<PayrollJournalEntryDto>();

        foreach (var entry in entries)
        {
            var totals = await dbContext.PayrollJournalLines.AsNoTracking()
                .Where(l => l.PayrollJournalEntryId == entry.Id)
                .Select(l => new { l.DebitAmount, l.CreditAmount })
                .ToListAsync(cancellationToken);

            result.Add(new PayrollJournalEntryDto(
                entry.Id, entry.PayrollRunId, entry.PayrollRunNumber, entry.BatchNumber, entry.Checksum, entry.Status.ToString(), entry.PostedAt, entry.ExportedAt,
                totals.Sum(t => t.DebitAmount), totals.Sum(t => t.CreditAmount)));
        }

        return Result.Success(result);
    }
}
