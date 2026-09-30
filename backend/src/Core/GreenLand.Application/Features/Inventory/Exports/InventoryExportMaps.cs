using GreenLand.Application.Common.Export;
using GreenLand.Application.Features.Inventory.Asns;
using GreenLand.Application.Features.Inventory.CycleCounts.DTOs;
using GreenLand.Application.Features.Inventory.DepartmentRequisitions;
using GreenLand.Application.Features.Inventory.Disposals;
using GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;
using GreenLand.Application.Features.Inventory.InventoryAdjustments;
using GreenLand.Application.Features.Inventory.Issues.DTOs;
using GreenLand.Application.Features.Inventory.Items.DTOs;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;
using GreenLand.Application.Features.Inventory.Manufacturers;
using GreenLand.Application.Features.Inventory.PurchaseOrders.DTOs;
using GreenLand.Application.Features.Inventory.PurchaseRequisitions;
using GreenLand.Application.Features.Inventory.Recalls;
using GreenLand.Application.Features.Inventory.Returns;
using GreenLand.Application.Features.Inventory.Rfqs;
using GreenLand.Application.Features.Inventory.StockTransfers;
using GreenLand.Application.Features.Inventory.SupplierReturns;
using GreenLand.Application.Features.Inventory.Suppliers.DTOs;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;

namespace GreenLand.Application.Features.Inventory.Exports;

/// <summary>
/// The column maps for every inventory list the UI exports (HIS-051, closed by HIS-069): one per row
/// DTO, reflected from the DTO so the columns are the page's in the page's order, with every header
/// labelled in <see cref="ExportLabels"/>. <c>ExportedRowTypes</c> is the list the guard test walks:
/// a list the UI exports whose DTO is not here fails that test.
/// </summary>
public static class InventoryExportMaps
{
    /// <summary>Every row type a his-inventory list exports with <c>?format=csv</c>, by the endpoint the page calls.</summary>
    public static readonly IReadOnlyDictionary<string, Type> ExportedRowTypes = new Dictionary<string, Type>
    {
        ["/inventory/adjustments"] = typeof(InventoryAdjustmentSummaryDto),
        ["/inventory/asns"] = typeof(AsnSummaryDto),
        ["/inventory/cycle-counts"] = typeof(CycleCountSummaryDto),
        ["/inventory/department-requisitions"] = typeof(DepartmentRequisitionSummaryDto),
        ["/inventory/disposals"] = typeof(DisposalRequestDto),
        ["/inventory/goods-receipts"] = typeof(GoodsReceiptSummaryDto),
        ["/inventory/items"] = typeof(ItemDto),
        ["/inventory/ledger/issues"] = typeof(IssueLineDto),
        ["/inventory/ledger/transactions"] = typeof(InventoryTransactionDto),
        ["/inventory/manufacturers"] = typeof(ManufacturerDto),
        ["/inventory/purchase-orders"] = typeof(PurchaseOrderSummaryDto),
        ["/inventory/recalls"] = typeof(ProductRecallDto),
        ["/inventory/requisitions"] = typeof(PurchaseRequisitionSummaryDto),
        ["/inventory/returns"] = typeof(ReturnTransactionDto),
        ["/inventory/rfqs"] = typeof(RfqSummaryDto),
        ["/inventory/stock-transfers"] = typeof(StockTransferSummaryDto),
        ["/inventory/supplier-returns"] = typeof(SupplierReturnSummaryDto),
        ["/inventory/suppliers"] = typeof(SupplierDto),
        ["/inventory/warehouse-transfers"] = typeof(WarehouseTransferSummaryDto),
    };

    public static IEnumerable<IExportColumnMap> All()
    {
        yield return ExportColumnMap<InventoryAdjustmentSummaryDto>.Reflect();
        yield return ExportColumnMap<AsnSummaryDto>.Reflect();
        yield return ExportColumnMap<CycleCountSummaryDto>.Reflect();
        yield return ExportColumnMap<DepartmentRequisitionSummaryDto>.Reflect();
        yield return ExportColumnMap<DisposalRequestDto>.Reflect();
        yield return ExportColumnMap<GoodsReceiptSummaryDto>.Reflect();
        yield return ExportColumnMap<ItemDto>.Reflect();
        yield return ExportColumnMap<IssueLineDto>.Reflect();
        yield return ExportColumnMap<InventoryTransactionDto>.Reflect();
        yield return ExportColumnMap<ManufacturerDto>.Reflect();
        yield return ExportColumnMap<PurchaseOrderSummaryDto>.Reflect();
        yield return ExportColumnMap<ProductRecallDto>.Reflect();
        yield return ExportColumnMap<PurchaseRequisitionSummaryDto>.Reflect();
        yield return ExportColumnMap<ReturnTransactionDto>.Reflect();
        yield return ExportColumnMap<RfqSummaryDto>.Reflect();
        yield return ExportColumnMap<StockTransferSummaryDto>.Reflect();
        yield return ExportColumnMap<SupplierReturnSummaryDto>.Reflect();
        yield return ExportColumnMap<SupplierDto>.Reflect();
        yield return ExportColumnMap<WarehouseTransferSummaryDto>.Reflect();
    }
}
