namespace GreenLand.Domain.Entities.Hr;

public enum CompensationRequestStatus
{
    Draft,
    Pending,
    Approved,
    Rejected,
    Cancelled,

    /// <summary>A workflow step decided <see cref="WorkflowStepDecisionType.ReturnedForModification"/> --
    /// the request goes back to the requester, who can <see cref="CompensationChangeRequest.Revise"/> and
    /// resubmit it (a fresh <see cref="WorkflowInstance"/> starts on resubmission).</summary>
    ReturnedForModification
}
