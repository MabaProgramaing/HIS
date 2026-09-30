namespace GreenLand.Application.Features.Billing.Contracts.DTOs;

public sealed record ContractDto(Guid Id, string Code, string Name, bool IsActive);
