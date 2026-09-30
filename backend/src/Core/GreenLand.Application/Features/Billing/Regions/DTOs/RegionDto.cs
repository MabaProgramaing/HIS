namespace GreenLand.Application.Features.Billing.Regions.DTOs;

public sealed record RegionDto(Guid Id, string Code, string Name, bool IsActive);
