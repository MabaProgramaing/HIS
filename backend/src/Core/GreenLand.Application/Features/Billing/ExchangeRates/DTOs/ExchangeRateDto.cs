using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.ExchangeRates.DTOs;

public sealed record ExchangeRateDto(
    Guid Id, string CurrencyCode, decimal Rate, DateOnly EffectiveDate, ExchangeRateSource Source, ExchangeRateType RateType = ExchangeRateType.Average);
