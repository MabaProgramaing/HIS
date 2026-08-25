namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §79. A recorded payment posts immediately (see <see cref="CustomerPayment"/>), so
/// there is no Draft/PendingApproval here the way <see cref="JournalEntryStatus"/> has -- only
/// whether it still stands (Posted) or was undone (Cancelled). Overpaid/Refunded/Partially Refunded
/// are not built (spec §81 Refund Engine is a separate deliverable).</summary>
public enum CustomerPaymentStatus
{
    Posted = 1,
    Cancelled = 2
}
