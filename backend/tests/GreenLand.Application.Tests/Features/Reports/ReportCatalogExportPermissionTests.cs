using System.Runtime.CompilerServices;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Features.Inventory.CycleCounts.Queries.ListCycleCounts;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.ListGoodsReceipts;
using GreenLand.Application.Features.Inventory.InventoryAdjustments;
using GreenLand.Application.Features.Inventory.Issues.Queries.GetIssuesList;
using GreenLand.Application.Features.Inventory.Items.Queries.ListItems;
using GreenLand.Application.Features.Inventory.Ledger.Queries.ListInventoryTransactions;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.ListPurchaseOrders;
using GreenLand.Application.Features.Inventory.Recalls;
using GreenLand.Application.Features.Reports;

namespace GreenLand.Application.Tests.Features.Reports;

/// <summary>
/// The hub advertises the permission the export actually enforces (HIS-227).
///
/// <para>
/// <b>The two gates.</b> <c>ReportCatalog</c> decides what a user <i>sees</i> —
/// <c>ListReportsQueryHandler</c> filters it with <c>HasPermission(r.PermissionCode)</c>. The query behind
/// <c>ExportPath</c> decides what a user can <i>get</i>, through its own <c>IRequirePermission</c>. Nothing
/// held the two together, and <b>four of the eight exports disagreed</b>.
/// </para>
///
/// <para>
/// <b>This was never a privilege escalation</b> — the query's own permission is authoritative and was always
/// enforced, so nobody could read data they were not entitled to. What it broke is the catalogue's usefulness
/// as an inventory: a user holding the query's code but not the descriptor's could export a report they never
/// saw listed, so an administrator reasoning from the hub about who can extract which data was wrong for half
/// the export surface.
/// </para>
///
/// <para>
/// <b>The direction of the fix is fixed:</b> a disagreement is closed by changing the descriptor to the
/// query's code, never by widening the query. Widening the query would turn a broken affordance into a real
/// disclosure.
/// </para>
/// </summary>
public class ReportCatalogExportPermissionTests
{
    /// <summary>
    /// Each export path and the query the controller behind it sends. Hard-coded on purpose: the route-to-query
    /// hop happens inside a controller action body (<c>sender.Send(new …Query(…))</c>), which no reflection can
    /// see, so the mapping is stated here with its evidence and
    /// <see cref="EveryExportPathInTheCatalogue_IsResolvedToItsQuery"/> refuses to let it fall behind.
    /// </summary>
    private static readonly Dictionary<string, Type> ExportQueries = new(StringComparer.Ordinal)
    {
        // InventoryLedgerController.cs:44
        ["/inventory/ledger/transactions"] = typeof(ListInventoryTransactionsQuery),
        // InventoryLedgerController.cs:66
        ["/inventory/ledger/issues"] = typeof(GetIssuesListQuery),
        // ItemsController.cs:44
        ["/inventory/items"] = typeof(ListItemsQuery),
        // PurchaseOrdersController.cs:50
        ["/inventory/purchase-orders"] = typeof(ListPurchaseOrdersQuery),
        // GoodsReceiptsController.cs:46
        ["/inventory/goods-receipts"] = typeof(ListGoodsReceiptsQuery),
        // CycleCountsController.cs:47
        ["/inventory/cycle-counts"] = typeof(ListCycleCountsQuery),
        // InventoryAdjustmentsController.cs:30
        ["/inventory/adjustments"] = typeof(ListInventoryAdjustmentsQuery),
        // RecallsController.cs:49 -- the bare list, NOT GetRecallSummaryQuery, which answers /recalls/summary.
        ["/inventory/recalls"] = typeof(ListProductRecallsQuery),
    };

    [Fact]
    public void EveryExportedReport_AdvertisesThePermissionItsQueryEnforces()
    {
        var mismatches = Exports()
            .Select(d => (d.Key, d.ExportPath, Advertised: d.PermissionCode, Enforced: EnforcedBy(ExportQueries[d.ExportPath!])))
            .Where(x => x.Advertised != x.Enforced)
            .Select(x => $"{x.Key} ({x.ExportPath}): catalogue says {x.Advertised}, {ExportQueries[x.ExportPath!].Name} enforces {x.Enforced}")
            .ToList();

        Assert.True(
            mismatches.Count == 0,
            $"The hub advertises a permission the export does not enforce:{Environment.NewLine}"
            + string.Join(Environment.NewLine, mismatches));
    }

    [Fact]
    public void EveryExportPathInTheCatalogue_IsResolvedToItsQuery()
    {
        // A new ExportPath fails here until somebody opens the controller and says which query it reaches.
        // Without this, the test above would silently stop covering it.
        var inCatalogue = Exports().Select(d => d.ExportPath!).OrderBy(p => p, StringComparer.Ordinal);

        Assert.Equal(ExportQueries.Keys.OrderBy(p => p, StringComparer.Ordinal), inCatalogue);
    }

    [Fact]
    public void TheExportSurfaceIsEightDescriptors_OfFortyThreeReports()
    {
        // The unit this guard covers is descriptors with a non-null ExportPath, not reports: the other 35
        // have no export to disagree with. The ten EMR worklist/board descriptors are view-and-print only,
        // which is why the export count did not move when they were added.
        Assert.Equal(8, Exports().Count);
        Assert.Equal(43, ReportCatalog.All.Count);
    }

    private static List<ReportDescriptorDto> Exports() =>
        ReportCatalog.All.Where(d => d.ExportPath is not null).ToList();

    /// <summary>
    /// The code a query demands, read off an uninitialized instance — the same technique
    /// <c>DemandedPermissionCodeSeedingTests</c> uses, and safe for the same reason: every
    /// <c>PermissionCode</c> in this codebase returns a literal rather than anything derived from arguments.
    /// </summary>
    private static string EnforcedBy(Type queryType) =>
        ((IRequirePermission)RuntimeHelpers.GetUninitializedObject(queryType)).PermissionCode;
}
