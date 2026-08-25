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

    public int LastValue { get; private set; }

    private DocumentSequence()
    {
    }

    public static DocumentSequence CreateInitial(string documentTypeKey, int year)
    {
        if (string.IsNullOrWhiteSpace(documentTypeKey))
            throw new ArgumentException("Document type key is required.", nameof(documentTypeKey));

        return new DocumentSequence
        {
            DocumentTypeKey = documentTypeKey,
            Year = year,
            LastValue = 0,
        };
    }
}
