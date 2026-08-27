namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §3. Once Posted, the entry is financially immutable (spec §157) -- any correction is
/// a new reversing entry (spec §158), never an edit of this one.</summary>
public enum JournalEntryStatus
{
    Draft = 1,
    PendingApproval = 2,
    Approved = 3,
    Posted = 4,
    Reversed = 5,
    Cancelled = 6
}
