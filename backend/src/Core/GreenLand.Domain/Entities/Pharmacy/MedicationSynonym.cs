using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A search alias for a <see cref="MedicationConcept"/> -- bilingual label, abbreviation or legacy
/// trade name (spec §5, §48). Exists so medication search stays server-side and indexed rather than
/// depending on a client-side scan of a large catalog (spec §52.1).
/// </summary>
public sealed class MedicationSynonym : AuditableEntity
{
    public Guid MedicationConceptId { get; private set; }

    public string Term { get; private set; } = null!;

    /// <summary>ISO language code ("en", "ar"); null when the term is language-neutral, e.g. a code.</summary>
    public string? LanguageCode { get; private set; }

    /// <summary>The term shown first in that language when the concept is displayed.</summary>
    public bool IsPreferred { get; private set; }

    private MedicationSynonym()
    {
    }

    public static MedicationSynonym Create(
        Guid medicationConceptId, string term, string? languageCode = null, bool isPreferred = false)
    {
        if (string.IsNullOrWhiteSpace(term))
            throw new ArgumentException("A synonym term is required.", nameof(term));

        return new MedicationSynonym
        {
            MedicationConceptId = medicationConceptId,
            Term = term.Trim(),
            LanguageCode = string.IsNullOrWhiteSpace(languageCode) ? null : languageCode.Trim().ToLowerInvariant(),
            IsPreferred = isPreferred,
        };
    }
}
