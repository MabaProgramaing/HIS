namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// The GS1 modulo-10 check digit, and the normalisation that has to go with it (spec §26).
///
/// Every GS1 key — GTIN-8/12/13/14, SSCC-18 — ends in a check digit computed from the digits before
/// it. It exists precisely so that a transposed pair or a mis-keyed digit is caught at entry rather
/// than at the bedside, and a system that stores an identifier without checking it throws that away
/// for free.
///
/// <b>Normalisation matters as much as validation.</b> The same product is printed as a 13-digit EAN
/// on the unit, a 14-digit GTIN in the supplier's catalogue and a 12-digit UPC in the American one;
/// they are the same key with different amounts of leading zero. Storing whichever form happened to
/// be typed means the unit scan and the catalogue import fail to recognise each other. So GTINs are
/// held in their 14-digit form and compared there — one shape, one comparison.
/// </summary>
public static class Gs1CheckDigit
{
    /// <summary>Lengths a GS1 key is allowed to be. Anything else is not a GS1 key at all.</summary>
    private static readonly int[] ValidKeyLengths = [8, 12, 13, 14, 18];

    /// <summary>
    /// Computes the check digit for <paramref name="digitsWithoutCheck"/>.
    ///
    /// Weights alternate 3 and 1 from the <i>right</i>, not the left, which is why this walks the
    /// string backwards. Weighting from the left gives the right answer for even-length keys and the
    /// wrong one for odd-length keys — a bug that passes every GTIN-14 test and fails on EAN-13.
    /// </summary>
    public static int Compute(string digitsWithoutCheck)
    {
        ArgumentNullException.ThrowIfNull(digitsWithoutCheck);

        var sum = 0;
        var weight = 3;

        for (var i = digitsWithoutCheck.Length - 1; i >= 0; i--)
        {
            var c = digitsWithoutCheck[i];

            if (c is < '0' or > '9')
                throw new ArgumentException("A GS1 key is digits only.", nameof(digitsWithoutCheck));

            sum += (c - '0') * weight;
            weight = weight == 3 ? 1 : 3;
        }

        return (10 - (sum % 10)) % 10;
    }

    /// <summary>Whether a complete key — body plus its trailing check digit — is self-consistent.</summary>
    public static bool IsValid(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var trimmed = key.Trim();

        if (!ValidKeyLengths.Contains(trimmed.Length) || !trimmed.All(char.IsAsciiDigit))
            return false;

        return Compute(trimmed[..^1]) == trimmed[^1] - '0';
    }

    /// <summary>
    /// Puts a GTIN into its 14-digit form, left-padding with zeros. A UPC-A, an EAN-13 and a GTIN-14
    /// of the same product all normalise to the same string, which is the point.
    ///
    /// Returns null for anything that is not a valid GTIN, so a caller can tell "no GTIN" from
    /// "something that failed its check digit" by testing the input separately.
    /// </summary>
    public static string? NormaliseGtin(string? gtin)
    {
        if (string.IsNullOrWhiteSpace(gtin))
            return null;

        var trimmed = gtin.Trim();

        // 18 is an SSCC, not a GTIN. Padding one into the other would silently turn a pallet
        // identifier into a product identifier.
        if (trimmed.Length is not (8 or 12 or 13 or 14) || !IsValid(trimmed))
            return null;

        return trimmed.PadLeft(14, '0');
    }

    /// <summary>
    /// The forms a stored 14-digit GTIN can legitimately arrive as at a scanner, so a lookup can
    /// match a label printed in any of them without a separate column per form.
    /// </summary>
    public static IReadOnlyList<string> EquivalentForms(string? gtin)
    {
        var normalised = NormaliseGtin(gtin);

        if (normalised is null)
            return [];

        var forms = new List<string> { normalised };

        foreach (var length in (int[])[13, 12, 8])
        {
            var candidate = normalised[^length..];

            // Only a form that is reachable by dropping leading zeros is the same key; trimming a
            // significant digit would produce a different, real product code.
            if (normalised[..^length].All(c => c == '0') && !forms.Contains(candidate))
                forms.Add(candidate);
        }

        return forms;
    }
}
