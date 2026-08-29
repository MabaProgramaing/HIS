using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

public enum GrowthMeasure
{
    WeightForAge = 1,
    HeightForAge = 2,
    HeadCircumferenceForAge = 3,
    BmiForAge = 4,
}

/// <summary>
/// One row of a paediatric growth reference (spec §46): the percentile values for one sex, one
/// measure, at one age in months.
///
/// Reference data, not clinical opinion -- the WHO or national standards the hospital adopts are
/// LOADED, never typed in from memory and never hardcoded: a wrong percentile curve misclassifies
/// every child on the ward at once. Rows carry their source, deactivate rather than delete, and a
/// re-import supersedes the previous load the same way the decision-support knowledge base does.
/// </summary>
public sealed class GrowthReference : AuditableEntity
{
    public BiologicalSex Sex { get; private set; }

    public GrowthMeasure Measure { get; private set; }

    public int AgeMonths { get; private set; }

    public decimal P3 { get; private set; }

    public decimal P15 { get; private set; }

    public decimal P50 { get; private set; }

    public decimal P85 { get; private set; }

    public decimal P97 { get; private set; }

    /// <summary>Which standard this row came from (e.g. "WHO Child Growth Standards 2006"). Required.</summary>
    public string Source { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private GrowthReference()
    {
    }

    public static GrowthReference Create(
        BiologicalSex sex,
        GrowthMeasure measure,
        int ageMonths,
        decimal p3,
        decimal p15,
        decimal p50,
        decimal p85,
        decimal p97,
        string source)
    {
        if (ageMonths is < 0 or > 240)
            throw new ArgumentException("Age must be between 0 and 240 months.", nameof(ageMonths));

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("The reference source is required.", nameof(source));

        // A percentile band that crosses itself is a data error, not a clinical curiosity.
        if (p3 > p15 || p15 > p50 || p50 > p85 || p85 > p97)
            throw new ArgumentException("Percentiles must not cross: P3 ≤ P15 ≤ P50 ≤ P85 ≤ P97.", nameof(p50));

        if (p3 <= 0)
            throw new ArgumentException("Percentile values must be positive.", nameof(p3));

        return new GrowthReference
        {
            Sex = sex,
            Measure = measure,
            AgeMonths = ageMonths,
            P3 = p3,
            P15 = p15,
            P50 = p50,
            P85 = p85,
            P97 = p97,
            Source = source.Trim(),
            IsActive = true,
        };
    }

    public void Deactivate() => IsActive = false;
}
