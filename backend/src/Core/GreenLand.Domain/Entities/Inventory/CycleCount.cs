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

    public void AddLine(Guid itemId, decimal expectedQuantity) => _lines.Add(CycleCountLine.Create(itemId, expectedQuantity));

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
