namespace GreenLand.Domain.Entities.Billing;

/// <summary>A cheque's lifecycle (spec §33), shared across both <see cref="ChequeDirection"/>s rather
/// than two parallel state machines: <see cref="Recorded"/> means "posted to the GL" for an Outgoing
/// cheque (writing it is itself the payment event) but "not yet posted" for an Incoming one (it only
/// reaches the GL once <see cref="Deposited"/>) -- see <see cref="Cheque"/>'s own remarks for the
/// full reasoning.</summary>
public enum ChequeStatus
{
    Recorded,
    Deposited,
    Cleared,
    Bounced,
    Cancelled
}
