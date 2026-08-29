using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One posted revaluation adjustment against a <see cref="FixedAsset"/> (spec §37) -- an
/// immutable ledger entry, never updated or deleted, the same shape as <see cref="DepreciationEntry"/>
/// and <see cref="AssetImpairment"/>. Unlike those two, <see cref="Amount"/> can be positive (an
/// increase) or negative (a decrease) since a revaluation moves <see cref="FixedAsset.AcquisitionCost"/>
/// itself in either direction. This ledger is a record of what was posted and when; it does not carry
/// the asset's own before/after cost -- <c>FixedAsset.AcquisitionCost</c> is the live, current value,
/// the same "derive, don't store" precedent this session's other ledger-backed balances already
/// follow.</summary>
public sealed class RevaluationEntry : AuditableEntity
{
    public Guid FixedAssetId { get; private set; }

    public DateOnly RevaluationDate { get; private set; }

    public decimal Amount { get; private set; }

    public Guid JournalEntryId { get; private set; }

    private RevaluationEntry()
    {
    }

    public static RevaluationEntry Create(Guid fixedAssetId, DateOnly revaluationDate, decimal amount, Guid journalEntryId)
    {
        if (fixedAssetId == Guid.Empty)
            throw new ArgumentException("Fixed asset is required.", nameof(fixedAssetId));

        if (amount == 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Revaluation amount cannot be zero.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        return new RevaluationEntry
        {
            FixedAssetId = fixedAssetId,
            RevaluationDate = revaluationDate,
            Amount = amount,
            JournalEntryId = journalEntryId
        };
    }
}
