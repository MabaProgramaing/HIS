using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.ApprovePrivilegeRequestStage;

/// <summary>
/// <paramref name="CommitteeDecisionId"/> is optional -- when the request's current stage is
/// <see cref="GreenLand.Domain.Entities.Hr.PrivilegeApprovalStage.CredentialsCommittee"/> or
/// <see cref="GreenLand.Domain.Entities.Hr.PrivilegeApprovalStage.MedicalExecutiveCommittee"/>, the caller
/// may back this approval with a real recorded <see cref="GreenLand.Domain.Entities.Hr.CommitteeDecision"/>
/// (spec §207/§208) instead of a bare single-approver decision. Left null, the stage still advances exactly
/// as before -- deployments not yet using real committee tracking keep working unchanged.
/// </summary>
public sealed record ApprovePrivilegeRequestStageCommand(Guid PrivilegeRequestId, Guid ApproverId, string? Comments, Guid? CommitteeDecisionId = null)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:privileges:write";
}
