namespace GreenLand.Application.Features.Billing.CustomDimensions.DTOs;

public sealed record CustomDimensionDto(Guid Id, string Code, string Name, bool IsActive);
