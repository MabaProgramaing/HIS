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

    // Status-movement types (spec §9.2, §16, §18, §20-22). A status move is a paired
    // out-of-one-status / into-another-status ledger entry that leaves total on-hand unchanged.
    StatusChangeOut = 8,
    StatusChangeIn = 9,
    ReservationHold = 10,
    ReservationRelease = 11,
    QuarantineIn = 12,
    QuarantineRelease = 13,
    TransferInTransitOut = 14,
    TransferReceiveIn = 15,
    RecallBlockOut = 16,
    RecallReleaseIn = 17,
    DisposalOut = 18,
    ReturnIn = 19,
}
