namespace GreenLand.Domain.Common;

/// <summary>
/// The comparison form of a number transcribed from someone else's document (a supplier's invoice number, a bank
/// or wire reference, a cheque number) -- letters and digits only, upper-cased, so "INV-0042", "inv 0042" and
/// "INV0042" are recognised as the same reference regardless of how it was punctuated when keyed (spec §102
/// duplicate detection).
/// </summary>
public static class ExternalReferenceKey
{
    /// <summary>Null when nothing is left to compare, which callers treat the same as no reference at all.</summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var key = new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

        return key.Length == 0 ? null : key;
    }
}
