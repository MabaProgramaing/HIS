namespace GreenLand.Application.Features.Hr.CompensationManagement.DTOs;

public sealed record CompensationChangeRequestApprovalDto(
    Guid Id, Guid CompensationChangeRequestId, string Stage, Guid ApproverId, string ApproverName, string Decision, string? Comments, DateTimeOffset DecidedAt);
