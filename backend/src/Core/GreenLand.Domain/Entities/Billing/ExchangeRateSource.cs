namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §45. Where a rate came from -- kept even though only Manual is settable today
/// (no bank/API feed integration exists), so a future integration doesn't need a schema change.</summary>
public enum ExchangeRateSource
{
    Manual = 1,
    Api = 2
}
