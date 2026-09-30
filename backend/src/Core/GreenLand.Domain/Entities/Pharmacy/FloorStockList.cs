using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>How a ward's floor stock is topped up (spec §38).</summary>
public enum FloorStockReplenishmentMethod
{
    /// <summary>Bring every line back to its par level. What a ward with steady use wants.</summary>
    ParLevel = 1,

    /// <summary>
    /// Replace what the ward actually used over the look-back window. Suits a ward whose use swings:
    /// a par top-up after a quiet fortnight ships stock that then expires on the trolley.
    /// </summary>
    ConsumptionBased = 2,
}

/// <summary>
/// The medications a ward is approved to hold on the floor, and how much of each (spec §38).
///
/// Floor stock is the one place a hospital is most tempted to keep a hidden quantity: a cupboard the
/// ledger does not know about. This model refuses that. The list names the Inventory location the
/// ward's stock physically sits in, so every top-up is a real <c>StockTransfer</c> between two places
/// Inventory already knows, and the ward's on-hand is read from stock balances rather than a number
/// the pharmacy keeps for itself.
/// </summary>
public sealed class FloorStockList : AuditableEntity
{
    public Guid WardId { get; private set; }

    /// <summary>The pharmacy that serves this ward; its warehouse is the source of every top-up.</summary>
    public Guid PharmacyLocationId { get; private set; }

    /// <summary>The Inventory warehouse the ward's floor stock belongs to.</summary>
    public Guid DestinationWarehouseId { get; private set; }

    /// <summary>The bin/room inside that warehouse, when the ward's stock is narrowed to one.</summary>
    public Guid? DestinationLocationId { get; private set; }

    /// <summary>Who answers for the contents on the ward side (spec §38); the counterpart of the pharmacist on the pharmacy side.</summary>
    public Guid? ResponsibleNurseManagerUserId { get; private set; }

    public FloorStockReplenishmentMethod Method { get; private set; }

    /// <summary>Days of ward issues a consumption-based run looks back over.</summary>
    public int ConsumptionWindowDays { get; private set; }

    public bool IsActive { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<FloorStockListLine> _lines = [];

    public IReadOnlyCollection<FloorStockListLine> Lines => _lines.AsReadOnly();

    /// <summary>True when any approved line needs a second pair of eyes at the ward door.</summary>
    public bool RequiresWitnessOnReceipt => _lines.Any(l => l.IsActive && l.RequiresWitness);

    public const int DefaultConsumptionWindowDays = 14;

    private FloorStockList()
    {
    }

    public static FloorStockList Create(
        Guid wardId,
        Guid pharmacyLocationId,
        Guid destinationWarehouseId,
        Guid? destinationLocationId = null,
        Guid? responsibleNurseManagerUserId = null,
        FloorStockReplenishmentMethod method = FloorStockReplenishmentMethod.ParLevel,
        int consumptionWindowDays = DefaultConsumptionWindowDays,
        string? notes = null)
    {
        if (wardId == Guid.Empty)
            throw new ArgumentException("A ward is required.", nameof(wardId));

        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A serving pharmacy is required.", nameof(pharmacyLocationId));

        if (destinationWarehouseId == Guid.Empty)
            throw new ArgumentException("A destination warehouse is required.", nameof(destinationWarehouseId));

        var list = new FloorStockList
        {
            WardId = wardId,
            PharmacyLocationId = pharmacyLocationId,
            DestinationWarehouseId = destinationWarehouseId,
            DestinationLocationId = destinationLocationId,
            IsActive = true,
        };

        list.Update(responsibleNurseManagerUserId, method, consumptionWindowDays, notes);

        return list;
    }

    public void Update(
        Guid? responsibleNurseManagerUserId,
        FloorStockReplenishmentMethod method,
        int consumptionWindowDays,
        string? notes)
    {
        if (!Enum.IsDefined(method))
            throw new ArgumentException("Unknown replenishment method.", nameof(method));

        if (consumptionWindowDays is < 1 or > 90)
            throw new ArgumentOutOfRangeException(nameof(consumptionWindowDays), "The look-back window is between 1 and 90 days.");

        ResponsibleNurseManagerUserId = responsibleNurseManagerUserId;
        Method = method;
        ConsumptionWindowDays = consumptionWindowDays;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    /// <summary>Re-points the list at a different serving pharmacy or destination, e.g. when a ward moves.</summary>
    public void SetDestination(Guid pharmacyLocationId, Guid destinationWarehouseId, Guid? destinationLocationId)
    {
        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A serving pharmacy is required.", nameof(pharmacyLocationId));

        if (destinationWarehouseId == Guid.Empty)
            throw new ArgumentException("A destination warehouse is required.", nameof(destinationWarehouseId));

        PharmacyLocationId = pharmacyLocationId;
        DestinationWarehouseId = destinationWarehouseId;
        DestinationLocationId = destinationLocationId;
    }

    public FloorStockListLine AddLine(
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal parQuantity,
        decimal maxQuantity,
        bool requiresWitness)
    {
        if (_lines.Any(l => l.MedicationProductId == medicationProductId && l.IsActive))
            throw new InvalidOperationException("That product is already on this floor-stock list.");

        var line = FloorStockListLine.Create(medicationProductId, inventoryItemId, parQuantity, maxQuantity, requiresWitness);
        _lines.Add(line);

        return line;
    }

    public void RemoveLine(Guid lineId)
    {
        var line = _lines.FirstOrDefault(l => l.Id == lineId)
                   ?? throw new InvalidOperationException("That line is not on this floor-stock list.");

        line.Deactivate();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

/// <summary>One approved product on a ward's floor-stock list, with the levels it is kept between (spec §38).</summary>
public sealed class FloorStockListLine : AuditableEntity
{
    public Guid FloorStockListId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    /// <summary>The Inventory item the quantities are in; denormalised so a replenishment run does not re-read the catalogue.</summary>
    public Guid InventoryItemId { get; private set; }

    /// <summary>The level the ward should be kept at.</summary>
    public decimal ParQuantity { get; private set; }

    /// <summary>The most the ward may hold. A top-up never pushes past it, however far below par the ward has fallen.</summary>
    public decimal MaxQuantity { get; private set; }

    /// <summary>
    /// Controlled or high-alert contents need a second person at the ward door (spec §38, §47).
    /// Stored rather than derived at read time: what the list was approved with is the rule that
    /// applies, and a later catalogue edit must not quietly relax a signed-off list.
    /// </summary>
    public bool RequiresWitness { get; private set; }

    public bool IsActive { get; private set; }

    private FloorStockListLine()
    {
    }

    internal static FloorStockListLine Create(
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal parQuantity,
        decimal maxQuantity,
        bool requiresWitness)
    {
        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("A product is required.", nameof(medicationProductId));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("An inventory item is required.", nameof(inventoryItemId));

        Validate(parQuantity, maxQuantity);

        return new FloorStockListLine
        {
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            ParQuantity = parQuantity,
            MaxQuantity = maxQuantity,
            RequiresWitness = requiresWitness,
            IsActive = true,
        };
    }

    public void UpdateLevels(decimal parQuantity, decimal maxQuantity, bool requiresWitness)
    {
        Validate(parQuantity, maxQuantity);

        ParQuantity = parQuantity;
        MaxQuantity = maxQuantity;
        RequiresWitness = requiresWitness;
    }

    internal void Deactivate() => IsActive = false;

    /// <summary>
    /// What a par-level run asks for: back to par, but never above the ward's ceiling. Returns zero
    /// when the ward is at or above par.
    /// </summary>
    public decimal ParTopUp(decimal onHand)
    {
        var target = Math.Min(ParQuantity, MaxQuantity);

        return Math.Max(0m, target - onHand);
    }

    /// <summary>
    /// What a consumption-based run asks for: what the ward used, capped so the trolley never goes
    /// over its ceiling. A ward that used nothing gets nothing, even if it is below par.
    /// </summary>
    public decimal ConsumptionTopUp(decimal onHand, decimal consumed)
    {
        if (consumed <= 0)
            return 0m;

        var headroom = Math.Max(0m, MaxQuantity - onHand);

        return Math.Min(consumed, headroom);
    }

    private static void Validate(decimal parQuantity, decimal maxQuantity)
    {
        if (parQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(parQuantity), "Par must be positive.");

        if (maxQuantity < parQuantity)
            throw new ArgumentOutOfRangeException(nameof(maxQuantity), "The maximum cannot be below par.");
    }
}
