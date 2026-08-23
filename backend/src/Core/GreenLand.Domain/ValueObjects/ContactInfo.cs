using System.Text.RegularExpressions;
using GreenLand.Domain.Common;

namespace GreenLand.Domain.ValueObjects;

public sealed partial class ContactInfo : ValueObject
{
    public string Email { get; }

    public string? PhoneNumber { get; }

    private ContactInfo(string email, string? phoneNumber)
    {
        Email = email;
        PhoneNumber = phoneNumber;
    }

    public static ContactInfo Create(string email, string? phoneNumber = null)
    {
        if (string.IsNullOrWhiteSpace(email) || !EmailRegex().IsMatch(email))
            throw new ArgumentException("A valid email address is required.", nameof(email));

        return new ContactInfo(email.Trim().ToLowerInvariant(), string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim());
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Email;
        yield return PhoneNumber;
    }

    public override string ToString() => Email;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();
}
