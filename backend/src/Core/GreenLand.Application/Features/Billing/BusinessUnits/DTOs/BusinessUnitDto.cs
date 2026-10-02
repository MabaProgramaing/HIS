namespace GreenLand.Application.Features.Billing.BusinessUnits.DTOs;

public sealed record BusinessUnitDto(Guid Id, string Code, string Name, bool IsActive);
