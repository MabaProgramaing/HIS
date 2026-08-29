using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A physical stock count workflow for one warehouse: Planned -> InProgress -> Completed (or
/// Cancelled from either of the first two states). ExpectedQuantity on each line is a snapshot of
/// the ledger balance taken when the count is created (and optionally refreshed on Start); the
/// actual variance-to-adjustment posting on Complete lives in the command handler, not here, since
/// it needs to write ledger transactions across the database (same split as WarehouseTransfer's
/// shortage guard).
/// </summary>
public sealed class CycleCount : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid WarehouseId { get; private set; }

    public DateOnly ScheduledDate { get; private set; }

    public CycleCountStatus Status { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>What kind of count this is (spec §23.1). Governs scope, not behaviour.</summary>
    public StockCountType CountType { get; private set; } = StockCountType.CycleCount;

    /// <summary>
    /// When true the expected quantity is withheld from whoever is counting (spec §23.2, "support
    /// blind count where system quantity is hidden from counter"). The point is that a counter who
    /// can see the expected figure tends to find it -- a blind count is the only kind that
    /// independently tests the ledger.
    ///
    /// The baseline is still snapshotted and still used to compute the variance; it is simply not
    /// shown until the count is complete.
    /// </summary>
    public bool IsBlind { get; private set; }

    private readonly List<CycleCountLine> _lines = [];

    public IReadOnlyCollection<CycleCountLine> Lines => _lines.AsReadOnly();

    private CycleCount()
    {
    }

    /// <summary>
    /// numberFactory receives the entity's own (already-unique) Id so the document number can be
    /// derived from it, matching the WarehouseTransfer/PurchaseOrder numbering convention.
    /// </summary>
    public static CycleCount Create(
        Func<Guid, string> numberFactory, Guid warehouseId, DateOnly scheduledDate, string? notes = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var cycleCount = new CycleCount
        {
            WarehouseId = warehouseId,
            ScheduledDate = scheduledDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = CycleCountStatus.Planned
        };

        var number = numberFactory(cycleCount.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Cycle count number is required.", nameof(numberFactory));

        cycleCount.Number = number.Trim();

        return cycleCount;
    }

    public void AddLine(
        Guid itemId,
        decimal expectedQuantity,
        Guid? locationId = null,
        Guid? stockLotId = null,
        Guid? stockSerialId = null,
        StockStatus stockStatus = StockStatus.Available) =>
        _lines.Add(CycleCountLine.Create(itemId, expectedQuantity, locationId, stockLotId, stockSerialId, stockStatus));

    /// <summary>Sets the count type and whether it is blind. Only meaningful before counting starts.</summary>
    public void Configure(StockCountType countType, bool isBlind)
    {
        if (Status != CycleCountStatus.Planned)
            throw new InvalidOperationException("A count that has started cannot be reconfigured.");

        CountType = countType;
        IsBlind = isBlind;
    }

    /// <summary>
    /// Records a second count of a line (spec §23.2). Allowed only while the count is in progress:
    /// once it is complete the variances have been read and acted on.
    /// </summary>
    public void Recount(Guid lineId, decimal countedQuantity, string reason)
    {
        if (Status != CycleCountStatus.InProgress)
            throw new InvalidOperationException("Only a count in progress can be recounted.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new InvalidOperationException("That line does not belong to this count.");

        line.Recount(countedQuantity, reason);
    }

    public void Start(bool resnapshotExpectedQuantities, Func<Guid, decimal>? expectedQuantityLookup = null)
    {
        if (Status != CycleCountStatus.Planned)
            throw new InvalidOperationException("Only a planned cycle count can be started.");

        if (resnapshotExpectedQuantities)
        {
            ArgumentNullException.ThrowIfNull(expectedQuantityLookup);

            foreach (var line in _lines)
                line.ResetExpectedQuantity(expectedQuantityLookup(line.ItemId));
        }

        Status = CycleCountStatus.InProgress;
    }

    public void RecordCount(Guid lineId, decimal countedQuantity)
    {
        if (Status != CycleCountStatus.InProgress)
            throw new InvalidOperationException("Counts can only be recorded while the cycle count is in progress.");

        var line = _lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new ArgumentException("The specified line does not belong to this cycle count.", nameof(lineId));

        line.RecordCount(countedQuantity);
    }

    public void Complete()
    {
        if (Status != CycleCountStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress cycle count can be completed.");

        if (_lines.Any(l => !l.CountedQuantity.HasValue))
            throw new InvalidOperationException("Every line must be counted before the cycle count can be completed.");

        Status = CycleCountStatus.Completed;
        AddDomainEvent(new CycleCountCompletedDomainEvent(
            Id, Number, WarehouseId, _lines.Count, _lines.Count(l => l.Variance is not null and not 0m)));
    }

    public void Cancel()
    {
        if (Status is not (CycleCountStatus.Planned or CycleCountStatus.InProgress))
            throw new InvalidOperationException("Only a planned or in-progress cycle count can be cancelled.");

        Status = CycleCountStatus.Cancelled;
    }
}
