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

        var lineEntities = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => l.JournalEntryId == request.Id)
            .ToListAsync(cancellationToken);

        var accountIds = lineEntities.Select(l => l.AccountId).Distinct().ToList();
        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => (a.Code, a.Name), cancellationToken);

        var costCenterIds = lineEntities.Where(l => l.CostCenterId is not null).Select(l => l.CostCenterId!.Value).Distinct().ToList();
        var costCentersById = await dbContext.BillingCostCenters.AsNoTracking()
            .Where(c => costCenterIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var profitCenterIds = lineEntities.Where(l => l.ProfitCenterId is not null).Select(l => l.ProfitCenterId!.Value).Distinct().ToList();
        var profitCentersById = await dbContext.ProfitCenters.AsNoTracking()
            .Where(p => profitCenterIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Code, cancellationToken);

        var lines = lineEntities.Select(l => new JournalEntryLineDto(
            l.Id, l.AccountId, accountsById[l.AccountId].Code, accountsById[l.AccountId].Name, l.Description, l.CurrencyCode, l.ExchangeRate,
            l.DebitAmount, l.CreditAmount, l.BaseCurrencyDebitAmount, l.BaseCurrencyCreditAmount,
            l.CostCenterId, l.CostCenterId is null ? null : costCentersById[l.CostCenterId.Value],
            l.ProfitCenterId, l.ProfitCenterId is null ? null : profitCentersById[l.ProfitCenterId.Value]))
            .ToList();

        var dto = new JournalEntryDto(
            entry.Id, entry.Number, entry.FiscalPeriodId, entry.EntryDate, entry.Description, entry.Status,
            entry.SourceType, entry.SourceId, entry.ReversalOfJournalEntryId, entry.ReversedByJournalEntryId,
            entry.PostedAt, lines);

        return Result.Success(dto);
    }
}
