namespace GreenLand.Application.Features.Inventory.ItemCategories.DTOs;

public sealed record ItemCategoryDto(Guid Id, string Code, string Name, string? ArabicName, bool IsActive);
