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

        // One read for every entry's lines, then summed per entry in memory -- the same shape
        // ListFixedAssetsQueryHandler uses, and for the same reason: SQLite cannot aggregate a decimal,
        // so the sum cannot go to the server. This query is unpaged, so the round trip it replaces was
        // one per entry for as many payroll journal entries as exist.
        var entryIds = entries.Select(e => e.Id).ToList();

        var totalsByEntry = (await dbContext.PayrollJournalLines.AsNoTracking()
            .Where(l => entryIds.Contains(l.PayrollJournalEntryId))
            .Select(l => new { l.PayrollJournalEntryId, l.DebitAmount, l.CreditAmount })
            .ToListAsync(cancellationToken))
            .GroupBy(l => l.PayrollJournalEntryId)
            .ToDictionary(g => g.Key, g => (Debit: g.Sum(l => l.DebitAmount), Credit: g.Sum(l => l.CreditAmount)));

        var result = entries.Select(entry =>
        {
            // An entry with no lines keeps the zeros the per-entry read produced for it.
            var totals = totalsByEntry.GetValueOrDefault(entry.Id);

            return new PayrollJournalEntryDto(
                entry.Id, entry.PayrollRunId, entry.PayrollRunNumber, entry.BatchNumber, entry.Checksum, entry.Status.ToString(), entry.PostedAt, entry.ExportedAt,
                totals.Debit, totals.Credit);
        }).ToList();

        return Result.Success(result);
    }
}
