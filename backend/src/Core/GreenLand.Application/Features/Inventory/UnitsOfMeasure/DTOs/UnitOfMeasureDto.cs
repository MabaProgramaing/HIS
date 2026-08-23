namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.DTOs;

public sealed record UnitOfMeasureDto(Guid Id, string Code, string Name, string? ArabicName, bool IsActive);
