using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// How charges without a service price are priced and taxed: medication dispensed by the pharmacy is priced
/// from <see cref="DefaultPriceListId"/> and its invoice lines carry <see cref="DefaultTaxCodeId"/>. One row.
/// </summary>
public sealed class PatientChargePolicy : AuditableEntity
{
    public Guid? DefaultPriceListId { get; private set; }

    /// <summary>The tax code on every dispensed-medication invoice line; null bills them untaxed.</summary>
    public Guid? DefaultTaxCodeId { get; private set; }

    private PatientChargePolicy()
    {
    }

    public static PatientChargePolicy Create(Guid? defaultPriceListId, Guid? defaultTaxCodeId = null)
    {
        var policy = new PatientChargePolicy();
        policy.Configure(defaultPriceListId, defaultTaxCodeId);
        return policy;
    }

    public void Configure(Guid? defaultPriceListId, Guid? defaultTaxCodeId = null)
    {
        if (defaultPriceListId == Guid.Empty)
            throw new ArgumentException("Price list cannot be an empty id.", nameof(defaultPriceListId));

        if (defaultTaxCodeId == Guid.Empty)
            throw new ArgumentException("Tax code cannot be an empty id.", nameof(defaultTaxCodeId));

        DefaultPriceListId = defaultPriceListId;
        DefaultTaxCodeId = defaultTaxCodeId;
    }
}
