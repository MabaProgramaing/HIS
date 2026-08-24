namespace GreenLand.Domain.Entities.Hr;

/// <summary>Sequential governance chain for a <see cref="PrivilegeRequest"/> (spec §26).</summary>
public enum PrivilegeApprovalStage
{
    CredentialReview = 1,
    DepartmentHeadReview = 2,
    MedicalDirectorReview = 3,
    CredentialsCommittee = 4,
    MedicalExecutiveCommittee = 5
}
