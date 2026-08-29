using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A hospital, clinic, lab, pharmacy, or other operating site belonging to an <see cref="Organization"/>.</summary>
public sealed class Facility : AuditableEntity
{
    public Guid OrganizationId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public FacilityType Type { get; private set; }

    public string? Country { get; private set; }

    public string? City { get; private set; }

    public string? Address { get; private set; }

    public string? TimeZone { get; private set; }

    /// <summary>The facility's default currency (3-letter ISO 4217 code), e.g. for <see cref="EmploymentContract"/>/
    /// <see cref="Payslip"/> rows that don't carry their own explicit override (spec §17/§48.1). Nullable, mirroring
    /// <see cref="TimeZone"/>'s own "not every deployment needs this yet" precedent -- a single-currency hospital has
    /// no real reason to set it.</summary>
    public string? Currency { get; private set; }

    public bool IsActive { get; private set; }

    private Facility()
    {
    }

    public static Facility Create(
        Guid organizationId,
        string code,
        string name,
        FacilityType type,
        string? arabicName = null,
        string? country = null,
        string? city = null,
        string? address = null,
        string? timeZone = null,
        string? currency = null)
    {
        if (organizationId == Guid.Empty)
            throw new ArgumentException("Organization is required.", nameof(organizationId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Facility code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Facility name is required.", nameof(name));

        if (!string.IsNullOrWhiteSpace(currency) && currency.Trim().Length != 3)
            throw new ArgumentException("Currency must be a 3-letter ISO 4217 code.", nameof(currency));

        return new Facility
        {
            OrganizationId = organizationId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Type = type,
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim(),
            City = string.IsNullOrWhiteSpace(city) ? null : city.Trim(),
            Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim(),
            TimeZone = string.IsNullOrWhiteSpace(timeZone) ? null : timeZone.Trim(),
            Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant(),
            IsActive = true
        };
    }

    public void Update(
        string name,
        FacilityType type,
        string? arabicName,
        string? country,
        string? city,
        string? address,
        string? timeZone,
        string? currency)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Facility name is required.", nameof(name));

        if (!string.IsNullOrWhiteSpace(currency) && currency.Trim().Length != 3)
            throw new ArgumentException("Currency must be a 3-letter ISO 4217 code.", nameof(currency));

        Name = name.Trim();
        Type = type;
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim();
        City = string.IsNullOrWhiteSpace(city) ? null : city.Trim();
        Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        TimeZone = string.IsNullOrWhiteSpace(timeZone) ? null : timeZone.Trim();
        Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
