namespace GreenLand.Domain.Entities.Hr;

/// <summary>Stored as a string, so member order/numeric value is display-only.</summary>
public enum ContractStatus
{
    Draft,

    /// <summary>Sent to both parties for signature (P1 gap-analysis finding: "no PendingSignature
    /// state" -- signing previously had no real precondition or effect at all). A contract that never
    /// enters this state (the pre-existing, still-supported <see cref="Draft"/> -&gt;
    /// <see cref="Active"/> path every prior test and workflow uses) is unaffected; one that does must
    /// have both <see cref="EmploymentContract.EmployeeSignedAt"/> and
    /// <see cref="EmploymentContract.HrSignedAt"/> recorded before <see cref="EmploymentContract.Activate"/>
    /// will allow it through.</summary>
    PendingSignature,

    Active,
    Suspended,
    Terminated,
    Expired,
    Superseded
}
