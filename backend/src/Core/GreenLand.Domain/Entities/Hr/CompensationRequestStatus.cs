namespace GreenLand.Domain.Entities.Hr;

public enum CompensationRequestStatus
{
    Draft,
    Pending,
    Approved,
    Rejected,
    Cancelled,

    /// <summary>The workflow platform's decider chose "Returned" -- the request goes back to the requester,
    /// who can <see cref="CompensationChangeRequest.Revise"/> and resubmit it (a fresh platform workflow
    /// instance starts on resubmission).</summary>
    ReturnedForModification
}
