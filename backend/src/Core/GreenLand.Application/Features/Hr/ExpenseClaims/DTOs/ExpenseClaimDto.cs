namespace GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;

public sealed record ExpenseClaimDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string ClaimNumber,
    string Currency,
    Guid? CostCenterId,
    string? CostCenterName,
    decimal TotalAmount,
    string Status,
    string? CurrentStage,
    string ReimbursementStatus,
    DateTimeOffset? ReimbursedAt,
    string? RejectionReason,
    string? CancellationReason,
    DateTimeOffset CreatedAt);
