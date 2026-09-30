namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// How far a supplying store may deviate from the exact item that was asked for (spec §11).
///
/// This lives in Inventory rather than Pharmacy because the store that picks the stock is the one
/// that has to honour it, and a requisition line from any department can carry it. Pharmacy sets it
/// from the product's own rule; the picker reads one field either way, instead of a free-text note
/// that nobody can query and a picker under pressure will not read.
/// </summary>
public enum SubstitutionAcceptability
{
    /// <summary>Any therapeutically equivalent item may be sent.</summary>
    AnyEquivalent = 1,

    /// <summary>Only items the pharmacy has already declared interchangeable (the substitution group).</summary>
    SameGroupOnly = 2,

    /// <summary>This exact item or nothing -- a brand-specific protocol, a narrow therapeutic index, a device match.</summary>
    ExactItemOnly = 3,
}

/// <summary>
/// How hard a supply request presses, independent of the requisition's own priority (spec §11).
/// A routine weekly top-up of a product that is in national shortage is still a routine requisition,
/// but that line is the one the store should pick first.
/// </summary>
public enum SupplyPriority
{
    Routine = 1,

    /// <summary>Watch-listed: a declared shortage, a sole supplier, a line the department flags.</summary>
    Elevated = 2,

    /// <summary>Running out stops care: critical/emergency stock, a declared critical shortage.</summary>
    Critical = 3,
}
