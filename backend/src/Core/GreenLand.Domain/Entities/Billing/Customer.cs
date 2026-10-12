using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>An AR customer account (spec §10). Deliberately new rather than reusing EMR's
/// <c>Patient</c> -- a customer is a billing/financial party, not a clinical one, and not every
/// customer is necessarily a patient (e.g. an insurer billed directly). <see cref="CreditLimit"/> is
/// enforced on sales orders and when posting a <see cref="SalesInvoice"/> (spec §13 Credit Management) -- a
/// value of zero means no limit is enforced (most customers created before this existed default to zero),
/// not "no credit allowed."</summary>
public sealed class Customer : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? Email { get; private set; }

    public decimal CreditLimit { get; private set; }

    public int PaymentTermsDays { get; private set; }

    /// <summary>What a breach of this customer's limit does; null follows the system-wide <see cref="CreditControlPolicy"/>.</summary>
    public CreditLimitAction? CreditAction { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>The currency this customer is invoiced in by default (spec §44 Customer Currency); null means the base
    /// currency. Only a default: sales invoices may still be drafted in another currency.</summary>
    public string? CurrencyCode { get; private set; }

    /// <summary>The <see cref="CustomerGroup"/> whose discounts this customer receives; null for none.</summary>
    public Guid? CustomerGroupId { get; private set; }

    /// <summary>The EMR patient this account is, when it is one patient's own account; null for an insurer, an employer or
    /// any customer that is not a patient. Held as a plain id -- billing carries no foreign key into clinical tables.
    /// A patient has at most one account.</summary>
    public Guid? PatientId { get; private set; }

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

    /// <summary>Changes the limit and how it is enforced. Documents already posted stay posted; the new terms
    /// apply to the next order or invoice checked.</summary>
    public void SetCreditTerms(decimal creditLimit, CreditLimitAction? creditLimitAction)
    {
        if (creditLimit < 0)
            throw new ArgumentOutOfRangeException(nameof(creditLimit), "Credit limit cannot be negative.");

        if (creditLimitAction is { } action && !Enum.IsDefined(action))
            throw new ArgumentException("Credit limit action must be a recognized value.", nameof(creditLimitAction));

        CreditLimit = creditLimit;
        CreditAction = creditLimitAction;
    }

    /// <summary>Changes the default invoicing currency (null = base currency). Only documents drafted afterwards
    /// pick it up; existing invoices keep the currency and rate they were issued at.</summary>
    public void SetCurrency(string? currencyCode)
    {
        if (currencyCode is not null && currencyCode.Trim().Length != 3)
            throw new ArgumentException("Currency code must be a 3-letter ISO 4217 code.", nameof(currencyCode));

        CurrencyCode = currencyCode?.Trim().ToUpperInvariant();
    }

    /// <summary>Marks this account as a patient's own, or clears the mark with null. Uniqueness across customers is
    /// enforced by the database and checked by the command that calls this.</summary>
    public void LinkToPatient(Guid? patientId)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient cannot be an empty id.", nameof(patientId));

        PatientId = patientId;
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
