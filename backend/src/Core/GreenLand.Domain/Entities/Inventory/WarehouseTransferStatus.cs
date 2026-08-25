namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// This phase posts transfers atomically -- both the TransferOut and TransferIn ledger legs commit
/// in the same transaction as the WarehouseTransfer record itself, so a transfer is always created
/// already Completed. There is no in-transit intermediate state and no reversal/cancel workflow yet;
/// the enum exists so the schema doesn't need a breaking change when that's added later.
/// </summary>
public enum WarehouseTransferStatus
{
    Completed = 1
}
