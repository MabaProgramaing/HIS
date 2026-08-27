using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A warehouse-to-warehouse stock movement. Posts atomically: creating a WarehouseTransfer and its
/// matched TransferOut/TransferIn InventoryTransaction legs all happen inside one DB transaction, so
/// there is no in-transit intermediate state (see WarehouseTransferStatus). The stock-shortage guard
/// that must run before a transfer can be created lives in the command handler, not here, since it
/// needs to read ledger balances across the database.
/// </summary>
public sealed class WarehouseTransfer : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SourceWarehouseId { get; private set; }

    public Guid DestinationWarehouseId { get; private set; }

    public WarehouseTransferStatus Status { get; private set; }

    public string? ReferenceNumber { get; private set; }

    private readonly List<WarehouseTransferLine> _lines = [];

    public IReadOnlyCollection<WarehouseTransferLine> Lines => _lines.AsReadOnly();

    private WarehouseTransfer()
    {
    }

    /// <summary>
    /// numberFactory receives the entity's own (already-unique) Id so the document number can be
    /// derived from it, matching the PurchaseOrder/GoodsReceipt numbering convention.
    /// </summary>
    public static WarehouseTransfer Create(
        Func<Guid, string> numberFactory, Guid sourceWarehouseId, Guid destinationWarehouseId, string? referenceNumber = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (sourceWarehouseId == Guid.Empty)
            throw new ArgumentException("Source warehouse is required.", nameof(sourceWarehouseId));

        if (destinationWarehouseId == Guid.Empty)
            throw new ArgumentException("Destination warehouse is required.", nameof(destinationWarehouseId));

        if (sourceWarehouseId == destinationWarehouseId)
            throw new ArgumentException("Source and destination warehouses must be different.", nameof(destinationWarehouseId));

        var transfer = new WarehouseTransfer
        {
            SourceWarehouseId = sourceWarehouseId,
            DestinationWarehouseId = destinationWarehouseId,
            ReferenceNumber = string.IsNullOrWhiteSpace(referenceNumber) ? null : referenceNumber.Trim(),
            Status = WarehouseTransferStatus.Completed
        };

        var number = numberFactory(transfer.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Warehouse transfer number is required.", nameof(numberFactory));

        transfer.Number = number.Trim();

        return transfer;
    }

    public void AddLine(Guid itemId, decimal quantity) => _lines.Add(WarehouseTransferLine.Create(itemId, quantity));

    /// <summary>Raises <see cref="StockTransferredDomainEvent"/> once lines are set; called by the handler before SaveChanges.</summary>
    public void MarkPosted() =>
        AddDomainEvent(new StockTransferredDomainEvent(Id, Number, SourceWarehouseId, DestinationWarehouseId, _lines.Count));

    /// <summary>
    /// Transitions Completed -&gt; Voided. Voiding never edits or deletes this record or its lines --
    /// the command handler posts the inverse TransferOut/TransferIn ledger pair separately; this
    /// method only flips the header's status so the transfer can no longer be voided a second time.
    /// </summary>
    public void Void()
    {
        if (Status != WarehouseTransferStatus.Completed)
            throw new InvalidOperationException($"Cannot void a warehouse transfer in {Status} status.");

        Status = WarehouseTransferStatus.Voided;
    }
}
