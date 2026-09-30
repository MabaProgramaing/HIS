namespace GreenLand.Application.Features.Billing.AssetClasses.DTOs;

public sealed record AssetClassDto(Guid Id, string Code, string Name, Guid AssetCategoryId, string AssetCategoryCode, bool IsActive);
