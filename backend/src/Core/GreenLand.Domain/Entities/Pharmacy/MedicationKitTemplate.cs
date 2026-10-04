using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>What kind of sealed unit this is (spec §38, §14). Drives where it lives and who checks it.</summary>
public enum MedicationKitKind
{
    /// <summary>A resuscitation trolley kept sealed on a ward until an arrest.</summary>
    EmergencyCart = 1,

    CodeCart = 2,

    /// <summary>Assembled for a named procedure and reconciled after it.</summary>
    ProcedureKit = 3,

    AnesthesiaKit = 4,
}

/// <summary>
/// The standard contents of a cart or kit (spec §38: "Emergency carts/kits define standard
/// contents"). A template is the agreement about what a sealed unit holds; an instance is one
/// physical trolley with real lots in it.
/// </summary>
public sealed class MedicationKitTemplate : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public MedicationKitKind Kind { get; private set; }

    /// <summary>The pharmacy that owns, assembles and reseals units of this template.</summary>
    public Guid PharmacyLocationId { get; private set; }

    /// <summary>
    /// How many days before its earliest component expires a sealed unit should be flagged. A cart
    /// nobody opens for a year is exactly the one whose adrenaline quietly expires.
    /// </summary>
    public int ExpiryWarningDays { get; private set; }

    public bool IsActive { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<MedicationKitTemplateLine> _lines = [];

    public IReadOnlyCollection<MedicationKitTemplateLine> Lines => _lines.AsReadOnly();

    /// <summary>True when any line is controlled or high-alert, so opening and reconciling need two people.</summary>
    public bool RequiresWitness => _lines.Any(l => l.IsActive && l.RequiresWitness);

    public const int DefaultExpiryWarningDays = 60;

    private MedicationKitTemplate()
    {
    }

    public static MedicationKitTemplate Create(
        string code,
        string nameEn,
        Guid pharmacyLocationId,
        MedicationKitKind kind = MedicationKitKind.EmergencyCart,
        string? nameAr = null,
        int expiryWarningDays = DefaultExpiryWarningDays,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("A code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("A name is required.", nameof(nameEn));

        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("An owning pharmacy is required.", nameof(pharmacyLocationId));

        var template = new MedicationKitTemplate
        {
            Code = code.Trim().ToUpperInvariant(),
            PharmacyLocationId = pharmacyLocationId,
            IsActive = true,
        };

        template.Update(nameEn, nameAr, kind, expiryWarningDays, notes);

        return template;
    }

    public void Update(string nameEn, string? nameAr, MedicationKitKind kind, int expiryWarningDays, string? notes)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("A name is required.", nameof(nameEn));

        if (!Enum.IsDefined(kind))
            throw new ArgumentException("Unknown kit kind.", nameof(kind));

        if (expiryWarningDays is < 1 or > 365)
            throw new ArgumentOutOfRangeException(nameof(expiryWarningDays), "The warning window is between 1 and 365 days.");

        NameEn = nameEn.Trim();
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();
        Kind = kind;
        ExpiryWarningDays = expiryWarningDays;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public MedicationKitTemplateLine AddLine(Guid medicationProductId, Guid inventoryItemId, decimal quantity, bool requiresWitness)
    {
        if (_lines.Any(l => l.MedicationProductId == medicationProductId && l.IsActive))
            throw new InvalidOperationException("That product is already in this kit's contents.");

        var line = MedicationKitTemplateLine.Create(medicationProductId, inventoryItemId, quantity, requiresWitness);
        _lines.Add(line);

        return line;
    }

    public void RemoveLine(Guid lineId)
    {
        var line = _lines.FirstOrDefault(l => l.Id == lineId)
                   ?? throw new InvalidOperationException("That line is not in this kit's contents.");

        line.Deactivate();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

/// <summary>One standard item in a kit's contents, and how many of it the sealed unit must hold.</summary>
public sealed class MedicationKitTemplateLine : AuditableEntity
{
    public Guid KitTemplateId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid InventoryItemId { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>
    /// Captured from the catalogue when the contents were agreed, not read back at use time: what
    /// the kit was approved with is the rule that applies to the unit sitting on the ward.
    /// </summary>
    public bool RequiresWitness { get; private set; }

    public bool IsActive { get; private set; }

    private MedicationKitTemplateLine()
    {
    }

    internal static MedicationKitTemplateLine Create(Guid medicationProductId, Guid inventoryItemId, decimal quantity, bool requiresWitness)
    {
        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("A product is required.", nameof(medicationProductId));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("An inventory item is required.", nameof(inventoryItemId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A kit line must hold something.");

        return new MedicationKitTemplateLine
        {
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            Quantity = quantity,
            RequiresWitness = requiresWitness,
            IsActive = true,
        };
    }

    public void UpdateQuantity(decimal quantity, bool requiresWitness)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A kit line must hold something.");

        Quantity = quantity;
        RequiresWitness = requiresWitness;
    }

    internal void Deactivate() => IsActive = false;
}
