namespace GreenLand.Application.Features.Billing.ProfitCenters.DTOs;

public sealed record ProfitCenterDto(Guid Id, string Code, string Name, bool IsActive);
