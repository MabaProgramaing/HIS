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
/// </summary>
public sealed class FixedAsset : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? SerialNumber { get; private set; }

    public Guid? CostCenterId { get; private set; }

    public Guid AssetAccountId { get; private set; }

    public Guid AccumulatedDepreciationAccountId { get; private set; }

    public Guid DepreciationExpenseAccountId { get; private set; }

    public DateOnly AcquisitionDate { get; private set; }

    public decimal AcquisitionCost { get; private set; }

    public decimal ResidualValue { get; private set; }

    public int UsefulLifeMonths { get; private set; }

    public DepreciationMethod DepreciationMethod { get; private set; }

    public DateOnly DepreciationStartDate { get; private set; }

    public FixedAssetStatus Status { get; private set; }

    /// <summary>Straight-line only this slice -- see <see cref="DepreciationMethod"/>'s own remarks.</summary>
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
        string? serialNumber = null)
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
            DepreciationMethod = DepreciationMethod.StraightLine,
            DepreciationStartDate = depreciationStartDate,
            Status = FixedAssetStatus.Active
        };
    }

    public void MarkDisposed()
    {
        if (Status != FixedAssetStatus.Active)
            throw new InvalidOperationException($"Cannot dispose an asset in {Status} status.");

        Status = FixedAssetStatus.Disposed;
    }

    public void TransferToCostCenter(Guid? costCenterId) => CostCenterId = costCenterId;
}
