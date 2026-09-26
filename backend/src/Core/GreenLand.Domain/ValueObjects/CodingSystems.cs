namespace GreenLand.Domain.ValueObjects;

/// <summary>
/// The terminologies this system recognises, and the canonical URI each one is published under.
///
/// Until now a code system was whatever string someone typed -- "ICD-10", "icd10", "ICD 10" were
/// three different systems as far as any consumer could tell, and the FHIR exporters copied that
/// string straight into <c>Coding.system</c>, a field FHIR R4 requires to be a URI. A receiver got
/// "ICD-10" where it needed <c>http://hl7.org/fhir/sid/icd-10</c> and could not resolve the code.
///
/// So names are normalised here, on the way in (<see cref="ClinicalCode"/>) and on the way out (the
/// FHIR mappers), against the URIs FHIR and the publishers themselves define. Unrecognised systems
/// are NOT rejected -- a hospital may legitimately use a national terminology this build has never
/// heard of -- they simply pass through unchanged, and <see cref="IsRecognised"/> says so.
/// </summary>
public static class CodingSystems
{
    /// <summary>Codes minted by this system itself, with no external terminology behind them.</summary>
    public const string Local = "http://his.greenland.com/fhir/CodeSystem/local";

    public const string Icd10 = "http://hl7.org/fhir/sid/icd-10";
    public const string Icd10Cm = "http://hl7.org/fhir/sid/icd-10-cm";
    public const string Icd10Pcs = "http://www.cms.gov/Medicare/Coding/ICD10";
    public const string Icd9Cm = "http://hl7.org/fhir/sid/icd-9-cm";
    public const string Icd11 = "http://id.who.int/icd/release/11/mms";
    public const string IcdO3 = "http://terminology.hl7.org/CodeSystem/icd-o-3";
    public const string SnomedCt = "http://snomed.info/sct";
    public const string Loinc = "http://loinc.org";
    public const string RxNorm = "http://www.nlm.nih.gov/research/umls/rxnorm";
    public const string Atc = "http://www.whocc.no/atc";
    public const string Cvx = "http://hl7.org/fhir/sid/cvx";
    public const string Cpt = "http://www.ama-assn.org/go/cpt";
    public const string Ucum = "http://unitsofmeasure.org";
    public const string Ndc = "http://hl7.org/fhir/sid/ndc";
    public const string Icpc2 = "http://hl7.org/fhir/sid/icpc-2";
    public const string MedDra = "http://terminology.hl7.org/CodeSystem/mdr";
    public const string Dicom = "http://dicom.nema.org/resources/ontology/DCM";

    /// <summary>
    /// Every spelling seen in the wild -- including the bare names already written into production
    /// rows before this registry existed -- mapped to the one canonical URI.
    /// </summary>
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["local"] = Local,
        ["internal"] = Local,

        ["icd10"] = Icd10,
        ["icd-10"] = Icd10,
        ["icd 10"] = Icd10,
        ["icd10-who"] = Icd10,
        ["who-icd-10"] = Icd10,

        ["icd10cm"] = Icd10Cm,
        ["icd-10-cm"] = Icd10Cm,
        ["icd 10 cm"] = Icd10Cm,

        ["icd10pcs"] = Icd10Pcs,
        ["icd-10-pcs"] = Icd10Pcs,

        ["icd9"] = Icd9Cm,
        ["icd-9"] = Icd9Cm,
        ["icd9cm"] = Icd9Cm,
        ["icd-9-cm"] = Icd9Cm,

        ["icd11"] = Icd11,
        ["icd-11"] = Icd11,

        ["icdo3"] = IcdO3,
        ["icd-o-3"] = IcdO3,

        ["snomed"] = SnomedCt,
        ["snomedct"] = SnomedCt,
        ["snomed-ct"] = SnomedCt,
        ["snomed ct"] = SnomedCt,
        ["sct"] = SnomedCt,

        ["loinc"] = Loinc,

        ["rxnorm"] = RxNorm,
        ["rx-norm"] = RxNorm,

        ["atc"] = Atc,
        ["who-atc"] = Atc,

        ["cvx"] = Cvx,

        ["cpt"] = Cpt,
        ["cpt-4"] = Cpt,

        ["ucum"] = Ucum,

        ["ndc"] = Ndc,

        ["icpc2"] = Icpc2,
        ["icpc-2"] = Icpc2,

        ["meddra"] = MedDra,

        ["dicom"] = Dicom,
        ["dcm"] = Dicom,
    };

    /// <summary>Short label for each canonical URI, for screens and exports that show a name rather than a URI.</summary>
    private static readonly Dictionary<string, string> DisplayNames = new(StringComparer.Ordinal)
    {
        [Local] = "Local",
        [Icd10] = "ICD-10",
        [Icd10Cm] = "ICD-10-CM",
        [Icd10Pcs] = "ICD-10-PCS",
        [Icd9Cm] = "ICD-9-CM",
        [Icd11] = "ICD-11",
        [IcdO3] = "ICD-O-3",
        [SnomedCt] = "SNOMED CT",
        [Loinc] = "LOINC",
        [RxNorm] = "RxNorm",
        [Atc] = "ATC",
        [Cvx] = "CVX",
        [Cpt] = "CPT",
        [Ucum] = "UCUM",
        [Ndc] = "NDC",
        [Icpc2] = "ICPC-2",
        [MedDra] = "MedDRA",
        [Dicom] = "DICOM",
    };

    /// <summary>
    /// Turns whatever was recorded into the canonical URI. An already-canonical URI is returned
    /// unchanged; an unrecognised name is returned trimmed, never rejected.
    /// </summary>
    public static string Canonical(string? system)
    {
        if (string.IsNullOrWhiteSpace(system))
            return Local;

        var trimmed = system.Trim();

        return Aliases.TryGetValue(trimmed, out var canonical) ? canonical : trimmed;
    }

    /// <summary>True when the system is one this build knows how to normalise and validate.</summary>
    public static bool IsRecognised(string? system) =>
        !string.IsNullOrWhiteSpace(system) && DisplayNames.ContainsKey(Canonical(system));

    /// <summary>The short label for a system, falling back to the value itself for unknown systems.</summary>
    public static string DisplayName(string? system)
    {
        var canonical = Canonical(system);

        return DisplayNames.TryGetValue(canonical, out var name) ? name : canonical;
    }

    /// <summary>Every terminology this build recognises, as (canonical URI, display name), for admin pickers.</summary>
    public static IReadOnlyList<(string Uri, string Name)> All() =>
        DisplayNames.Select(pair => (pair.Key, pair.Value)).OrderBy(entry => entry.Value).ToList();
}
