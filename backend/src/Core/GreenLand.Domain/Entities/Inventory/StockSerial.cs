using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public enum StockSerialStatus
{
    Available = 1,
    Reserved = 2,
    Issued = 3,
    Consumed = 4,
    Quarantine = 5,
    Returned = 6,
    Disposed = 7,
    RecallHold = 8,
}

/// <summary>
/// A serial-controlled unit of an item (spec §35 StockSerial) — implants, high-value devices,
/// recalled units. Tracks its current status and location through the ledger. Unique per item.
/// </summary>
public sealed class StockSerial : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public string SerialNumber { get; private set; } = null!;

    public Guid? StockLotId { get; private set; }

    public StockSerialStatus Status { get; private set; }

    public Guid? CurrentWarehouseId { get; private set; }

    public Guid? CurrentLocationId { get; private set; }

    private StockSerial()
    {
    }

    public static StockSerial Create(
        Guid itemId,
        string serialNumber,
        Guid? stockLotId = null,
        Guid? currentWarehouseId = null,
        Guid? currentLocationId = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (string.IsNullOrWhiteSpace(serialNumber))
            throw new ArgumentException("Serial number is required.", nameof(serialNumber));

        return new StockSerial
        {
            ItemId = itemId,
            SerialNumber = serialNumber.Trim(),
            StockLotId = stockLotId,
            Status = StockSerialStatus.Available,
            CurrentWarehouseId = currentWarehouseId,
            CurrentLocationId = currentLocationId,
        };
    }

    public void MoveTo(StockSerialStatus status, Guid? warehouseId, Guid? locationId)
    {
        Status = status;
        CurrentWarehouseId = warehouseId;
        CurrentLocationId = locationId;
    }
}
