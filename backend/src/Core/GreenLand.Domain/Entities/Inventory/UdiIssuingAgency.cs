namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Who issued a device's Unique Device Identifier (spec §26, §35).
///
/// A UDI is only interpretable against the agency that issued it: the same string means different
/// things under GS1 and HIBCC, and the two use different delimiters, different date encodings and
/// different rules about what may appear in a lot number. Recording the agency is what makes the
/// identifier decodable later; a bare UDI string with no agency is a number nobody can parse.
///
/// Modelled as an enumeration rather than free text, per the structured-data policy — the accreditor
/// list is short, closed and fixed by regulation, not something a user should type.
/// </summary>
public enum UdiIssuingAgency
{
    /// <summary>GS1 — the common case: DI is a GTIN, PI carried in AIs 10/17/21.</summary>
    Gs1 = 1,

    /// <summary>Health Industry Business Communications Council, widely used for US devices.</summary>
    Hibcc = 2,

    /// <summary>ICCBBA / ISBT 128 — blood, tissue and cellular therapy products.</summary>
    Iccbba = 3,

    /// <summary>Informationsstelle für Arzneispezialitäten, the German/EU pharmaceutical issuer.</summary>
    Ifa = 4,
}
