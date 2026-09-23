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

    /// <summary>
    /// The Box-Cox power (lambda) of the LMS model this row was published with. Present when the
    /// standard publishes it — WHO does — and null when a hospital imports a percentile-only table.
    ///
    /// Five fixed percentiles cannot answer the questions that actually matter on a paediatric
    /// ward: WHO classifies wasting, stunting and underweight by z-score (&lt; -2 SD, &lt; -3 SD),
    /// thresholds that fall between P3 and P15 and so are simply unreachable by interpolating the
    /// published percentiles. With L, M and S the exact z-score for any measurement is one formula
    /// away — see <see cref="ZScore"/>.
    /// </summary>
    public decimal? L { get; private set; }

    /// <summary>The median (M) of the LMS model — the 50th percentile as the standard published it.</summary>
    public decimal? M { get; private set; }

    /// <summary>The coefficient of variation (S) of the LMS model.</summary>
    public decimal? S { get; private set; }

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
        string source,
        decimal? l = null,
        decimal? m = null,
        decimal? s = null)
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

        // Partial LMS is worse than none: the z-score formula needs all three, and a row carrying
        // two of them would silently produce nothing while looking complete.
        var lmsProvided = (l is not null ? 1 : 0) + (m is not null ? 1 : 0) + (s is not null ? 1 : 0);

        if (lmsProvided is not (0 or 3))
            throw new ArgumentException("L, M and S must be supplied together or not at all.", nameof(l));

        if (m is <= 0)
            throw new ArgumentException("The LMS median (M) must be positive.", nameof(m));

        if (s is <= 0)
            throw new ArgumentException("The LMS coefficient of variation (S) must be positive.", nameof(s));

        return new GrowthReference
        {
            L = l,
            M = m,
            S = s,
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

    /// <summary>
    /// The z-score (SD score) of a measurement against this row's LMS model, or null when the row
    /// was imported without LMS parameters.
    ///
    /// This is the number WHO's own malnutrition thresholds are expressed in — weight-for-age
    /// below -2 SD is underweight, below -3 SD severely so — and it cannot be recovered from five
    /// published percentiles, which is why the parameters are carried.
    /// </summary>
    public decimal? ZScore(decimal value)
    {
        if (L is not { } l || M is not { } m || S is not { } s || value <= 0)
            return null;

        var x = (double)value;
        var median = (double)m;
        var cv = (double)s;
        var power = (double)l;

        // The LMS transform degenerates at lambda = 0, where the distribution is exactly lognormal.
        var z = Math.Abs(power) < 1e-10
            ? Math.Log(x / median) / cv
            : (Math.Pow(x / median, power) - 1) / (power * cv);

        return double.IsFinite(z) ? Math.Round((decimal)z, 2) : null;
    }

    public void Deactivate() => IsActive = false;
}
