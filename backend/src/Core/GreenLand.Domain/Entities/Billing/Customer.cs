using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An AR customer account (spec §10). Deliberately new rather than reusing EMR's
/// <c>Patient</c> -- a customer is a billing/financial party, not a clinical one, and not every
/// customer is necessarily a patient (e.g. an insurer billed directly). <see cref="CreditLimit"/> is
/// enforced when posting a <see cref="SalesInvoice"/> (spec §13 Credit Management) -- a value of
/// zero means no limit is enforced (most customers created before this existed default to zero),
/// not "no credit allowed."</summary>
public sealed class Customer : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Email { get; private set; }

    public decimal CreditLimit { get; private set; }

    public int PaymentTermsDays { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>The <see cref="CustomerGroup"/> whose discounts this customer receives; null for none.</summary>
    public Guid? CustomerGroupId { get; private set; }

    private Customer()
    {
    }

    public static Customer Create(string code, string name, string? email, decimal creditLimit, int paymentTermsDays)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Customer code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Customer name is required.", nameof(name));

        if (creditLimit < 0)
            throw new ArgumentOutOfRangeException(nameof(creditLimit), "Credit limit cannot be negative.");

        if (paymentTermsDays < 0)
            throw new ArgumentOutOfRangeException(nameof(paymentTermsDays), "Payment terms cannot be negative.");

        return new Customer
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            CreditLimit = creditLimit,
            PaymentTermsDays = paymentTermsDays
        };
    }

    /// <summary>Moves the customer into a group, or out of any with null. Only affects invoices drafted
    /// afterwards -- a draft already priced under the old group is refused at posting instead (see
    /// <c>InvoicePricingResolver</c>), so what the customer was quoted is never silently changed.</summary>
    public void AssignGroup(Guid? customerGroupId)
    {
        if (customerGroupId == Guid.Empty)
            throw new ArgumentException("Customer group cannot be an empty id.", nameof(customerGroupId));

        CustomerGroupId = customerGroupId;
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
