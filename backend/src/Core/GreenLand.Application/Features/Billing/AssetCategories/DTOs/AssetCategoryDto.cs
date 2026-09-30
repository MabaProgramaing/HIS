namespace GreenLand.Application.Features.Billing.AssetCategories.DTOs;

public sealed record AssetCategoryDto(Guid Id, string Code, string Name, bool IsActive);
