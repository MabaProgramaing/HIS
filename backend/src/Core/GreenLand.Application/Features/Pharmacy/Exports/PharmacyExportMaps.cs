using GreenLand.Application.Common.Export;
using GreenLand.Application.Features.Pharmacy.Analytics;

namespace GreenLand.Application.Features.Pharmacy.Exports;

/// <summary>
/// The column maps for the pharmacy lists the UI exports (HIS-122, on HIS-051's machinery).
///
/// <para>
/// Until now only Inventory had maps, so a pharmacy list asked for as CSV came back with whatever
/// the serializer chose and no Arabic headers at all. These are reflected from the row DTO, so the
/// file's columns are the page's columns in the page's order, and
/// <c>ExportColumnMapGuardTests</c> fails if a new column on a DTO has no label — which is what
/// stops a column falling out of the file silently.
/// </para>
/// </summary>
public static class PharmacyExportMaps
{
    /// <summary>Every row type a his-pharmacy list exports with <c>?format=csv</c>, by the endpoint the page calls.</summary>
    public static readonly IReadOnlyDictionary<string, Type> ExportedRowTypes = new Dictionary<string, Type>
    {
        ["/pharmacy/analytics/turnaround/percentiles"] = typeof(TurnaroundStepDto),
        ["/pharmacy/analytics/workload"] = typeof(WorkloadRowDto),
        ["/pharmacy/analytics/consumption/by"] = typeof(ConsumptionGroupRowDto),
    };

    public static IEnumerable<IExportColumnMap> All()
    {
        // The ids are excluded: a spreadsheet reader works from names and codes, and a column of
        // GUIDs is noise they have to scroll past on every row.
        yield return ExportColumnMap<TurnaroundStepDto>.Reflect();
        yield return ExportColumnMap<WorkloadRowDto>.Reflect(null, nameof(WorkloadRowDto.PharmacyLocationId), nameof(WorkloadRowDto.UserId));
        yield return ExportColumnMap<ConsumptionGroupRowDto>.Reflect(null, nameof(ConsumptionGroupRowDto.GroupId));
    }
}
