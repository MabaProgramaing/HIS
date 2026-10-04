namespace GreenLand.Application.Features.Billing.DataScopes.DTOs;

public sealed record BillingDataScopeDto(
    Guid Id,
    Guid UserId,
    Guid? BranchId,
    string? BranchCode,
    string? BranchName,
    Guid? CompanyId,
    string? CompanyCode,
    string? CompanyName);
