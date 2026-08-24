namespace GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;

public sealed record ExpenseClaimApprovalDto(
    Guid Id, Guid ExpenseClaimId, string Stage, Guid ApproverId, string ApproverName, string Decision, string? Comments, DateTimeOffset DecidedAt);
