namespace GreenLand.Domain.Entities.Inventory;

public enum InventoryTransactionType
{
    OpeningBalance = 1,
    Receipt = 2,
    Issue = 3,
    PositiveAdjustment = 4,
    NegativeAdjustment = 5,
    TransferOut = 6,
    TransferIn = 7,
}
