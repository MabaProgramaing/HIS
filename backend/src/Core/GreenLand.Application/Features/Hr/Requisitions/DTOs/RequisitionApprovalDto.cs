namespace GreenLand.Application.Features.Hr.Requisitions.DTOs;

public sealed record RequisitionApprovalDto(
    Guid Id,
    Guid RequisitionId,
    string Stage,
    Guid ApproverId,
    string ApproverName,
    string Decision,
    string? Comments,
    DateTimeOffset DecidedAt);
