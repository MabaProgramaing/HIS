using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// A named, versioned bundle of orders a clinician can pull into the order basket in one action
/// (Master EMR Spec §23, §58) -- "Chest pain" bringing CBC, troponin, ECG and a chest X-ray.
///
/// Publishing is one-way per version: a published set is what clinicians ordered from, so it is
/// never edited in place. Editing means raising a new draft version and retiring the old one,
/// which keeps every past order traceable to the exact set content that produced it.
/// </summary>
public sealed class OrderSet : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public string? NameAr { get; private set; }

    /// <summary>Specialty this set belongs to (ClinicalCatalogItem, policy §12); <see cref="Specialty"/> keeps the text snapshot.</summary>
    public Guid? SpecialtyItemId { get; private set; }

    public string? Specialty { get; private set; }

    /// <summary>Coded indication (DiagnosisDefinition, policy §12); <see cref="Indication"/> keeps the text snapshot.</summary>
    public Guid? IndicationDiagnosisId { get; private set; }

    public string? Indication { get; private set; }

    public string? Description { get; private set; }

    public int Version { get; private set; }

    public OrderSetStatus Status { get; private set; }

    /// <summary>The version this one replaced, so a retired set can be traced forward to its successor.</summary>
    public Guid? SupersedesOrderSetId { get; private set; }

    public Guid? PublishedBy { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public Guid? RetiredBy { get; private set; }

    public DateTimeOffset? RetiredAt { get; private set; }

    private OrderSet()
    {
    }

    public static OrderSet CreateDraft(
        string name,
        int version = 1,
        string? nameAr = null,
        Guid? specialtyItemId = null,
        string? specialty = null,
        Guid? indicationDiagnosisId = null,
        string? indication = null,
        string? description = null,
        Guid? supersedesOrderSetId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Order set name is required.", nameof(name));

        if (version < 1)
            throw new ArgumentException("Version must be at least 1.", nameof(version));

        return new OrderSet
        {
            Name = name.Trim(),
            NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim(),
            SpecialtyItemId = specialtyItemId,
            Specialty = string.IsNullOrWhiteSpace(specialty) ? null : specialty.Trim(),
            IndicationDiagnosisId = indicationDiagnosisId,
            Indication = string.IsNullOrWhiteSpace(indication) ? null : indication.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Version = version,
            Status = OrderSetStatus.Draft,
            SupersedesOrderSetId = supersedesOrderSetId,
        };
    }

    public void UpdateDetails(
        string name,
        string? nameAr,
        Guid? specialtyItemId,
        string? specialty,
        Guid? indicationDiagnosisId,
        string? indication,
        string? description)
    {
        EnsureDraft();

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Order set name is required.", nameof(name));

        Name = name.Trim();
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();
        SpecialtyItemId = specialtyItemId;
        Specialty = string.IsNullOrWhiteSpace(specialty) ? null : specialty.Trim();
        IndicationDiagnosisId = indicationDiagnosisId;
        Indication = string.IsNullOrWhiteSpace(indication) ? null : indication.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void Publish(Guid publishedBy, DateTimeOffset publishedAt)
    {
        EnsureDraft();

        Status = OrderSetStatus.Published;
        PublishedBy = publishedBy;
        PublishedAt = publishedAt;
    }

    public void Retire(Guid retiredBy, DateTimeOffset retiredAt)
    {
        if (Status != OrderSetStatus.Published)
            throw new InvalidOperationException("Only a published order set can be retired.");

        Status = OrderSetStatus.Retired;
        RetiredBy = retiredBy;
        RetiredAt = retiredAt;
    }

    /// <summary>Guards item add/remove, which happen through the item's own repository.</summary>
    public void EnsureItemsCanBeEdited() => EnsureDraft();

    private void EnsureDraft()
    {
        if (Status != OrderSetStatus.Draft)
            throw new InvalidOperationException("A published order set is immutable; raise a new version instead.");
    }
}
