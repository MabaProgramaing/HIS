using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

public enum FloorStockReplenishmentStatus
{
    /// <summary>Proposed and sent as an Inventory transfer; the ward has not confirmed receipt.</summary>
    Dispatched = 1,

    /// <summary>The ward confirmed what arrived — with a witness where the contents demanded one.</summary>
    Received = 2,

    /// <summary>Abandoned before the ward took it.</summary>
    Cancelled = 3,
}

/// <summary>
/// One top-up of a ward's floor stock (spec §38): what was proposed, the Inventory transfer that
/// carried it, and who signed for it at the ward door.
///
/// The stock itself never lives here — the transfer is the movement and Inventory owns it. This is
/// the pharmacy's record of the decision and the custody handover, which is what a controlled-drug
/// audit asks for and what a bare transfer cannot answer: who counted it in, and who watched.
/// </summary>
public sealed class FloorStockReplenishment : AuditableEntity
{
    public Guid FloorStockListId { get; private set; }

    public Guid WardId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    /// <summary>The Inventory transfer this run created; the movement of record.</summary>
    public Guid StockTransferId { get; private set; }

    public string StockTransferNumber { get; private set; } = null!;

    public FloorStockReplenishmentMethod Method { get; private set; }

    public FloorStockReplenishmentStatus Status { get; private set; } = FloorStockReplenishmentStatus.Dispatched;

    /// <summary>True when any line on this run is controlled or high-alert, so receipt needs a witness.</summary>
    public bool RequiresWitness { get; private set; }

    public Guid RequestedByUserId { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public Guid? ReceivedByUserId { get; private set; }

    /// <summary>Deliberately not the person who received it (spec §47): a self-witnessed count is not a count.</summary>
    public Guid? WitnessUserId { get; private set; }

    public DateTimeOffset? ReceivedAt { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<FloorStockReplenishmentLine> _lines = [];

    public IReadOnlyCollection<FloorStockReplenishmentLine> Lines => _lines.AsReadOnly();

    public decimal TotalRequestedQuantity => _lines.Sum(l => l.RequestedQuantity);

    private FloorStockReplenishment()
    {
    }

    public static FloorStockReplenishment Create(
        Guid floorStockListId,
        Guid wardId,
        Guid pharmacyLocationId,
        Guid stockTransferId,
        string stockTransferNumber,
        FloorStockReplenishmentMethod method,
        Guid requestedByUserId,
        DateTimeOffset requestedAt,
        string? notes = null)
    {
        if (floorStockListId == Guid.Empty)
            throw new ArgumentException("A floor-stock list is required.", nameof(floorStockListId));

        if (stockTransferId == Guid.Empty)
            throw new ArgumentException("A stock transfer is required.", nameof(stockTransferId));

        if (string.IsNullOrWhiteSpace(stockTransferNumber))
            throw new ArgumentException("The transfer number is required.", nameof(stockTransferNumber));

        if (requestedByUserId == Guid.Empty)
            throw new ArgumentException("A requesting user is required.", nameof(requestedByUserId));

        return new FloorStockReplenishment
        {
            FloorStockListId = floorStockListId,
            WardId = wardId,
            PharmacyLocationId = pharmacyLocationId,
            StockTransferId = stockTransferId,
            StockTransferNumber = stockTransferNumber.Trim(),
            Method = method,
            RequestedByUserId = requestedByUserId,
            RequestedAt = requestedAt,
            Status = FloorStockReplenishmentStatus.Dispatched,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public FloorStockReplenishmentLine AddLine(
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal onHandQuantity,
        decimal parQuantity,
        decimal maxQuantity,
        decimal consumedQuantity,
        decimal requestedQuantity,
        Guid? stockLotId,
        string? lotNumber,
        DateOnly? expiryDate,
        bool requiresWitness)
    {
        var line = FloorStockReplenishmentLine.Create(
            medicationProductId, inventoryItemId, onHandQuantity, parQuantity, maxQuantity,
            consumedQuantity, requestedQuantity, stockLotId, lotNumber, expiryDate, requiresWitness);

        _lines.Add(line);

        if (requiresWitness)
            RequiresWitness = true;

        return line;
    }

    /// <summary>
    /// The ward signs for what arrived. A run carrying controlled or high-alert contents needs a
    /// witness who is not the receiver — the rule the controlled register is built on (spec §47).
    /// </summary>
    public void ConfirmReceipt(Guid receivedByUserId, Guid? witnessUserId, DateTimeOffset receivedAt, string? notes = null)
    {
        if (Status is not FloorStockReplenishmentStatus.Dispatched)
            throw new InvalidOperationException($"A replenishment in {Status} status cannot be received.");

        if (receivedByUserId == Guid.Empty)
            throw new ArgumentException("A receiving user is required.", nameof(receivedByUserId));

        if (RequiresWitness && witnessUserId is null)
            throw new InvalidOperationException("This delivery carries controlled or high-alert stock and needs a witness.");

        if (witnessUserId == receivedByUserId)
            throw new InvalidOperationException("The witness cannot be the person receiving the stock.");

        ReceivedByUserId = receivedByUserId;
        WitnessUserId = witnessUserId;
        ReceivedAt = receivedAt;
        Status = FloorStockReplenishmentStatus.Received;

        if (!string.IsNullOrWhiteSpace(notes))
            Notes = notes.Trim();
    }

    public void Cancel()
    {
        if (Status is not FloorStockReplenishmentStatus.Dispatched)
            throw new InvalidOperationException($"A replenishment in {Status} status cannot be cancelled.");

        Status = FloorStockReplenishmentStatus.Cancelled;
    }
}

/// <summary>One product on a top-up, with the figures it was proposed from and the lot that carried it.</summary>
public sealed class FloorStockReplenishmentLine : AuditableEntity
{
    public Guid FloorStockReplenishmentId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid InventoryItemId { get; private set; }

    /// <summary>What the ward held when the run was made — the variance against par, kept as evidence.</summary>
    public decimal OnHandQuantity { get; private set; }

    public decimal ParQuantity { get; private set; }

    public decimal MaxQuantity { get; private set; }

    /// <summary>What the ward used over the look-back window; zero for a par-level run.</summary>
    public decimal ConsumedQuantity { get; private set; }

    public decimal RequestedQuantity { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public bool RequiresWitness { get; private set; }

    private FloorStockReplenishmentLine()
    {
    }

    internal static FloorStockReplenishmentLine Create(
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal onHandQuantity,
        decimal parQuantity,
        decimal maxQuantity,
        decimal consumedQuantity,
        decimal requestedQuantity,
        Guid? stockLotId,
        string? lotNumber,
        DateOnly? expiryDate,
        bool requiresWitness)
    {
        if (requestedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(requestedQuantity), "A replenishment line must ask for something.");

        return new FloorStockReplenishmentLine
        {
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            OnHandQuantity = onHandQuantity,
            ParQuantity = parQuantity,
            MaxQuantity = maxQuantity,
            ConsumedQuantity = consumedQuantity,
            RequestedQuantity = requestedQuantity,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            RequiresWitness = requiresWitness,
        };
    }
}
