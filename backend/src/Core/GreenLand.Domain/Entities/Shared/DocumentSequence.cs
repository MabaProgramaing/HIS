namespace GreenLand.Domain.Entities.Shared;

/// <summary>
/// Backing row for IDocumentNumberGenerator's atomic per-(DocumentTypeKey, Year) counter -- e.g.
/// "PO" + 2026 -> LastValue 123 produces "PO-2026-000124" on the next call. Not an AuditableEntity:
/// this is a pure counter, never soft-deleted, and its own "who changed it" history is meaningless
/// (every row mutation is exactly the same kind of increment). Primary key is the composite
/// (DocumentTypeKey, Year) rather than a surrogate Guid, since that pair is exactly what the atomic
/// UPDATE...RETURNING statement targets and a lookup is always by that pair, never by a synthetic id.
/// </summary>
public sealed class DocumentSequence
{
    public string DocumentTypeKey { get; private init; } = null!;

    public int Year { get; private set; }

    /// <summary>
    /// Which facility this counter belongs to. <see cref="Shared"/> (an all-zero Guid) is the
    /// single counter used when numbering is not scoped per site.
    ///
    /// Deliberately non-nullable, unlike the nullable-FacilityId convention used for configuration
    /// rows elsewhere. This column is part of the primary key, and Postgres treats NULLs as distinct
    /// in a unique constraint -- which would let the ON CONFLICT DO NOTHING insert below create a
    /// second unscoped row for the same key and year, and two callers would then be handed the same
    /// number. A sentinel keeps the key comparable.
    /// </summary>
    public Guid FacilityId { get; private init; }

    /// <summary>The counter shared by everything that is not numbered per facility.</summary>
    public static readonly Guid Shared = Guid.Empty;

    public int LastValue { get; private set; }

    private DocumentSequence()
    {
    }

    public static DocumentSequence CreateInitial(string documentTypeKey, int year, Guid? facilityId = null)
    {
        if (string.IsNullOrWhiteSpace(documentTypeKey))
            throw new ArgumentException("Document type key is required.", nameof(documentTypeKey));

        return new DocumentSequence
        {
            DocumentTypeKey = documentTypeKey,
            Year = year,
            FacilityId = facilityId ?? Shared,
            LastValue = 0,
        };
    }
}
