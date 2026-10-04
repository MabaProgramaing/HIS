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

    /// <summary>The currency this supplier is invoiced in by default (spec §44 Supplier Currency); null means the base
    /// currency. Only a default: purchase invoices may still be drafted in another currency.</summary>
    public string? CurrencyCode { get; private set; }

    /// <summary>Every supplier starts Approved, so introducing the control changes nothing for existing ones.</summary>
    public SupplierProcurementStatus ProcurementStatus { get; private set; } = SupplierProcurementStatus.Approved;

    /// <summary>Why the supplier is on hold or blacklisted. Always present when the status is not Approved.</summary>
    public string? ProcurementStatusReason { get; private set; }

    public DateTimeOffset? ProcurementStatusChangedAt { get; private set; }

    /// <summary>
    /// The most the business is willing to owe this supplier at any one time (spec §122 Purchase Limits): posting an
    /// invoice that would take the open payable past it is refused. Null means no limit -- the same "absence of a rule
    /// means no constraint" precedent as a customer's credit limit.
    /// </summary>
    public decimal? PurchaseLimit { get; private set; }

    /// <summary>Whether new invoices may be raised against, and payments made to, this supplier.</summary>
    public bool CanTransact => IsActive && ProcurementStatus == SupplierProcurementStatus.Approved;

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

    /// <summary>
    /// Approves, holds or blacklists the supplier. Holding or blacklisting needs a stated reason, because
    /// a refusal nobody can later explain is the difference between a control and an accident.
    /// </summary>
    public void SetProcurementStatus(SupplierProcurementStatus status, string? reason, DateTimeOffset at)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status), "Unknown procurement status.");

        if (status != SupplierProcurementStatus.Approved && string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to hold or blacklist a supplier.", nameof(reason));

        ProcurementStatus = status;
        ProcurementStatusReason = status == SupplierProcurementStatus.Approved ? null : reason!.Trim();
        ProcurementStatusChangedAt = at;
    }

    /// <summary>Sets the limit on what may be owed to this supplier, or removes it with null.</summary>
    public void SetPurchaseLimit(decimal? limit)
    {
        if (limit is <= 0)
            throw new ArgumentOutOfRangeException(nameof(limit), "A purchase limit must be greater than zero; remove it instead of setting zero.");

        PurchaseLimit = limit;
    }

    /// <summary>Changes the default invoicing currency (null = base currency). Only documents drafted afterwards
    /// pick it up; existing invoices keep the currency and rate they were issued at.</summary>
    public void SetCurrency(string? currencyCode)
    {
        if (currencyCode is not null && currencyCode.Trim().Length != 3)
            throw new ArgumentException("Currency code must be a 3-letter ISO 4217 code.", nameof(currencyCode));

        CurrencyCode = currencyCode?.Trim().ToUpperInvariant();
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
