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

    /// <summary>Every supplier starts Approved, so introducing the control changes nothing for existing ones.</summary>
    public SupplierProcurementStatus ProcurementStatus { get; private set; } = SupplierProcurementStatus.Approved;

    /// <summary>Why the supplier is on hold or blacklisted. Always present when the status is not Approved.</summary>
    public string? ProcurementStatusReason { get; private set; }

    public DateTimeOffset? ProcurementStatusChangedAt { get; private set; }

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

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
