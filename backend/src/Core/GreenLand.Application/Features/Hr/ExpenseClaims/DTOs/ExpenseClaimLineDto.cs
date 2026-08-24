namespace GreenLand.Application.Features.Hr.ExpenseClaims.DTOs;

public sealed record ExpenseClaimLineDto(Guid Id, Guid ExpenseClaimId, string Category, decimal Amount, string Currency, string? Description);
