using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PatientConsumption;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>Where in the chain a node sits (spec §12.3, §29).</summary>
public enum TraceNodeKind
{
    Supplier = 1,
    PurchaseOrder = 2,
    GoodsReceipt = 3,
    QualityInspection = 4,
    StockLot = 5,
    Movement = 6,
    Consumption = 7,
    SupplierReturn = 8,
}

/// <summary>
/// One step in a batch's history. Deliberately flat with a timestamp rather than a nested tree: the
/// question a recall actually asks is "in what order did this happen and who ended up with it", which
/// a timeline answers directly.
/// </summary>
public sealed record TraceNodeDto(
    TraceNodeKind Kind,
    Guid EntityId,
    string Label,
    string? Reference,
    DateTimeOffset OccurredAt,
    decimal? Quantity,
    string? Detail,
    /// <summary>True for nodes upstream of the batch (how it arrived), false for downstream (where it went).</summary>
    bool IsBackward);

public sealed record TraceChainDto(
    Guid? StockLotId,
    string? LotNumber,
    Guid? ItemId,
    string? ItemCode,
    string? ItemName,
    DateOnly? ExpiryDate,
    bool IsRecallBlocked,
    int AffectedPatientCount,
    IReadOnlyList<TraceNodeDto> Backward,
    IReadOnlyList<TraceNodeDto> Forward);

// ---- Query ------------------------------------------------------------------------------------

/// <summary>
/// Traces a batch in both directions (spec §12.3, §29). Exactly one identifier is expected; lot is
/// the usual entry point because that is what a recall notice names.
/// </summary>
public sealed record GetTraceChainQuery(
    Guid? StockLotId = null,
    string? LotNumber = null,
    Guid? StockSerialId = null,
    Guid? PatientId = null) : IQuery<Result<TraceChainDto>>, IRequirePermission
{
    /// <summary>
    /// Gated on the patient-consumption permission rather than plain ledger read: a trace chain ends
    /// at patient identifiers, so it carries the same authorization weight as the consumption report
    /// (spec §41).
    /// </summary>
    public string PermissionCode => "inventory:patient-consumption:read";
}

/// <summary>
/// Answers both directions of the traceability question (spec §12.3):
///
/// <list type="bullet">
/// <item><b>Backward</b> — where did this batch come from? Supplier, purchase order, goods receipt,
/// quality inspection.</item>
/// <item><b>Forward</b> — where did it go? Movements between stores, consumption by patients and
/// procedures, returns to the supplier.</item>
/// </list>
///
/// Both are built from the ledger and the documents that reference the lot, so the chain reflects
/// what actually happened rather than what was planned.
/// </summary>
public sealed class GetTraceChainQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTraceChainQuery, Result<TraceChainDto>>
{
    public async Task<Result<TraceChainDto>> Handle(GetTraceChainQuery request, CancellationToken cancellationToken)
    {
        var lotId = await ResolveLotAsync(request, cancellationToken);

        if (lotId is null)
        {
            return Result.Failure<TraceChainDto>(Error.NotFound(
                "TraceChain.NotFound", "No batch matched the given lot, serial, or patient."));
        }

        var lot = await dbContext.StockLots.AsNoTracking()
            .Where(l => l.Id == lotId)
            .Select(l => new
            {
                l.Id,
                l.ItemId,
                l.LotNumber,
                l.ExpiryDate,
                l.IsRecallBlocked,
                l.SupplierId,
                l.ReceivedViaGoodsReceiptId,
                l.CreatedAt,
            })
            .FirstAsync(cancellationToken);

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == lot.ItemId)
            .Select(i => new { i.Code, i.Name })
            .FirstOrDefaultAsync(cancellationToken);

        var backward = await BuildBackwardAsync(lot.SupplierId, lot.ReceivedViaGoodsReceiptId, lot.Id, lot.CreatedAt, cancellationToken);
        var forward = await BuildForwardAsync(lot.Id, cancellationToken);

        var affectedPatients = await dbContext.PatientConsumptions.AsNoTracking()
            .Where(c => c.StockLotId == lot.Id && c.PatientId != null && c.Status == PatientConsumptionStatus.Recorded)
            .Select(c => c.PatientId)
            .Distinct()
            .CountAsync(cancellationToken);

        return Result.Success(new TraceChainDto(
            lot.Id, lot.LotNumber, lot.ItemId, item?.Code, item?.Name, lot.ExpiryDate, lot.IsRecallBlocked,
            affectedPatients,
            // Ordered in memory: SQLite cannot ORDER BY a DateTimeOffset, and a single batch's history
            // is a bounded set.
            backward.OrderBy(n => n.OccurredAt).ToList(),
            forward.OrderBy(n => n.OccurredAt).ToList()));
    }

    /// <summary>Resolves whichever identifier the caller supplied down to a single lot.</summary>
    private async Task<Guid?> ResolveLotAsync(GetTraceChainQuery request, CancellationToken cancellationToken)
    {
        if (request.StockLotId is { } explicitLot)
            return explicitLot;

        if (!string.IsNullOrWhiteSpace(request.LotNumber))
        {
            var trimmed = request.LotNumber.Trim();

            return await dbContext.StockLots.AsNoTracking()
                .Where(l => l.LotNumber == trimmed)
                .Select(l => (Guid?)l.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (request.StockSerialId is { } serialId)
        {
            return await dbContext.StockSerials.AsNoTracking()
                .Where(s => s.Id == serialId)
                .Select(s => s.StockLotId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (request.PatientId is { } patientId)
        {
            // A patient may have received several batches; the most recent is the useful entry point.
            var consumptions = await dbContext.PatientConsumptions.AsNoTracking()
                .Where(c => c.PatientId == patientId && c.StockLotId != null)
                .Select(c => new { c.StockLotId, c.ConsumedAt })
                .ToListAsync(cancellationToken);

            return consumptions
                .OrderByDescending(c => c.ConsumedAt)
                .Select(c => c.StockLotId)
                .FirstOrDefault();
        }

        return null;
    }

    /// <summary>How the batch arrived: supplier, order, receipt, inspection.</summary>
    private async Task<List<TraceNodeDto>> BuildBackwardAsync(
        Guid? supplierId, Guid? goodsReceiptId, Guid lotId, DateTimeOffset lotCreatedAt, CancellationToken cancellationToken)
    {
        var nodes = new List<TraceNodeDto>();

        if (supplierId is { } sid)
        {
            var supplier = await dbContext.Suppliers.AsNoTracking()
                .Where(s => s.Id == sid)
                .Select(s => new { s.Id, s.Code, s.Name, s.CreatedAt })
                .FirstOrDefaultAsync(cancellationToken);

            if (supplier is not null)
            {
                nodes.Add(new TraceNodeDto(
                    TraceNodeKind.Supplier, supplier.Id, supplier.Name, supplier.Code,
                    lotCreatedAt, null, null, IsBackward: true));
            }
        }

        if (goodsReceiptId is { } grnId)
        {
            var receipt = await dbContext.GoodsReceipts.AsNoTracking()
                .Where(g => g.Id == grnId)
                .Select(g => new { g.Id, g.Number, g.PurchaseOrderId, g.ReceivedAt, g.DeliveryNoteNumber })
                .FirstOrDefaultAsync(cancellationToken);

            if (receipt is not null)
            {
                var purchaseOrder = await dbContext.PurchaseOrders.AsNoTracking()
                    .Where(p => p.Id == receipt.PurchaseOrderId)
                    .Select(p => new { p.Id, p.Number, p.CreatedAt })
                    .FirstOrDefaultAsync(cancellationToken);

                if (purchaseOrder is not null)
                {
                    nodes.Add(new TraceNodeDto(
                        TraceNodeKind.PurchaseOrder, purchaseOrder.Id, purchaseOrder.Number, purchaseOrder.Number,
                        purchaseOrder.CreatedAt, null, null, IsBackward: true));
                }

                nodes.Add(new TraceNodeDto(
                    TraceNodeKind.GoodsReceipt, receipt.Id, receipt.Number, receipt.DeliveryNoteNumber,
                    receipt.ReceivedAt, null, null, IsBackward: true));

                var inspections = await dbContext.QualityInspections.AsNoTracking()
                    .Where(q => q.GoodsReceiptId == grnId)
                    .Select(q => new
                    {
                        q.Id,
                        q.Number,
                        q.InspectedAt,
                        Accepted = q.Lines.Sum(l => l.AcceptedQuantity),
                        Rejected = q.Lines.Sum(l => l.RejectedQuantity),
                    })
                    .ToListAsync(cancellationToken);

                foreach (var inspection in inspections)
                {
                    nodes.Add(new TraceNodeDto(
                        TraceNodeKind.QualityInspection, inspection.Id, inspection.Number, null,
                        inspection.InspectedAt, inspection.Accepted,
                        $"Accepted {inspection.Accepted}, rejected {inspection.Rejected}", IsBackward: true));
                }
            }
        }

        nodes.Add(new TraceNodeDto(
            TraceNodeKind.StockLot, lotId, "Batch created", null, lotCreatedAt, null, null, IsBackward: true));

        return nodes;
    }

    /// <summary>Where the batch went: movements, patients, returns.</summary>
    private async Task<List<TraceNodeDto>> BuildForwardAsync(Guid lotId, CancellationToken cancellationToken)
    {
        var nodes = new List<TraceNodeDto>();

        var movements = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.StockLotId == lotId)
            .Select(t => new
            {
                t.Id,
                t.Type,
                t.Quantity,
                t.WarehouseId,
                t.DestinationWarehouseId,
                t.ReferenceNumber,
                t.ReasonCode,
                t.StockStatus,
                t.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var warehouseIds = movements
            .SelectMany(m => new[] { m.WarehouseId, m.DestinationWarehouseId ?? Guid.Empty })
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name })
            .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

        foreach (var movement in movements)
        {
            var warehouseName = warehouses.GetValueOrDefault(movement.WarehouseId, "—");

            var detail = movement.DestinationWarehouseId is { } destinationId
                ? $"{warehouseName} → {warehouses.GetValueOrDefault(destinationId, "—")} ({movement.StockStatus})"
                : $"{warehouseName} ({movement.StockStatus})";

            nodes.Add(new TraceNodeDto(
                TraceNodeKind.Movement, movement.Id, movement.Type.ToString(),
                movement.ReferenceNumber ?? movement.ReasonCode,
                movement.CreatedAt, movement.Quantity, detail, IsBackward: false));
        }

        var consumptions = await dbContext.PatientConsumptions.AsNoTracking()
            .Where(c => c.StockLotId == lotId)
            .Select(c => new
            {
                c.Id,
                c.Quantity,
                c.ConsumedAt,
                c.PatientId,
                c.ProcedureId,
                c.Source,
                c.Status,
            })
            .ToListAsync(cancellationToken);

        foreach (var consumption in consumptions)
        {
            // Patient identifier only -- the chain proves who received the batch without importing
            // any clinical content (spec §41).
            var detail = consumption.Status == PatientConsumptionStatus.Reversed
                ? $"{consumption.Source} (reversed)"
                : consumption.Source.ToString();

            nodes.Add(new TraceNodeDto(
                TraceNodeKind.Consumption, consumption.Id,
                consumption.PatientId is { } p ? $"Patient {p}" : "Consumption",
                consumption.ProcedureId?.ToString(),
                consumption.ConsumedAt, consumption.Quantity, detail, IsBackward: false));
        }

        var returns = await dbContext.SupplierReturnLines.AsNoTracking()
            .Where(l => l.StockLotId == lotId)
            .Select(l => new { l.Id, l.SupplierReturnId, l.Quantity, l.CreatedAt })
            .ToListAsync(cancellationToken);

        if (returns.Count > 0)
        {
            var returnIds = returns.Select(r => r.SupplierReturnId).Distinct().ToList();

            var returnHeaders = await dbContext.SupplierReturns.AsNoTracking()
                .Where(r => returnIds.Contains(r.Id))
                .Select(r => new { r.Id, r.Number, r.Reason })
                .ToDictionaryAsync(r => r.Id, cancellationToken);

            foreach (var line in returns)
            {
                var header = returnHeaders.GetValueOrDefault(line.SupplierReturnId);

                nodes.Add(new TraceNodeDto(
                    TraceNodeKind.SupplierReturn, line.SupplierReturnId, header?.Number ?? "Return", null,
                    line.CreatedAt, line.Quantity, header?.Reason.ToString(), IsBackward: false));
            }
        }

        return nodes;
    }
}
