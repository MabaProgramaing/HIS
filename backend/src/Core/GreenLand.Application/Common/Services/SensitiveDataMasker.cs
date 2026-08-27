namespace GreenLand.Application.Common.Services;

/// <summary>
/// Masks sensitive PII (National ID, Passport Number, bank account number, IBAN) for callers without
/// the <c>hr:employees:pii:read</c> permission (spec §176/§124). Showing only the last few characters --
/// rather than blanking the value entirely -- is what the spec's own examples ("********1234",
/// "********5678") ask for: enough for a caller to recognize/confirm a record without exposing the full
/// identifier. This is a pure read-time transform, applied after a query already ran (EF Core cannot
/// translate this into SQL), never a persisted/stored form of the value.
/// </summary>
public static class SensitiveDataMasker
{
    private const int DefaultVisibleChars = 4;

    public static string? MaskExceptLast(string? value, int visibleChars = DefaultVisibleChars)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        if (value.Length <= visibleChars)
            return new string('*', value.Length);

        return new string('*', value.Length - visibleChars) + value[^visibleChars..];
    }
}
