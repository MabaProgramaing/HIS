namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// How a substitution relates to the originally ordered medication (spec §40). Generic and brand
/// swaps stay within one molecule; a therapeutic interchange crosses molecules and therefore
/// carries a higher default for prescriber acknowledgement.
/// </summary>
public enum MedicationAlternativeType
{
    Generic = 1,
    Brand = 2,
    TherapeuticInterchange = 3,
    ShortageSubstitute = 4,
}
