using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An entry in the Fixed Asset Register (spec §36), linked to three GL accounts it posts
/// against: the asset's own cost account, its contra-asset Accumulated Depreciation account, and the
/// Depreciation Expense account each depreciation run debits. Creating one does <b>not</b> post a
/// Journal Entry -- the register only tracks an asset for depreciation purposes; its acquisition is
/// assumed already recorded elsewhere (a Purchase Invoice or manual entry), the same reasoning an
/// incoming <see cref="Cheque"/> stays unposted until actually deposited. The first real GL event is
/// a depreciation run (<see cref="DepreciationEntry"/>, application-layer orchestrated).
/// <see cref="MonthlyDepreciationAmount"/> is derived, never stored, the same "derive, don't store"
/// precedent this session's other ledger-backed balances already follow. <see cref="CostCenterId"/>
/// is assigned after the fact via <c>TransferFixedAsset</c> (spec §37 Transfer), not at
/// <see cref="Create"/> time -- the same after-the-fact-dimension pattern
/// <c>Salesperson.SalesTerritoryId</c>/<c>SalesTeamId</c> already established; only the current
/// location is tracked, no separate transfer-history ledger, the simplest version that's still real.
/// <see cref="Revalue"/> adjusts <see cref="AcquisitionCost"/> itself (spec §37 Revaluation) --
/// <see cref="MonthlyDepreciationAmount"/> and every write-off's own "clear the full cost" line both
/// read this property live, so a revaluation needs no coordinated change anywhere else; unlike
/// <see cref="AssetImpairment"/> (which reduces net book value via the accumulated-depreciation
/// account instead), Revaluation changes the cost basis itself. No revaluation-surplus-vs-loss
/// account split, no reversal-of-a-prior-revaluation tracking, and no separate "original cost" kept
/// once revalued -- all documented simplifications, the same "simplest version that's still real"
/// reasoning <see cref="TransferToCostCenter"/> already follows (only the current state matters
/// here, not a memo of what it used to be).
/// <see cref="SplitFromFixedAssetId"/> traces a split-created asset back to the original it came
/// from (spec §37 Asset Split) -- application-layer orchestrated, mirroring
/// <see cref="JournalEntry.ReversalOfJournalEntryId"/>'s own one-way lineage FK. Splitting an asset
/// with any depreciation/impairment/revaluation history already posted is deliberately unsupported:
/// there would be no principled way to reattribute those existing ledger rows across the new child
/// assets, so a split is only allowed while the original is still exactly as acquired.
/// <see cref="MergedIntoFixedAssetId"/> is Merge's mirror-image lineage FK (spec §37 Asset Merge,
/// itself marked optional in the spec) -- set on each source asset once combined into one new
/// asset, application-layer orchestrated, under the exact same no-history precondition Split
/// already established (and for the same reason: no principled way to combine each source's own
/// existing ledger rows into the merged asset's single ledger).
/// </summary>
public sealed class FixedAsset : AuditableEntity
{
    /// <summary>The group company this fixed asset belongs to (spec §47); null in a single-company setup. Depreciation, impairment, revaluation, sale and disposal post to this company's books.</summary>
    public Guid? CompanyId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? SerialNumber { get; private set; }

    public Guid? CostCenterId { get; private set; }

    /// <summary>Spec §36 Asset Categories/Classes -- set at registration, unlike <see cref="CostCenterId"/>
    /// which is only ever assigned after the fact via <see cref="TransferToCostCenter"/>. A category is
    /// intrinsic to what the asset is, not where it currently sits.</summary>
    public Guid? AssetCategoryId { get; private set; }

    public Guid? AssetClassId { get; private set; }

    public Guid AssetAccountId { get; private set; }

    public Guid AccumulatedDepreciationAccountId { get; private set; }

    public Guid DepreciationExpenseAccountId { get; private set; }

    public DateOnly AcquisitionDate { get; private set; }

    public decimal AcquisitionCost { get; private set; }

    public decimal ResidualValue { get; private set; }

    public int UsefulLifeMonths { get; private set; }

    public DepreciationMethod DepreciationMethod { get; private set; }

    /// <summary>What the asset is expected to produce over its whole life (hours, kilometres, items). Only for units-of-production.</summary>
    public decimal? TotalExpectedUnits { get; private set; }

    public DateOnly DepreciationStartDate { get; private set; }

    public FixedAssetStatus Status { get; private set; }

    public Guid? SplitFromFixedAssetId { get; private set; }

    public Guid? MergedIntoFixedAssetId { get; private set; }

    /// <summary>Straight-line only this slice -- see <see cref="DepreciationMethod"/>'s own remarks.</summary>
    /// <summary>The straight-line monthly figure. Other methods vary by period -- see the depreciation calculator.</summary>
    public decimal MonthlyDepreciationAmount => Math.Round((AcquisitionCost - ResidualValue) / UsefulLifeMonths, 4);

    private FixedAsset()
    {
    }

    public static FixedAsset Create(
        string code,
        string name,
        Guid assetAccountId,
        Guid accumulatedDepreciationAccountId,
        Guid depreciationExpenseAccountId,
        DateOnly acquisitionDate,
        decimal acquisitionCost,
        decimal residualValue,
        int usefulLifeMonths,
        DateOnly depreciationStartDate,
        string? serialNumber = null,
        Guid? splitFromFixedAssetId = null,
        DepreciationMethod depreciationMethod = DepreciationMethod.StraightLine,
        decimal? totalExpectedUnits = null,
        Guid? assetCategoryId = null,
        Guid? assetClassId = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Asset code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Asset name is required.", nameof(name));

        if (assetAccountId == Guid.Empty || accumulatedDepreciationAccountId == Guid.Empty || depreciationExpenseAccountId == Guid.Empty)
            throw new ArgumentException("Asset, accumulated depreciation, and depreciation expense accounts are all required.", nameof(assetAccountId));

        if (acquisitionCost <= 0)
            throw new ArgumentOutOfRangeException(nameof(acquisitionCost), "Acquisition cost must be positive.");

        if (residualValue < 0)
            throw new ArgumentOutOfRangeException(nameof(residualValue), "Residual value cannot be negative.");

        if (residualValue >= acquisitionCost)
            throw new ArgumentException("Residual value must be less than acquisition cost.", nameof(residualValue));

        if (usefulLifeMonths <= 0)
            throw new ArgumentOutOfRangeException(nameof(usefulLifeMonths), "Useful life must be at least one month.");

        if (depreciationStartDate < acquisitionDate)
            throw new ArgumentException("Depreciation cannot start before the acquisition date.", nameof(depreciationStartDate));

        if (!Enum.IsDefined(depreciationMethod))
            throw new ArgumentOutOfRangeException(nameof(depreciationMethod), "Unknown depreciation method.");

        if (depreciationMethod == DepreciationMethod.UnitsOfProduction && totalExpectedUnits is not > 0)
            throw new ArgumentException("Units-of-production depreciation needs the total units the asset is expected to produce.", nameof(totalExpectedUnits));

        if (depreciationMethod != DepreciationMethod.UnitsOfProduction && totalExpectedUnits is not null)
            throw new ArgumentException("Expected units apply only to units-of-production depreciation.", nameof(totalExpectedUnits));

        return new FixedAsset
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            SerialNumber = string.IsNullOrWhiteSpace(serialNumber) ? null : serialNumber.Trim(),
            AssetAccountId = assetAccountId,
            AccumulatedDepreciationAccountId = accumulatedDepreciationAccountId,
            DepreciationExpenseAccountId = depreciationExpenseAccountId,
            AcquisitionDate = acquisitionDate,
            AcquisitionCost = acquisitionCost,
            ResidualValue = residualValue,
            UsefulLifeMonths = usefulLifeMonths,
            DepreciationMethod = depreciationMethod,
            TotalExpectedUnits = totalExpectedUnits,
            DepreciationStartDate = depreciationStartDate,
            Status = FixedAssetStatus.Active,
            SplitFromFixedAssetId = splitFromFixedAssetId,
            AssetCategoryId = assetCategoryId,
            AssetClassId = assetClassId
        };
    }

    public void MarkDisposed()
    {
        if (Status != FixedAssetStatus.Active)
            throw new InvalidOperationException($"Cannot dispose an asset in {Status} status.");

        Status = FixedAssetStatus.Disposed;
    }

    /// <summary>Retires this asset because it was combined into <paramref name="targetFixedAssetId"/>
    /// (spec §37 Asset Merge) -- disposes it the same way <see cref="MarkDisposed"/> does, plus
    /// records where its value went.</summary>
    public void MarkMergedInto(Guid targetFixedAssetId)
    {
        MarkDisposed();
        MergedIntoFixedAssetId = targetFixedAssetId;
    }

    public void TransferToCostCenter(Guid? costCenterId) => CostCenterId = costCenterId;

    /// <summary>Adjusts <see cref="AcquisitionCost"/> up (positive) or down (negative). The resulting
    /// cost must stay above <see cref="ResidualValue"/> -- the same invariant <see cref="Create"/>
    /// itself enforces.</summary>
    public void Revalue(decimal adjustmentAmount)
    {
        if (Status != FixedAssetStatus.Active)
            throw new InvalidOperationException($"Cannot revalue an asset in {Status} status.");

        if (adjustmentAmount == 0)
            throw new ArgumentOutOfRangeException(nameof(adjustmentAmount), "Revaluation adjustment cannot be zero.");

        var newAcquisitionCost = AcquisitionCost + adjustmentAmount;

        if (newAcquisitionCost <= ResidualValue)
            throw new ArgumentException(
                "Revaluation would leave the acquisition cost at or below the residual value.", nameof(adjustmentAmount));

        AcquisitionCost = newAcquisitionCost;
    }

    /// <summary>Which group company the fixed asset belongs to, or none.</summary>
    public void AssignCompany(Guid? companyId)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        CompanyId = companyId;
    }
}
