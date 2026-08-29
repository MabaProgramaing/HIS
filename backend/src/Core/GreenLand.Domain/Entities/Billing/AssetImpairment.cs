using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One posted impairment write-down against a <see cref="FixedAsset"/> (spec §37) -- an
/// immutable ledger entry, never updated or deleted, the same shape as <see cref="DepreciationEntry"/>.
/// Unlike depreciation, an impairment is a one-off recognition that the asset's recoverable value has
/// fallen below its net book value, not a systematic period-by-period charge; it still posts against
/// the asset's own <c>AccumulatedDepreciationAccountId</c> (the same contra-asset account, rather than
/// a separate Accumulated Impairment account, since both represent the same thing on the balance
/// sheet -- value written off the asset's original cost). Accumulated impairment is derived by
/// summing these, never stored on the asset itself, the same "derive, don't store" rule
/// <see cref="DepreciationEntry"/> already follows.</summary>
public sealed class AssetImpairment : AuditableEntity
{
    public Guid FixedAssetId { get; private set; }

    public DateOnly ImpairmentDate { get; private set; }

    public decimal Amount { get; private set; }

    public Guid JournalEntryId { get; private set; }

    private AssetImpairment()
    {
    }

    public static AssetImpairment Create(Guid fixedAssetId, DateOnly impairmentDate, decimal amount, Guid journalEntryId)
    {
        if (fixedAssetId == Guid.Empty)
            throw new ArgumentException("Fixed asset is required.", nameof(fixedAssetId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Impairment amount must be positive.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        return new AssetImpairment
        {
            FixedAssetId = fixedAssetId,
            ImpairmentDate = impairmentDate,
            Amount = amount,
            JournalEntryId = journalEntryId
        };
    }
}
