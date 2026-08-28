namespace GreenLand.Application.Features.Workflow.Integration.HrPrivilege;

/// <summary>The HR privilege-governance onboarding contract, mirroring <c>HrRequisitionWorkflowCodes</c>: stable codes both sides agree on.</summary>
public static class HrPrivilegeWorkflowCodes
{
    public const string DefinitionCode = "hr-privilege-approval";
    public const string SourceModule = "hr";
    public const string EntityType = "PrivilegeRequest";

    /// <summary>Stage 1 (spec §51 names this role exactly). Not seeded as an AppUser role membership by
    /// default -- an administrator must assign it before the platform can resolve this stage's assignee.</summary>
    public const string CredentialingOfficerRole = "Credentialing Officer";

    /// <summary>Stage 3.</summary>
    public const string MedicalDirectorRole = "Medical Director";

    /// <summary>Stage 4 -- whoever chairs the Credentials Committee decides on its behalf; a real
    /// <see cref="GreenLand.Domain.Entities.Hr.CommitteeDecision"/> (spec §207/§208) can still back the
    /// decision for audit purposes via <c>ApprovePrivilegeRequestStageCommand.CommitteeDecisionId</c>.</summary>
    public const string CredentialsCommitteeChairRole = "Credentials Committee Chair";

    /// <summary>Stage 5 -- the final clinical-privileging authorization before the grant is created.</summary>
    public const string MedicalExecutiveCommitteeChairRole = "Medical Executive Committee Chair";
}
