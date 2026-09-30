using GreenLand.Application.Common.Export;
using GreenLand.Application.Features.Pharmacy.Analytics;
using GreenLand.Application.Features.Pharmacy.Exports;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The percentile arithmetic (spec §46.4; HIS-122), against inputs whose answers can be worked out
/// by hand — which is the only way a statistic is testable at all.
/// </summary>
public class TurnaroundPercentileMathTests
{
    /// <summary>Ten values, 10 through 100, so every rank lands on a round number.</summary>
    private static readonly List<decimal> TenValues = [10m, 20m, 30m, 40m, 50m, 60m, 70m, 80m, 90m, 100m];

    [Fact]
    public void NearestRank_ReturnsAValueSomebodyActuallyWaited()
    {
        // ceil(p/100 * 10): p50 -> 5th, p90 -> 9th, p99 -> 10th.
        Assert.Equal(50m, PercentileMath.At(TenValues, 50));
        Assert.Equal(90m, PercentileMath.At(TenValues, 90));
        Assert.Equal(100m, PercentileMath.At(TenValues, 99));
        Assert.Equal(100m, PercentileMath.At(TenValues, 100));
        Assert.Equal(10m, PercentileMath.At(TenValues, 1));

        // Every answer is one of the inputs. Interpolating would produce 95 for p99 here, which no
        // order ever waited — and a manager reading it is entitled to assume one did.
        foreach (var percentile in new[] { 1, 25, 50, 75, 90, 99, 100 })
            Assert.Contains(PercentileMath.At(TenValues, percentile)!.Value, TenValues);
    }

    [Fact]
    public void TheOrderOfTheInput_DoesNotChangeTheAnswer()
    {
        var shuffled = new List<decimal> { 70m, 10m, 100m, 40m, 90m, 20m, 60m, 30m, 80m, 50m };

        Assert.Equal(PercentileMath.At(TenValues, 90), PercentileMath.At(shuffled, 90));
        Assert.Equal(PercentileMath.At(TenValues, 50), PercentileMath.At(shuffled, 50));
    }

    [Fact]
    public void AnEmptySample_IsNull_AndNeverZero()
    {
        // "Nothing happened" and "everything was instant" are opposite facts, and a chart cannot
        // tell them apart once both are 0.
        Assert.Null(PercentileMath.At([], 50));
        Assert.Null(PercentileMath.At([], 99));
        Assert.Null(PercentileMath.Mean([]));
    }

    [Fact]
    public void ASingleValue_IsEveryPercentile()
    {
        Assert.Equal(42m, PercentileMath.At([42m], 1));
        Assert.Equal(42m, PercentileMath.At([42m], 50));
        Assert.Equal(42m, PercentileMath.At([42m], 99));
    }

    [Fact]
    public void P50AgreesWithTheMedianForAnOddSample_AndTheMeanIsNotTheMedian()
    {
        // An odd sample has a true middle, and p50 must be it.
        Assert.Equal(30m, PercentileMath.At([10m, 20m, 30m, 40m, 50m], 50));

        // One order stuck behind a clarification: the mean lands where no order ever was, which is
        // the whole argument for reporting both.
        List<decimal> skewed = [5m, 5m, 5m, 5m, 600m];
        Assert.Equal(5m, PercentileMath.At(skewed, 50));
        Assert.Equal(124m, PercentileMath.Mean(skewed));
        Assert.Equal(600m, PercentileMath.At(skewed, 90));
    }

    [Fact]
    public void APercentileOutsideOneToAHundred_IsRefused_RatherThanClampedQuietly()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PercentileMath.At(TenValues, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PercentileMath.At(TenValues, 101));
    }
}

/// <summary>
/// The pharmacy export maps (HIS-122). Until this task only Inventory had any, so a pharmacy list
/// asked for as CSV had no Arabic headers at all.
/// </summary>
public class TurnaroundAndWorkloadExportMapTests
{
    private static readonly ExportColumnMapRegistry Registry = new(PharmacyExportMaps.All());

    [Fact]
    public void EveryExportedPharmacyList_HasAMap_ThatCoversEveryScalarColumn()
    {
        var problems = new List<string>();

        foreach (var (path, rowType) in PharmacyExportMaps.ExportedRowTypes)
        {
            var map = Registry.For(rowType);

            if (map is null)
            {
                problems.Add($"{path}: no column map for {rowType.Name}");
                continue;
            }

            // Ids are deliberately excluded from the file; everything else must be in it, so a new
            // column on a DTO cannot fall out of the export silently.
            var expected = ExportColumnMap<object>.ScalarProperties(rowType)
                .Select(p => p.Name)
                .Where(name => !name.EndsWith("Id", StringComparison.Ordinal))
                .ToList();

            var missing = expected.Except(map.Columns.Select(c => c.Key)).ToList();

            if (missing.Count > 0)
                problems.Add($"{path}: {rowType.Name} map drops {string.Join(", ", missing)}");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EveryPharmacyHeader_IsLabelledInArabic_NotCopiedFromEnglish()
    {
        var problems = Registry.All
            .SelectMany(m => m.Columns.Select(c => (Row: m.RowType.Name, Column: c)))
            .Where(x => string.IsNullOrWhiteSpace(x.Column.Ar)
                        || string.IsNullOrWhiteSpace(x.Column.En)
                        || string.Equals(x.Column.Ar, x.Column.En, StringComparison.Ordinal))
            .Select(x => $"{x.Row}.{x.Column.Key}")
            .ToList();

        // A header copied from English is a missed translation wearing a translation's clothes.
        Assert.True(problems.Count == 0, "Unlabelled or untranslated: " + string.Join(", ", problems));
    }
}
