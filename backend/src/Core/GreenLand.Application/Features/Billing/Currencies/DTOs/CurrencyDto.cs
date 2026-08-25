namespace GreenLand.Application.Features.Billing.Currencies.DTOs;

public sealed record CurrencyDto(
    Guid Id, string Code, string Name, string Symbol, int DecimalPlaces, bool IsBaseCurrency, bool IsActive);
