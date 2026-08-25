using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.JournalEntries.Queries.GetJournalEntryById;

public sealed class GetJournalEntryByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetJournalEntryByIdQuery, Result<JournalEntryDto>>
{
    public async Task<Result<JournalEntryDto>> Handle(GetJournalEntryByIdQuery request, CancellationToken cancellationToken)
    {
        var entry = await dbContext.JournalEntries.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (entry is null)
            return Result.Failure<JournalEntryDto>(Error.NotFound("JournalEntry.NotFound", $"Journal entry '{request.Id}' was not found."));

        var lines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => l.JournalEntryId == request.Id)
            .Join(dbContext.Accounts.AsNoTracking(), l => l.AccountId, a => a.Id, (l, a) => new JournalEntryLineDto(
                l.Id, l.AccountId, a.Code, a.Name, l.Description, l.CurrencyCode, l.ExchangeRate,
                l.DebitAmount, l.CreditAmount, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount))
            .ToListAsync(cancellationToken);

        var dto = new JournalEntryDto(
            entry.Id, entry.Number, entry.FiscalPeriodId, entry.EntryDate, entry.Description, entry.Status,
            entry.SourceType, entry.SourceId, entry.ReversalOfJournalEntryId, entry.ReversedByJournalEntryId,
            entry.PostedAt, lines);

        return Result.Success(dto);
    }
}
