namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Where an order sits in the pharmacy's fulfillment pipeline (spec §13, §24). Deliberately separate
/// from the pharmacist's clinical decision, which lives on <see cref="PharmacyVerification"/>: an
/// order can be clinically verified and still be waiting for stock, and conflating the two would
/// make "verified" mean two different things.
/// </summary>
public enum PharmacyOrderStatus
{
    Received = 1,
    UnderReview = 2,
    WaitingForClarification = 3,
    ReadyForPreparation = 4,
    Prepared = 5,
    ReadyForPickup = 6,
    PartiallyDispensed = 7,
    Dispensed = 8,
    Rejected = 9,
    OnHold = 10,
    Cancelled = 11,
}
