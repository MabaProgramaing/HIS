namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The hospital's governance decision on a medication (spec §6). Effective-dated on
/// <see cref="FormularyEntry"/> -- a prior order keeps the status that was in force when it was placed.
/// </summary>
public enum FormularyStatus
{
    Formulary = 1,
    Restricted = 2,
    NonFormulary = 3,
    TemporarilyUnavailable = 4,
    Retired = 5,
}
