namespace GreenLand.Application.Features.Billing.Customers.DTOs;

/// <param name="CurrencyCode">The currency the customer is invoiced in by default; null means the base currency.</param>
/// <param name="PatientId">The EMR patient whose own account this is; null for any other customer.</param>
public sealed record CustomerDto(
    Guid Id, string Code, string Name, string? Email, decimal CreditLimit, int PaymentTermsDays, bool IsActive, Guid? CustomerGroupId, string? CurrencyCode, Guid? PatientId = null);
