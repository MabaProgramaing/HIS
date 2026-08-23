using GreenLand.Domain.Common;

namespace GreenLand.Domain.ValueObjects;

/// <summary>
/// Structured terminology reference for a codeable clinical concept (diagnosis, allergen,
/// procedure, etc.). No terminology server is integrated yet (see PHASE_0_DISCOVERY.md §4) —
/// this only captures what was recorded at the time, so historical meaning survives even if a
/// code system is remapped later (spec §72).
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
            system.Trim(),
            code.Trim(),
            display.Trim(),
            string.IsNullOrWhiteSpace(systemVersion) ? null : systemVersion.Trim());
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return System;
        yield return Code;
        yield return Display;
        yield return SystemVersion;
    }

    public override string ToString() => $"{System}:{Code} ({Display})";
}
