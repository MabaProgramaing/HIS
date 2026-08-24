namespace GreenLand.Application.Features.Emr.Interoperability.FhirR4;

/// <summary>
/// Minimal FHIR R4 building blocks (spec §74) -- hand-rolled, not the Firely SDK, since this
/// build only maps 5 read-only resources; see PHASE_18_INTEROPERABILITY_BLUEPRINT.md §1 for why a
/// full FHIR SDK would be disproportionate here.
/// </summary>
public static class FhirConstants
{
    public const string FhirVersion = "4.0.1";
}

public sealed record FhirCoding(string System, string Code, string? Display, string? Version = null);

public sealed record FhirCodeableConcept(IReadOnlyList<FhirCoding>? Coding, string? Text);

public sealed record FhirReference(string Reference, string? Display = null);

public sealed record FhirIdentifier(string System, string Value);

public sealed record FhirHumanName(string? Family, IReadOnlyList<string>? Given);

public sealed record FhirPeriod(string? Start, string? End);

public sealed record FhirContactPoint(string System, string Value);

public sealed record FhirAddress(IReadOnlyList<string>? Line, string? City);
