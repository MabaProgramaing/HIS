using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A classification of customers -- e.g. Wholesale, Retail, Corporate -- that a discount can be
/// granted to as a whole (spec §42 Customer Group Discount) instead of customer by customer. A customer
/// belongs to at most one group (<see cref="Customer.CustomerGroupId"/>).</summary>
public sealed class CustomerGroup : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public bool IsActive { get; private set; } = true;

    private CustomerGroup()
    {
    }

    public static CustomerGroup Create(string code, string nameEn, string? nameAr)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Customer group code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Customer group English name is required.", nameof(nameEn));

        return new CustomerGroup
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim(),
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
