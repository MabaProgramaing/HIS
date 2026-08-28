namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Purchase order lifecycle (spec §6.5 / Appendix A). The original six values keep their stored
/// numbers so existing rows are unaffected; P53 appends the states the spec requires between
/// approval and closure.
/// </summary>
public enum PurchaseOrderStatus
{
    Draft = 1,
    Submitted = 2,
    Approved = 3,
    PartiallyReceived = 4,
    Received = 5,
    Cancelled = 6,

    /// <summary>Waiting on the shared workflow platform's approval decision (spec §6.5).</summary>
    PendingExternalApproval = 7,

    /// <summary>Issued to the supplier and awaiting their confirmation (spec §6.5).</summary>
    Sent = 8,

    /// <summary>The supplier has confirmed quantities and expected delivery dates (spec §6.5).</summary>
    SupplierConfirmed = 9,

    /// <summary>Every line is fully received; the order awaits financial closure (spec §6.5).</summary>
    FullyReceived = 10,

    /// <summary>Closed with no open quantity, or closed with a recorded explanation (spec §34).</summary>
    Closed = 11,
}
