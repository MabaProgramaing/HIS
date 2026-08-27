namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Item classification (spec §7.1). Drives clinical/non-clinical handling and reporting.</summary>
public enum ItemType
{
    Consumable = 1,
    Drug = 2,
    Reagent = 3,
    Implant = 4,
    DeviceAsset = 5,
    SparePart = 6,
    OfficeSupply = 7,
    Other = 8,
}
