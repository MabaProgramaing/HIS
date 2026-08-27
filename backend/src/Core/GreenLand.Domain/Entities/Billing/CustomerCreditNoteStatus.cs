namespace GreenLand.Domain.Entities.Billing;

/// <summary>Mirrors <see cref="CustomerPaymentStatus"/> -- a credit note posts immediately, so
/// there is no Draft/PendingApproval, only whether it still stands (Posted) or was undone
/// (Cancelled).</summary>
public enum CustomerCreditNoteStatus
{
    Posted = 1,
    Cancelled = 2
}
