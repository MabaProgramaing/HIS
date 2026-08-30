using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LoansAndAdvances.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Queries.ListLoanLedgerEntries;

public sealed class ListLoanLedgerEntriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLoanLedgerEntriesQuery, Result<List<LoanLedgerEntryDto>>>
{
    public async Task<Result<List<LoanLedgerEntryDto>>> Handle(ListLoanLedgerEntriesQuery request, CancellationToken cancellationToken)
    {
        var entries = await dbContext.LoanLedgerEntries.AsNoTracking()
            .Where(e => e.LoanId == request.LoanId)
            // Order by Id (time-ordered GUID v7) not CreatedAt -- the SQLite test fixture cannot
            // ORDER BY a DateTimeOffset column, and Id preserves creation order anyway.
            .OrderBy(e => e.Id)
            .Select(e => new LoanLedgerEntryDto(
                e.Id, e.LoanId, e.EntryType.ToString(), e.Amount, e.EffectiveDate, e.ReferenceType, e.ReferenceId, e.Notes, e.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(entries);
    }
}
