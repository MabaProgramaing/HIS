namespace GreenLand.Application.Features.Inventory.ItemTags.DTOs;

public sealed record ItemTagDto(Guid Id, string Name, string? ArabicName, bool IsActive);
