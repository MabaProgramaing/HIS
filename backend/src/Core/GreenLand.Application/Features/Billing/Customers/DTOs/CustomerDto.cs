namespace GreenLand.Application.Features.Billing.Customers.DTOs;

public sealed record CustomerDto(Guid Id, string Code, string Name, string? Email, decimal CreditLimit, int PaymentTermsDays, bool IsActive, Guid? CustomerGroupId);
