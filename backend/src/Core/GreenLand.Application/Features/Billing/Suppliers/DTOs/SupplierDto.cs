namespace GreenLand.Application.Features.Billing.Suppliers.DTOs;

public sealed record SupplierDto(Guid Id, string Code, string Name, string? Email, int PaymentTermsDays, bool IsActive);
