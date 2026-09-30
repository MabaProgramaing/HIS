using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.FixedAssets;

/// <summary>What depreciating an asset for the next period comes to, or why it cannot be worked out.</summary>
public sealed record DepreciationAmount(decimal Amount, string? Problem)
{
    public static DepreciationAmount Of(decimal amount) => new(amount, null);

    public static DepreciationAmount Cannot(string problem) => new(0m, problem);
}

/// <summary>
/// The depreciation for the next period under each method (spec §38), as a pure function of the asset and its history so
/// the run, the preview on the asset list and the tests all agree.
///
/// Whatever the method, the charge never takes the asset below its residual value: it is capped at what is left to depreciate
/// after depreciation already run and any impairment. The declining-balance methods switch to straight-line over the
/// remaining months once that is larger, the usual practice, so the asset reaches its residual value by the end of its life
/// instead of tailing off forever.
/// </summary>
public static class DepreciationCalculator
{
    /// <param name="periodsRun">How many periods have already been depreciated.</param>
    /// <param name="unitsThisPeriod">Units used in the period; required for units-of-production.</param>
    /// <param name="unitsUsedSoFar">Units already depreciated in earlier periods.</param>
    public static DepreciationAmount Next(
        FixedAsset asset, decimal accumulatedDepreciation, decimal accumulatedImpairment, int periodsRun,
        decimal? unitsThisPeriod = null, decimal unitsUsedSoFar = 0m)
    {
        var remainingDepreciable = asset.AcquisitionCost - asset.ResidualValue - accumulatedDepreciation - accumulatedImpairment;

        if (remainingDepreciable <= 0)
            return DepreciationAmount.Of(0m);

        decimal amount;

        switch (asset.DepreciationMethod)
        {
            case DepreciationMethod.StraightLine:
                amount = asset.MonthlyDepreciationAmount;
                break;

            case DepreciationMethod.DecliningBalance:
            case DepreciationMethod.DoubleDecliningBalance:
                var bookValue = asset.AcquisitionCost - accumulatedDepreciation - accumulatedImpairment;
                var factor = asset.DepreciationMethod.DecliningFactor()!.Value;
                var declining = bookValue * factor / asset.UsefulLifeMonths;
                var monthsLeft = Math.Max(1, asset.UsefulLifeMonths - periodsRun);

                amount = Math.Max(declining, remainingDepreciable / monthsLeft);
                break;

            case DepreciationMethod.UnitsOfProduction:
                if (unitsThisPeriod is not > 0)
                    return DepreciationAmount.Cannot("Units-of-production depreciation needs the units used in the period.");

                var total = asset.TotalExpectedUnits!.Value;

                if (unitsUsedSoFar + unitsThisPeriod.Value > total)
                {
                    return DepreciationAmount.Cannot(
                        $"{unitsUsedSoFar + unitsThisPeriod.Value:0.####} units would exceed the {total:0.####} the asset was expected to produce.");
                }

                amount = (asset.AcquisitionCost - asset.ResidualValue) * unitsThisPeriod.Value / total;
                break;

            default:
                return DepreciationAmount.Cannot("Unknown depreciation method.");
        }

        return DepreciationAmount.Of(Math.Round(Math.Min(amount, remainingDepreciable), 4));
    }
}
