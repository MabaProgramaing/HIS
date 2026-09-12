using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ThreeWayMatch;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PurchaseInvoiceReferenceDto(
    Guid Id,
    Guid PurchaseOrderId,
    Guid? GoodsReceiptId,
    string? GoodsReceiptNumber,
    string SupplierInvoiceNumber,
    DateOnly InvoiceDate,
    decimal InvoicedQuantity,
    decimal InvoicedAmount,
    string? Currency,
    decimal QuantityTolerance,
    decimal PriceTolerance,
    InvoiceMatchStatus MatchStatus,
    string? Notes);

/// <summary>
/// One item's three-way comparison (spec §6.10, §32.2). Received and accepted are separate columns
/// on purpose: paying for goods that arrived but failed inspection is what the match exists to catch.
/// </summary>
public sealed record ThreeWayMatchLineDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal OrderedQuantity,
    decimal ReceivedQuantity,
    decimal AcceptedQuantity,
    decimal OrderedAmount,
    decimal AcceptedAmount,
    decimal QuantityVariance,
    decimal AmountVariance);

public sealed record ThreeWayMatchDto(
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    string SupplierName,
    string? SupplierArabicName,
    string? Currency,
    decimal TotalOrderedQuantity,
    decimal TotalReceivedQuantity,
    decimal TotalAcceptedQuantity,
    decimal TotalInvoicedQuantity,
    decimal TotalOrderedAmount,
    decimal TotalAcceptedAmount,
    decimal TotalInvoicedAmount,
    /// <summary>The order's discount and tax in money, so the comparison below can be read.</summary>
    decimal DiscountAmount,
    decimal TaxAmount,
    /// <summary>Accepted value with the order's discount and tax applied — what the supplier should invoice.</summary>
    decimal TotalAcceptedAmountWithTax,
    decimal QuantityVariance,
    decimal AmountVariance,
    bool HasVariance,
    IReadOnlyList<ThreeWayMatchLineDto> Lines,
    IReadOnlyList<PurchaseInvoiceReferenceDto> Invoices);

/// <summary>A purchase order with fully-inspected receipts, ready to be matched (spec §6.10).</summary>
public sealed record MatchingWorklistItemDto(
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    string SupplierName,
    string? SupplierArabicName,
    int ReadyReceiptCount,
    decimal AcceptedQuantity,
    decimal InvoicedQuantity,
    int InvoiceCount,
    bool HasVariance);

// ---- Capture invoice reference --------------------------------------------------------------

public sealed record CaptureInvoiceReferenceCommand(
    Guid PurchaseOrderId,
    string SupplierInvoiceNumber,
    DateOnly InvoiceDate,
    decimal InvoicedQuantity,
    decimal InvoicedAmount,
    Guid? GoodsReceiptId = null,
    string? Currency = null,
    decimal QuantityTolerance = 0m,
    decimal PriceTolerance = 0m,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:invoice-matching:write";

    public string EntityName => "PurchaseInvoiceReference";
}

/// <summary>
/// Records a supplier invoice against a purchase order and immediately evaluates the match
/// (spec §6.10). Inventory does not own accounts payable — no posting, approval, or payment state is
/// stored here; this is the reference and the matching data an AP layer consumes.
/// </summary>
public sealed class CaptureInvoiceReferenceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CaptureInvoiceReferenceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CaptureInvoiceReferenceCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => p.Id == request.PurchaseOrderId)
            .Select(p => new { p.Id, p.Currency })
            .FirstOrDefaultAsync(cancellationToken);

        if (purchaseOrder is null)
            return Result.Failure<Guid>(Error.NotFound("InvoiceReference.PurchaseOrderNotFound", $"Purchase order '{request.PurchaseOrderId}' was not found."));

        if (request.GoodsReceiptId is { } receiptId)
        {
            var receiptBelongsToOrder = await dbContext.GoodsReceipts.AsNoTracking()
                .AnyAsync(g => g.Id == receiptId && g.PurchaseOrderId == request.PurchaseOrderId, cancellationToken);

            if (!receiptBelongsToOrder)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "InvoiceReference.ReceiptNotOnOrder", "The specified goods receipt does not belong to this purchase order."));
            }
        }

        var invoiceNumber = request.SupplierInvoiceNumber.Trim();

        var duplicate = await dbContext.PurchaseInvoiceReferences.AsNoTracking()
            .AnyAsync(r => r.PurchaseOrderId == request.PurchaseOrderId && r.SupplierInvoiceNumber == invoiceNumber, cancellationToken);

        if (duplicate)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "InvoiceReference.Duplicate", "This supplier invoice has already been captured against this purchase order."));
        }

        PurchaseInvoiceReference reference;

        try
        {
            reference = PurchaseInvoiceReference.Create(
                request.PurchaseOrderId, invoiceNumber, request.InvoiceDate, request.InvoicedQuantity, request.InvoicedAmount,
                request.GoodsReceiptId, request.Currency ?? purchaseOrder.Currency,
                request.QuantityTolerance, request.PriceTolerance, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("InvoiceReference.Invalid", ex.Message));
        }

        var accepted = await ThreeWayMatchCalculator.AcceptedTotalsAsync(
            dbContext, request.PurchaseOrderId, request.GoodsReceiptId, cancellationToken);

        reference.ApplyMatch(accepted.Quantity, accepted.Value);

        await unitOfWork.Repository<PurchaseInvoiceReference>().AddAsync(reference, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reference.Id);
    }
}

// ---- Match calculation -------------------------------------------------------------------------

/// <summary>
/// Shared accepted-quantity/value arithmetic. "Accepted" is the inspected-and-cleared quantity, not
/// the received quantity — and where a receipt has not been inspected at all, its received quantity
/// is not yet claimable, so it contributes nothing.
/// </summary>
internal static class ThreeWayMatchCalculator
{
    internal sealed record AcceptedTotals(decimal Quantity, decimal Value);

    internal static async Task<AcceptedTotals> AcceptedTotalsAsync(
        IApplicationDbContext dbContext, Guid purchaseOrderId, Guid? goodsReceiptId, CancellationToken cancellationToken)
    {
        var lines = await AcceptedLinesAsync(dbContext, purchaseOrderId, goodsReceiptId, cancellationToken);

        return new AcceptedTotals(
            lines.Sum(l => l.AcceptedQuantity),
            lines.Sum(l => l.AcceptedQuantity * (l.UnitCost ?? 0m)));
    }

    /// <summary>
    /// The same totals for many orders at once, grouped in the database: inspection lines joined to
    /// their receipt lines and non-voided receipts, summed per purchase order. An order none of whose
    /// receipts was inspected has no row, which is the same "nothing claimable yet" as zero.
    /// </summary>
    internal static async Task<Dictionary<Guid, AcceptedTotals>> AcceptedTotalsByOrderAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<Guid> purchaseOrderIds, CancellationToken cancellationToken)
    {
        return await dbContext.QualityInspectionLines.AsNoTracking()
            .Join(dbContext.GoodsReceiptLines.AsNoTracking(), i => i.GoodsReceiptLineId, l => l.Id,
                (i, l) => new { l.GoodsReceiptId, i.AcceptedQuantity, l.UnitCost })
            .Join(dbContext.GoodsReceipts.AsNoTracking()
                    .Where(g => purchaseOrderIds.Contains(g.PurchaseOrderId) && g.Status != GoodsReceiptStatus.Voided),
                x => x.GoodsReceiptId, g => g.Id,
                (x, g) => new { g.PurchaseOrderId, x.AcceptedQuantity, x.UnitCost })
            .GroupBy(x => x.PurchaseOrderId)
            .Select(g => new
            {
                PurchaseOrderId = g.Key,
                Quantity = g.Sum(x => x.AcceptedQuantity),
                Value = g.Sum(x => x.AcceptedQuantity * (x.UnitCost ?? 0m)),
            })
            .ToDictionaryAsync(x => x.PurchaseOrderId, x => new AcceptedTotals(x.Quantity, x.Value), cancellationToken);
    }

    internal sealed record AcceptedLine(Guid ItemId, decimal ReceivedQuantity, decimal AcceptedQuantity, decimal? UnitCost);

    internal static async Task<List<AcceptedLine>> AcceptedLinesAsync(
        IApplicationDbContext dbContext, Guid purchaseOrderId, Guid? goodsReceiptId, CancellationToken cancellationToken)
    {
        var receiptQuery = dbContext.GoodsReceipts.AsNoTracking()
            .Where(g => g.PurchaseOrderId == purchaseOrderId && g.Status != GoodsReceiptStatus.Voided);

        if (goodsReceiptId is { } receiptId)
            receiptQuery = receiptQuery.Where(g => g.Id == receiptId);

        var receiptLines = await receiptQuery
            .SelectMany(g => g.Lines)
            .Select(l => new { l.Id, l.ItemId, l.Quantity, l.UnitCost })
            .ToListAsync(cancellationToken);

        if (receiptLines.Count == 0)
            return [];

        var receiptLineIds = receiptLines.Select(l => l.Id).ToList();

        var acceptedByLine = await dbContext.QualityInspectionLines.AsNoTracking()
            .Where(l => receiptLineIds.Contains(l.GoodsReceiptLineId))
            .Select(l => new { l.GoodsReceiptLineId, l.AcceptedQuantity })
            .ToDictionaryAsync(l => l.GoodsReceiptLineId, l => l.AcceptedQuantity, cancellationToken);

        return receiptLines
            .Select(l => new AcceptedLine(
                l.ItemId,
                l.Quantity,
                // An uninspected batch has accepted nothing yet — it is received, not claimable.
                acceptedByLine.GetValueOrDefault(l.Id, 0m),
                l.UnitCost))
            .ToList();
    }
}

// ---- Query: three-way match ---------------------------------------------------------------------

public sealed record GetThreeWayMatchQuery(Guid PurchaseOrderId) : IQuery<Result<ThreeWayMatchDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:invoice-matching:read";
}

public sealed class GetThreeWayMatchQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetThreeWayMatchQuery, Result<ThreeWayMatchDto>>
{
    public async Task<Result<ThreeWayMatchDto>> Handle(GetThreeWayMatchQuery request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => p.Id == request.PurchaseOrderId)
            .Select(p => new
            {
                p.Id,
                p.Number,
                p.SupplierId,
                p.Currency,
                p.TaxPercent,
                p.DiscountPercent,
                Lines = p.Lines.Select(l => new { l.ItemId, l.OrderedQuantity, l.UnitCost }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (purchaseOrder is null)
            return Result.Failure<ThreeWayMatchDto>(Error.NotFound("ThreeWayMatch.PurchaseOrderNotFound", $"Purchase order '{request.PurchaseOrderId}' was not found."));

        var supplier = await dbContext.Suppliers.AsNoTracking()
            .Where(s => s.Id == purchaseOrder.SupplierId)
            .Select(s => new { s.Name, s.ArabicName })
            .FirstAsync(cancellationToken);

        var acceptedLines = await ThreeWayMatchCalculator.AcceptedLinesAsync(
            dbContext, request.PurchaseOrderId, null, cancellationToken);

        var invoices = await dbContext.PurchaseInvoiceReferences.AsNoTracking()
            .Where(r => r.PurchaseOrderId == request.PurchaseOrderId)
            .Select(r => new
            {
                r.Id,
                r.PurchaseOrderId,
                r.GoodsReceiptId,
                r.SupplierInvoiceNumber,
                r.InvoiceDate,
                r.InvoicedQuantity,
                r.InvoicedAmount,
                r.Currency,
                r.QuantityTolerance,
                r.PriceTolerance,
                r.MatchStatus,
                r.Notes,
            })
            .ToListAsync(cancellationToken);

        var receiptNumbers = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(g => g.PurchaseOrderId == request.PurchaseOrderId)
            .Select(g => new { g.Id, g.Number })
            .ToDictionaryAsync(g => g.Id, g => g.Number, cancellationToken);

        var itemIds = purchaseOrder.Lines.Select(l => l.ItemId)
            .Concat(acceptedLines.Select(l => l.ItemId))
            .Distinct()
            .ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var orderedByItem = purchaseOrder.Lines
            .GroupBy(l => l.ItemId)
            .ToDictionary(g => g.Key, g => new { Quantity = g.Sum(l => l.OrderedQuantity), Amount = g.Sum(l => l.OrderedQuantity * (l.UnitCost ?? 0m)) });

        var acceptedByItem = acceptedLines
            .GroupBy(l => l.ItemId)
            .ToDictionary(g => g.Key, g => new
            {
                Received = g.Sum(l => l.ReceivedQuantity),
                Accepted = g.Sum(l => l.AcceptedQuantity),
                Amount = g.Sum(l => l.AcceptedQuantity * (l.UnitCost ?? 0m)),
            });

        var lineDtos = itemIds
            .Select(itemId =>
            {
                var ordered = orderedByItem.GetValueOrDefault(itemId);
                var accepted = acceptedByItem.GetValueOrDefault(itemId);

                var orderedQuantity = ordered?.Quantity ?? 0m;
                var orderedAmount = ordered?.Amount ?? 0m;
                var acceptedQuantity = accepted?.Accepted ?? 0m;
                var acceptedAmount = accepted?.Amount ?? 0m;

                return new ThreeWayMatchLineDto(
                    itemId, items[itemId].Code, items[itemId].Name, items[itemId].ArabicName,
                    orderedQuantity, accepted?.Received ?? 0m, acceptedQuantity,
                    orderedAmount, acceptedAmount,
                    acceptedQuantity - orderedQuantity, acceptedAmount - orderedAmount);
            })
            .OrderBy(l => l.ItemCode)
            .ToList();

        var invoiceDtos = invoices
            .Select(r => new PurchaseInvoiceReferenceDto(
                r.Id, r.PurchaseOrderId, r.GoodsReceiptId,
                r.GoodsReceiptId is { } gid ? receiptNumbers.GetValueOrDefault(gid) : null,
                r.SupplierInvoiceNumber, r.InvoiceDate, r.InvoicedQuantity, r.InvoicedAmount, r.Currency,
                r.QuantityTolerance, r.PriceTolerance, r.MatchStatus, r.Notes))
            .ToList();

        var totalAcceptedQuantity = lineDtos.Sum(l => l.AcceptedQuantity);
        var totalAcceptedAmount = lineDtos.Sum(l => l.AcceptedAmount);

        // The supplier invoices with the order's discount and tax applied; the accepted value above
        // is the bare sum of quantity x unit cost. Comparing those two directly reported a variance
        // exactly equal to the tax on every taxed order, so invoice matching flagged all of them and
        // the exception list meant nothing. Scale the accepted value the same way the order itself
        // does -- discount first, then tax -- and compare like with like.
        var discountPercent = purchaseOrder.DiscountPercent ?? 0m;
        var taxPercent = purchaseOrder.TaxPercent ?? 0m;
        var discountOnAccepted = Math.Round(totalAcceptedAmount * discountPercent / 100m, 4);
        var taxOnAccepted = Math.Round((totalAcceptedAmount - discountOnAccepted) * taxPercent / 100m, 4);
        var totalAcceptedAmountWithTax =
            Math.Round(totalAcceptedAmount - discountOnAccepted + taxOnAccepted, 4);
        var totalInvoicedQuantity = invoiceDtos.Sum(i => i.InvoicedQuantity);
        var totalInvoicedAmount = invoiceDtos.Sum(i => i.InvoicedAmount);

        return Result.Success(new ThreeWayMatchDto(
            purchaseOrder.Id,
            purchaseOrder.Number,
            supplier.Name,
            supplier.ArabicName,
            purchaseOrder.Currency,
            lineDtos.Sum(l => l.OrderedQuantity),
            lineDtos.Sum(l => l.ReceivedQuantity),
            totalAcceptedQuantity,
            totalInvoicedQuantity,
            lineDtos.Sum(l => l.OrderedAmount),
            totalAcceptedAmount,
            totalInvoicedAmount,
            discountOnAccepted,
            taxOnAccepted,
            totalAcceptedAmountWithTax,
            totalInvoicedQuantity - totalAcceptedQuantity,
            totalInvoicedAmount - totalAcceptedAmountWithTax,
            invoiceDtos.Any(i => i.MatchStatus is not (InvoiceMatchStatus.Matched or InvoiceMatchStatus.Unmatched)),
            lineDtos,
            invoiceDtos));
    }
}

// ---- Query: matching worklist --------------------------------------------------------------------

public sealed record GetMatchingWorklistQuery(bool VarianceOnly = false)
    : IQuery<Result<IReadOnlyList<MatchingWorklistItemDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:invoice-matching:read";
}

/// <summary>
/// Purchase orders whose receipts have cleared inspection and can therefore be matched (spec §6.10).
/// An order with nothing inspected is not on the list: there is no accepted quantity to match against.
/// </summary>
public sealed class GetMatchingWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetMatchingWorklistQuery, Result<IReadOnlyList<MatchingWorklistItemDto>>>
{
    public async Task<Result<IReadOnlyList<MatchingWorklistItemDto>>> Handle(
        GetMatchingWorklistQuery request, CancellationToken cancellationToken)
    {
        // One row per order with something inspected: the receipt count is grouped in the database,
        // and so are the invoice figures and the accepted totals -- three grouped queries instead of
        // every ready receipt and every invoice loaded, plus one accepted-total query per order.
        var readyByOrder = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(g => g.Status == GoodsReceiptStatus.Inspected)
            .GroupBy(g => g.PurchaseOrderId)
            .Select(g => new { PurchaseOrderId = g.Key, ReadyReceipts = g.Count() })
            .ToListAsync(cancellationToken);

        if (readyByOrder.Count == 0)
            return Result.Success<IReadOnlyList<MatchingWorklistItemDto>>([]);

        var purchaseOrderIds = readyByOrder.Select(r => r.PurchaseOrderId).ToList();

        var purchaseOrders = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => purchaseOrderIds.Contains(p.Id))
            .Select(p => new
            {
                p.Id,
                p.Number,
                SupplierName = dbContext.Suppliers.Where(s => s.Id == p.SupplierId).Select(s => s.Name).First(),
                SupplierArabicName = dbContext.Suppliers.Where(s => s.Id == p.SupplierId).Select(s => s.ArabicName).First(),
            })
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var invoicesByOrder = await dbContext.PurchaseInvoiceReferences.AsNoTracking()
            .Where(r => purchaseOrderIds.Contains(r.PurchaseOrderId))
            .GroupBy(r => r.PurchaseOrderId)
            .Select(g => new
            {
                PurchaseOrderId = g.Key,
                InvoicedQuantity = g.Sum(r => r.InvoicedQuantity),
                Count = g.Count(),
                WithVariance = g.Count(r => r.MatchStatus != InvoiceMatchStatus.Matched && r.MatchStatus != InvoiceMatchStatus.Unmatched),
            })
            .ToDictionaryAsync(x => x.PurchaseOrderId, cancellationToken);

        var acceptedByOrder = await ThreeWayMatchCalculator.AcceptedTotalsByOrderAsync(dbContext, purchaseOrderIds, cancellationToken);

        var results = new List<MatchingWorklistItemDto>();

        foreach (var ready in readyByOrder)
        {
            var purchaseOrder = purchaseOrders[ready.PurchaseOrderId];
            var orderInvoices = invoicesByOrder.GetValueOrDefault(ready.PurchaseOrderId);
            var hasVariance = orderInvoices?.WithVariance > 0;

            if (request.VarianceOnly && !hasVariance)
                continue;

            results.Add(new MatchingWorklistItemDto(
                ready.PurchaseOrderId,
                purchaseOrder.Number,
                purchaseOrder.SupplierName,
                purchaseOrder.SupplierArabicName,
                ready.ReadyReceipts,
                acceptedByOrder.GetValueOrDefault(ready.PurchaseOrderId)?.Quantity ?? 0m,
                orderInvoices?.InvoicedQuantity ?? 0m,
                orderInvoices?.Count ?? 0,
                hasVariance));
        }

        return Result.Success<IReadOnlyList<MatchingWorklistItemDto>>(
            results.OrderBy(r => r.PurchaseOrderNumber).ToList());
    }
}
