namespace GreenLand.Application.Features.Hr.Privileges.DTOs;

public sealed record PrivilegeApprovalDto(
    Guid Id, Guid PrivilegeRequestId, string Stage, Guid ApproverId, string ApproverName, string Decision, string? Comments, DateTimeOffset DecidedAt,
    Guid? CommitteeDecisionId);
