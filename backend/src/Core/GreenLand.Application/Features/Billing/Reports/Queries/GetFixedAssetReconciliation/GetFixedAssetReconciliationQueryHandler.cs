using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetFixedAssetReconciliation;

public sealed class GetFixedAssetReconciliationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetFixedAssetReconciliationQuery, Result<FixedAssetReconciliationDto>>
{
    public async Task<Result<FixedAssetReconciliationDto>> Handle(GetFixedAssetReconciliationQuery request, CancellationToken cancellationToken)
    {
        var assets = await dbContext.FixedAssets.AsNoTracking()
            .Where(a => a.Status == FixedAssetStatus.Active)
            .Select(a => new { a.Id, a.AssetAccountId, a.AccumulatedDepreciationAccountId, a.AcquisitionCost })
            .ToListAsync(cancellationToken);

        var assetIds = assets.Select(a => a.Id).ToList();

        // Accumulated depreciation/impairment are derived from their own append-only ledgers, never
        // stored -- the same reasoning ListFixedAssetsQueryHandler already follows.
        var accumulatedByAsset = await dbContext.DepreciationEntries.AsNoTracking()
            .Where(e => assetIds.Contains(e.FixedAssetId))
            .Select(e => new { e.FixedAssetId, e.Amount })
            .ToListAsync(cancellationToken);

        var impairedByAsset = await dbContext.AssetImpairments.AsNoTracking()
            .Where(e => assetIds.Contains(e.FixedAssetId))
            .Select(e => new { e.FixedAssetId, e.Amount })
            .ToListAsync(cancellationToken);

        var accumulatedTotals = accumulatedByAsset.GroupBy(e => e.FixedAssetId).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
        var impairedTotals = impairedByAsset.GroupBy(e => e.FixedAssetId).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));

        // Subledger side: acquisition cost grouped by Asset account, accumulated depreciation +
        // impairment grouped by Accumulated Depreciation account -- two account roles, not one, unlike
        // AR/AP's single receivable/payable account. Every register figure here is a positive amount
        // (an asset costs something, depreciation accumulates as a positive total), but the GL side
        // is Debit-minus-Credit throughout this codebase (see AccountReconciliationLineDto), and
        // depreciation is *credited* to the contra-asset account -- so the Accumulated Depreciation
        // side is subtracted, not added, to land in the same Debit-minus-Credit convention as its own
        // GL balance.
        var subledgerByAccount = new Dictionary<Guid, decimal>();

        foreach (var asset in assets)
        {
            subledgerByAccount[asset.AssetAccountId] = subledgerByAccount.GetValueOrDefault(asset.AssetAccountId) + asset.AcquisitionCost;

            var contra = accumulatedTotals.GetValueOrDefault(asset.Id) + impairedTotals.GetValueOrDefault(asset.Id);
            subledgerByAccount[asset.AccumulatedDepreciationAccountId] = subledgerByAccount.GetValueOrDefault(asset.AccumulatedDepreciationAccountId) - contra;
        }

        var accountIds = subledgerByAccount.Keys.ToList();

        var postedOrReversedEntryIds = await dbContext.JournalEntries.AsNoTracking()
            .Where(e => e.Status == JournalEntryStatus.Posted || e.Status == JournalEntryStatus.Reversed)
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        // Materialize then aggregate in memory, not a GroupBy translated to SQL -- the same
        // established reasoning every other reconciliation handler in this codebase follows.
        var journalEntryLines = await dbContext.JournalEntryLines.AsNoTracking()
            .Where(l => accountIds.Contains(l.AccountId) && postedOrReversedEntryIds.Contains(l.JournalEntryId))
            .ToListAsync(cancellationToken);

        var glByAccount = journalEntryLines
            .GroupBy(l => l.AccountId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.BaseCurrencyDebitAmount) - g.Sum(l => l.BaseCurrencyCreditAmount));

        var accountsById = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var lines = accountIds
            .Select(accountId =>
            {
                var account = accountsById[accountId];
                var subledgerBalance = subledgerByAccount[accountId];
                var glBalance = glByAccount.GetValueOrDefault(accountId);
                return new AccountReconciliationLineDto(account.Id, account.Code, account.Name, subledgerBalance, glBalance, subledgerBalance - glBalance);
            })
            .OrderBy(l => l.AccountCode)
            .ToList();

        var dto = new FixedAssetReconciliationDto(
            lines, lines.Sum(l => l.SubledgerBalance), lines.Sum(l => l.GlBalance), lines.Sum(l => l.Difference));

        return Result.Success(dto);
    }
}
