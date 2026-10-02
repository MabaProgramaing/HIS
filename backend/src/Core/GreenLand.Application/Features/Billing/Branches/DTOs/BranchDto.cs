namespace GreenLand.Application.Features.Billing.Branches.DTOs;

public sealed record BranchDto(Guid Id, string Code, string Name, bool IsActive);
