using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>What a label is printed for (spec §26). Determines which fields it has to carry.</summary>
public enum LabelPurpose
{
    /// <summary>Goes on a unit or carton at receipt: item, lot, expiry.</summary>
    StockLabel = 1,

    /// <summary>Identifies a storage location, not stock — shelf and bin codes.</summary>
    LocationLabel = 2,

    /// <summary>Accompanies a picked order to a ward.</summary>
    PickLabel = 3,

    /// <summary>Attaches to a patient-specific dispense.</summary>
    PatientLabel = 4,
}

public enum LabelSymbology
{
    Ean13 = 1,
    Code128 = 2,
    Gs1DataMatrix = 3,
    QrCode = 4,
}

/// <summary>
/// A reusable label layout (spec §26).
///
/// The template stores <em>which fields</em> a label carries and at what size, not a rendered image:
/// rendering belongs to whatever driver talks to the printer, and baking a bitmap here would freeze
/// the layout against every printer the hospital ever buys.
///
/// Lot and expiry are opt-in per template rather than always printed, because a location label has
/// neither, and a stock label for a non-expiring consumable would otherwise carry a blank date field —
/// which reads as "no expiry checked" rather than "not applicable".
/// </summary>
public sealed class LabelTemplate : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public LabelPurpose Purpose { get; private set; }

    public LabelSymbology Symbology { get; private set; }

    public decimal WidthMm { get; private set; }

    public decimal HeightMm { get; private set; }

    public bool IncludeItemName { get; private set; }

    public bool IncludeLotNumber { get; private set; }

    public bool IncludeExpiryDate { get; private set; }

    public bool IncludeQuantity { get; private set; }

    /// <summary>Free text printed on every label from this template, e.g. a facility name.</summary>
    public string? FooterText { get; private set; }

    public bool IsDefault { get; private set; }

    public bool IsActive { get; private set; }

    private LabelTemplate()
    {
    }

    public static LabelTemplate Create(
        string code,
        string name,
        LabelPurpose purpose,
        LabelSymbology symbology,
        decimal widthMm,
        decimal heightMm,
        string? arabicName = null,
        bool includeItemName = true,
        bool includeLotNumber = false,
        bool includeExpiryDate = false,
        bool includeQuantity = false,
        string? footerText = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("A template needs a code.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A template needs a name.", nameof(name));

        if (widthMm <= 0 || heightMm <= 0)
            throw new ArgumentOutOfRangeException(nameof(widthMm), "Label dimensions must be positive.");

        // A GS1 DataMatrix exists to carry lot and expiry. A stock template that chose the symbology
        // and then printed neither would pay for the complexity and get none of the benefit.
        if (symbology == LabelSymbology.Gs1DataMatrix
            && purpose == LabelPurpose.StockLabel
            && !includeLotNumber
            && !includeExpiryDate)
        {
            throw new ArgumentException(
                "A GS1 stock label should carry the lot or the expiry; otherwise a plain product code would do.",
                nameof(symbology));
        }

        return new LabelTemplate
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            Purpose = purpose,
            Symbology = symbology,
            WidthMm = widthMm,
            HeightMm = heightMm,
            IncludeItemName = includeItemName,
            IncludeLotNumber = includeLotNumber,
            IncludeExpiryDate = includeExpiryDate,
            IncludeQuantity = includeQuantity,
            FooterText = string.IsNullOrWhiteSpace(footerText) ? null : footerText.Trim(),
            IsActive = true,
        };
    }

    public void MarkDefault() => IsDefault = true;

    public void ClearDefault() => IsDefault = false;

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
