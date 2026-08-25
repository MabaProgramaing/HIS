namespace GreenLand.Application.Features.Billing.CostCenters.DTOs;

public sealed record CostCenterDto(Guid Id, string Code, string Name, Guid? ParentCostCenterId, bool IsActive);
