using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

public enum EarlyWarningParameter
{
    RespiratoryRate = 1,
    OxygenSaturation = 2,
    SystolicBloodPressure = 3,
    HeartRate = 4,
    TemperatureCelsius = 5,
    Consciousness = 6,

    /// <summary>
    /// Whether the patient is on supplemental oxygen. NEWS2 scores this as a parameter in its own
    /// right (2 points), and it is the component most often left out of a partial implementation —
    /// which then reports a reassuring total for exactly the patients least entitled to one.
    /// </summary>
    SupplementalOxygen = 7,
}

/// <summary>
/// One scoring band of the hospital's adopted early-warning system (NEWS2 or a national variant).
/// Same discipline as growth references and the drug knowledge base: the bands are LOADED
/// reference data, never typed from memory and never hardcoded — an empty table means no score,
/// and the screens say so. Numeric parameters band on an inclusive range; consciousness bands on
/// the exact recorded level text (matching the hospital's own consciousness catalog).
/// </summary>
public sealed class EarlyWarningBand : AuditableEntity
{
    public EarlyWarningParameter Parameter { get; private set; }

    public decimal? MinValue { get; private set; }

    public decimal? MaxValue { get; private set; }

    public string? TextValue { get; private set; }

    public int Points { get; private set; }

    public string Source { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private EarlyWarningBand()
    {
    }

    public static EarlyWarningBand Create(
        EarlyWarningParameter parameter, decimal? minValue, decimal? maxValue, string? textValue, int points, string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("The adopted standard's name is required.", nameof(source));

        if (points is < 0 or > 5)
            throw new ArgumentException("Band points must be between 0 and 5.", nameof(points));

        if (IsCategorical(parameter))
        {
            if (string.IsNullOrWhiteSpace(textValue))
                throw new ArgumentException($"A {parameter} band matches on the recorded value's text.", nameof(textValue));

            if (minValue.HasValue || maxValue.HasValue)
                throw new ArgumentException($"A {parameter} band cannot carry a numeric range.");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(textValue))
                throw new ArgumentException("A numeric band cannot match on text.", nameof(textValue));

            if (!minValue.HasValue && !maxValue.HasValue)
                throw new ArgumentException("A numeric band needs at least one bound.");

            if (minValue.HasValue && maxValue.HasValue && minValue.Value > maxValue.Value)
                throw new ArgumentException("The lower bound cannot exceed the upper bound.");
        }

        return new EarlyWarningBand
        {
            Parameter = parameter,
            MinValue = minValue,
            MaxValue = maxValue,
            TextValue = string.IsNullOrWhiteSpace(textValue) ? null : textValue.Trim(),
            Points = points,
            Source = source.Trim(),
            IsActive = true,
        };
    }

    /// <summary>
    /// Parameters whose bands match on a recorded label rather than a number. Everything else bands
    /// on an inclusive numeric range.
    /// </summary>
    public static bool IsCategorical(EarlyWarningParameter parameter) =>
        parameter is EarlyWarningParameter.Consciousness or EarlyWarningParameter.SupplementalOxygen;

    public void Deactivate() => IsActive = false;
}
