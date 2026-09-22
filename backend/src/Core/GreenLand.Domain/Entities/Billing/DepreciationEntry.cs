using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One posted depreciation run against a <see cref="FixedAsset"/> (spec §38) -- an
/// immutable ledger entry, never updated or deleted. Accumulated depreciation and net book value are
/// both derived by summing these, never stored on the asset itself, the same "derive, don't store"
/// rule <c>StockBalance</c> and this session's other subledger balances already follow.</summary>
public sealed class DepreciationEntry : AuditableEntity
{
    public Guid FixedAssetId { get; private set; }

    public DateOnly PeriodEndDate { get; private set; }

    public decimal Amount { get; private set; }

    public Guid JournalEntryId { get; private set; }

    /// <summary>Units the asset was used for in the period; only recorded for units-of-production.</summary>
    public decimal? Units { get; private set; }

    private DepreciationEntry()
    {
    }

    public static DepreciationEntry Create(Guid fixedAssetId, DateOnly periodEndDate, decimal amount, Guid journalEntryId, decimal? units = null)
    {
        if (fixedAssetId == Guid.Empty)
            throw new ArgumentException("Fixed asset is required.", nameof(fixedAssetId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Depreciation amount must be positive.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        return new DepreciationEntry
        {
            FixedAssetId = fixedAssetId,
            PeriodEndDate = periodEndDate,
            Amount = amount,
            JournalEntryId = journalEntryId,
            Units = units
        };
    }
}
