namespace GreenLand.Application.Features.Inventory.Suppliers.DTOs;

public sealed record SupplierDto(Guid Id, string Code, string Name, string? ArabicName, string? ContactEmail, string? ContactPhone, bool IsActive);
