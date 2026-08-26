namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// This phase posts transfers atomically -- both the TransferOut and TransferIn ledger legs commit
/// in the same transaction as the WarehouseTransfer record itself, so a transfer is always created
/// already Completed. There is no in-transit intermediate state; Voided (added later, non-breaking)
/// is the one correction path -- it posts the inverse ledger pair rather than mutating or deleting
/// the original transfer. There is still no receive/reject multi-step workflow.
/// </summary>
public enum WarehouseTransferStatus
{
    Completed = 1,
    Voided = 2,
}
