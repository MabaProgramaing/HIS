using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public sealed class Supplier : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public string? ContactEmail { get; private set; }

    public string? ContactPhone { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>
    /// Commercial standing (spec §26.1, "suspension/blacklist or restricted status with effective
    /// date/reason"). Deliberately separate from <see cref="IsActive"/>: deactivating a supplier is
    /// an administrative tidy-up of a record nobody uses any more, whereas suspending one is a
    /// sanction that has to be dated, explained, and answered for later.
    /// </summary>
    public SupplierStanding Standing { get; private set; }

    /// <summary>When the current standing took effect. Null while the supplier is in good standing.</summary>
    public DateOnly? StandingEffectiveFrom { get; private set; }

    /// <summary>Why the sanction was applied. Required whenever the standing is not Approved.</summary>
    public string? StandingReason { get; private set; }

    /// <summary>True when the supplier may not be ordered from at all (spec §26.1).</summary>
    public bool IsBarredFromOrdering =>
        Standing is SupplierStanding.Suspended or SupplierStanding.Blacklisted;

    private Supplier()
    {
    }

    public static Supplier Create(
        string code,
        string name,
        string? contactEmail = null,
        string? contactPhone = null,
        string? arabicName = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Supplier code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Supplier name is required.", nameof(name));

        return new Supplier
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim(),
            ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim(),
            IsActive = true,
            Standing = SupplierStanding.Approved
        };
    }

    public void Update(string name, string? contactEmail, string? contactPhone, string? arabicName = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Supplier name is required.", nameof(name));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim();
        ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>
    /// Applies a commercial sanction (spec §26.1). The reason and effective date are mandatory
    /// because this is the kind of decision somebody will be asked to justify -- a supplier barred
    /// with no recorded reason is indistinguishable from a data-entry mistake.
    /// </summary>
    public void SetStanding(SupplierStanding standing, DateOnly effectiveFrom, string? reason)
    {
        if (standing != SupplierStanding.Approved && string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required when restricting a supplier.", nameof(reason));

        Standing = standing;
        StandingEffectiveFrom = standing == SupplierStanding.Approved ? null : effectiveFrom;
        StandingReason = standing == SupplierStanding.Approved
            ? null
            : reason!.Trim();
    }
}
