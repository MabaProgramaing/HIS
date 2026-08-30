namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Lifecycle of a master formula version (spec §33). Only <see cref="Published"/> may be used for
/// production; a draft is a proposal and a retired version exists so an old preparation still
/// explains itself.
/// </summary>
public enum FormulaVersionStatus
{
    Draft = 1,
    Published = 2,
    Retired = 3,
}
