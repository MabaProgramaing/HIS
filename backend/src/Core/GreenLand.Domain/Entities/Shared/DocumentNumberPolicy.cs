using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Shared;

/// <summary>
/// How one document type's numbers are formatted, optionally per facility.
///
/// Numbering was a fixed <c>"{key}-{year}-{6 digits}"</c>, which is fine for one hospital and wrong
/// for a group: two facilities shared a counter, so their purchase orders interleaved, and neither
/// could adopt the numbering its own finance department or regulator already requires.
///
/// A null <see cref="FacilityId"/> is the fallback that applies wherever a facility has no policy of
/// its own — the same convention as <see cref="Inventory.InventoryPostingAccountMap"/> and HR's
/// <see cref="Hr.NumberingSequence"/>. Absent any policy at all, the generator keeps its original
/// format, so this is additive and no existing document number changes shape.
/// </summary>
public sealed class DocumentNumberPolicy : AuditableEntity
{
    public string DocumentTypeKey { get; private set; } = null!;

    /// <summary>Null means this policy is the fallback for every facility without its own.</summary>
    public Guid? FacilityId { get; private set; }

    /// <summary>What the number starts with. Defaults to the document type key, as before.</summary>
    public string Prefix { get; private set; } = null!;

    /// <summary>Whether the calendar year appears between the prefix and the counter.</summary>
    public bool IncludeYear { get; private set; } = true;

    /// <summary>How many digits the counter is padded to. Six, as before, unless configured otherwise.</summary>
    public int Padding { get; private set; } = 6;

    /// <summary>What separates the parts. A hospital that wants "PO/2026/000123" sets this to "/".</summary>
    public string Separator { get; private set; } = "-";

    public bool IsActive { get; private set; } = true;

    private DocumentNumberPolicy()
    {
    }

    public static DocumentNumberPolicy Create(
        string documentTypeKey,
        string prefix,
        Guid? facilityId = null,
        bool includeYear = true,
        int padding = 6,
        string separator = "-")
    {
        if (string.IsNullOrWhiteSpace(documentTypeKey))
            throw new ArgumentException("Document type key is required.", nameof(documentTypeKey));

        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("A prefix is required; numbers with no prefix are not identifiable.", nameof(prefix));

        if (padding is < 1 or > 12)
            throw new ArgumentException("Padding must be between 1 and 12 digits.", nameof(padding));

        return new DocumentNumberPolicy
        {
            DocumentTypeKey = documentTypeKey.Trim(),
            FacilityId = facilityId,
            Prefix = prefix.Trim(),
            IncludeYear = includeYear,
            Padding = padding,
            Separator = separator ?? "-",
        };
    }

    /// <summary>Formats one already-allocated counter value. The allocation itself is the generator's job.</summary>
    public string Format(int value, int year) =>
        IncludeYear
            ? $"{Prefix}{Separator}{year}{Separator}{value.ToString($"D{Padding}")}"
            : $"{Prefix}{Separator}{value.ToString($"D{Padding}")}";

    public void SetActive(bool isActive) => IsActive = isActive;
}
