using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An AP supplier account (spec §14). Deliberately new rather than reusing Inventory's
/// <c>Supplier</c> -- that entity is a lightweight procurement contact (code, name, contact info)
/// with no payment terms, no AP balance, and no reason to be referenced from the Billing domain
/// (no module in this codebase already references another module's domain entities, matching the
/// precedent set by <see cref="CostCenter"/> not reusing HR's). A Billing supplier is a financial
/// party the ledger owes money to, the AP mirror of <see cref="Customer"/>.</summary>
public sealed class Supplier : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Email { get; private set; }

    public int PaymentTermsDays { get; private set; }

    public bool IsActive { get; private set; } = true;

    private Supplier()
    {
    }

    public static Supplier Create(string code, string name, string? email, int paymentTermsDays)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Supplier code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Supplier name is required.", nameof(name));

        if (paymentTermsDays < 0)
            throw new ArgumentOutOfRangeException(nameof(paymentTermsDays), "Payment terms cannot be negative.");

        return new Supplier
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            PaymentTermsDays = paymentTermsDays
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
