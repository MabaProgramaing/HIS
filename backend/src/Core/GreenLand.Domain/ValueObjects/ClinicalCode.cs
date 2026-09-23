using GreenLand.Domain.Common;

namespace GreenLand.Domain.ValueObjects;

/// <summary>
/// Structured terminology reference for a codeable clinical concept (diagnosis, allergen,
/// procedure, etc.). No terminology server is integrated yet (see PHASE_0_DISCOVERY.md §4) —
/// this only captures what was recorded at the time, so historical meaning survives even if a
/// code system is remapped later (spec §72).
///
/// <see cref="System"/> is stored as the terminology's canonical URI, normalised by
/// <see cref="CodingSystems"/>, because that is what FHIR's <c>Coding.system</c> requires and what
/// makes two records comparable. Use <see cref="SystemDisplayName"/> when a human needs to read it.
/// </summary>
public sealed class ClinicalCode : ValueObject
{
    public string System { get; }

    public string Code { get; }

    public string Display { get; }

    public string? SystemVersion { get; }

    private ClinicalCode(string system, string code, string display, string? systemVersion)
    {
        System = system;
        Code = code;
        Display = display;
        SystemVersion = systemVersion;
    }

    public static ClinicalCode Create(string system, string code, string display, string? systemVersion = null)
    {
        if (string.IsNullOrWhiteSpace(system))
            throw new ArgumentException("Code system is required.", nameof(system));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(display))
            throw new ArgumentException("Display text is required.", nameof(display));

        return new ClinicalCode(
            CodingSystems.Canonical(system),
            code.Trim(),
            display.Trim(),
            string.IsNullOrWhiteSpace(systemVersion) ? null : systemVersion.Trim());
    }

    /// <summary>The terminology's short name ("ICD-10", "LOINC") for screens that should not show a URI.</summary>
    public string SystemDisplayName => CodingSystems.DisplayName(System);

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return System;
        yield return Code;
        yield return Display;
        yield return SystemVersion;
    }

    public override string ToString() => $"{System}:{Code} ({Display})";
}
