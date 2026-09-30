using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Asns;

// ---- DTOs --------------------------------------------------------------------------------------

public sealed record AsnLineDto(
    Guid Id,
    Guid PurchaseOrderLineId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal AnnouncedQuantity,
    string? Sscc,
    string? LotNumber,
    DateOnly? ExpiryDate);

public sealed record AsnDto(
    Guid Id,
    string Number,
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    Guid SupplierId,
    string SupplierName,
    Guid WarehouseId,
    string WarehouseName,
    string Status,
    DateOnly ExpectedArrivalDate,
    string? CarrierReference,
    string? SupplierReference,
    string? Notes,
    DateTimeOffset? AnnouncedAt,
    Guid? GoodsReceiptId,
    string? GoodsReceiptNumber,
    DateTimeOffset? ReceivedAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<AsnLineDto> Lines);

public sealed record AsnSummaryDto(
    Guid Id,
    string Number,
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    Guid SupplierId,
    string SupplierName,
    Guid WarehouseId,
    string WarehouseName,
    string Status,
    DateOnly ExpectedArrivalDate,
    string? CarrierReference,
    int LineCount,
    decimal TotalAnnouncedQuantity,
    Guid? GoodsReceiptId,
    DateTimeOffset CreatedAt);

// ---- Create ------------------------------------------------------------------------------------

public sealed record CreateAsnLineInput(
    Guid PurchaseOrderLineId,
    decimal AnnouncedQuantity,
    string? Sscc = null,
    string? LotNumber = null,
    DateOnly? ExpiryDate = null);

public sealed record CreateAsnCommand(
    Guid PurchaseOrderId,
    DateOnly ExpectedArrivalDate,
    string? CarrierReference = null,
    string? SupplierReference = null,
    string? Notes = null,
    IReadOnlyList<CreateAsnLineInput>? Lines = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:asn:write";

    public string EntityName => "AdvanceShippingNotice";

    public Guid DocumentId => PurchaseOrderId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;
}

public sealed class CreateAsnCommandValidator : AbstractValidator<CreateAsnCommand>
{
    public CreateAsnCommandValidator()
    {
        RuleFor(x => x.PurchaseOrderId).NotEmpty();
        RuleFor(x => x.CarrierReference).MaximumLength(64);
        RuleFor(x => x.SupplierReference).MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleForEach(x => x.Lines).SetValidator(new AsnLineInputValidator());
    }
}

public sealed class AsnLineInputValidator : AbstractValidator<CreateAsnLineInput>
{
    public AsnLineInputValidator()
    {
        RuleFor(x => x.PurchaseOrderLineId).NotEmpty();
        RuleFor(x => x.AnnouncedQuantity).GreaterThan(0);
        RuleFor(x => x.Sscc)
            .Must(s => Gs1CheckDigit.IsValid(s) && s!.Trim().Length == 18)
            .WithMessage("An SSCC is 18 digits ending in a valid GS1 check digit.")
            .When(x => !string.IsNullOrWhiteSpace(x.Sscc));
        RuleFor(x => x.LotNumber).MaximumLength(64);
    }
}

/// <summary>
/// Opens a notice against a purchase order. The supplier and warehouse are the order's — a shipment
/// cannot be announced from someone else or to somewhere else — and the number is drawn from the
/// warehouse's facility sequence, so two sites do not share one counter.
/// </summary>
public sealed class CreateAsnCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateAsnCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAsnCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders.AsNoTracking()
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PurchaseOrderId, cancellationToken);

        if (purchaseOrder is null)
            return Result.Failure<Guid>(Error.NotFound("Asn.PurchaseOrderNotFound", $"Purchase order '{request.PurchaseOrderId}' was not found."));

        // Only an order the supplier has actually been given can have a shipment announced against it.
        if (purchaseOrder.Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Submitted
            or PurchaseOrderStatus.PendingExternalApproval or PurchaseOrderStatus.Cancelled)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Asn.PurchaseOrderNotOpen", $"A shipment cannot be announced against a purchase order in {purchaseOrder.Status} status."));
        }

        var facilityId = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == purchaseOrder.WarehouseId)
            .Select(w => w.FacilityId)
            .FirstOrDefaultAsync(cancellationToken);

        var number = await documentNumberGenerator.GenerateAsync("ASN", facilityId, cancellationToken);

        var asn = AdvanceShippingNotice.Create(
            _ => number,
            purchaseOrder.Id,
            purchaseOrder.SupplierId,
            purchaseOrder.WarehouseId,
            facilityId,
            request.ExpectedArrivalDate,
            request.CarrierReference,
            request.SupplierReference,
            request.Notes);

        var lineError = AsnLines.AddAll(asn, purchaseOrder, request.Lines ?? []);

        if (lineError is not null)
            return Result.Failure<Guid>(lineError);

        await unitOfWork.Repository<AdvanceShippingNotice>().AddAsync(asn, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(asn.Id);
    }
}

// ---- Add a line --------------------------------------------------------------------------------

public sealed record AddAsnLineCommand(
    Guid Id,
    Guid PurchaseOrderLineId,
    decimal AnnouncedQuantity,
    string? Sscc = null,
    string? LotNumber = null,
    DateOnly? ExpiryDate = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:asn:write";

    public string EntityName => "AdvanceShippingNotice";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.AdvanceShippingNotice;
}

public sealed class AddAsnLineCommandValidator : AbstractValidator<AddAsnLineCommand>
{
    public AddAsnLineCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.PurchaseOrderLineId).NotEmpty();
        RuleFor(x => x.AnnouncedQuantity).GreaterThan(0);
        RuleFor(x => x.Sscc)
            .Must(s => Gs1CheckDigit.IsValid(s) && s!.Trim().Length == 18)
            .WithMessage("An SSCC is 18 digits ending in a valid GS1 check digit.")
            .When(x => !string.IsNullOrWhiteSpace(x.Sscc));
        RuleFor(x => x.LotNumber).MaximumLength(64);
    }
}

public sealed class AddAsnLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddAsnLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddAsnLineCommand request, CancellationToken cancellationToken)
    {
        var asn = await dbContext.AdvanceShippingNotices
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (asn is null)
            return Result.Failure<Guid>(Error.NotFound("Asn.NotFound", $"Shipping notice '{request.Id}' was not found."));

        var purchaseOrder = await dbContext.PurchaseOrders.AsNoTracking()
            .Include(p => p.Lines)
            .FirstAsync(p => p.Id == asn.PurchaseOrderId, cancellationToken);

        var lineError = AsnLines.AddAll(asn, purchaseOrder,
            [new CreateAsnLineInput(request.PurchaseOrderLineId, request.AnnouncedQuantity, request.Sscc, request.LotNumber, request.ExpiryDate)]);

        if (lineError is not null)
            return Result.Failure<Guid>(lineError);

        var added = asn.Lines.Last();

        // The notice already exists and is tracked, and the line carries an Id assigned in the
        // entity, so EF infers Modified and the insert becomes an UPDATE of a row that was never
        // written. Naming the set states the intent (HIS-104).
        dbContext.AdvanceShippingNoticeLines.Add(added);

        unitOfWork.Repository<AdvanceShippingNotice>().Update(asn);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(added.Id);
    }
}

// ---- Remove a line -----------------------------------------------------------------------------

public sealed record RemoveAsnLineCommand(Guid Id, Guid LineId) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:asn:write";

    public string EntityName => "AdvanceShippingNotice";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.AdvanceShippingNotice;
}

public sealed class RemoveAsnLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RemoveAsnLineCommand, Result>
{
    public async Task<Result> Handle(RemoveAsnLineCommand request, CancellationToken cancellationToken)
    {
        var asn = await dbContext.AdvanceShippingNotices
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (asn is null)
            return Result.Failure(Error.NotFound("Asn.NotFound", $"Shipping notice '{request.Id}' was not found."));

        try
        {
            asn.RemoveLine(request.LineId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Asn.NotEditable", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.NotFound("Asn.LineNotFound", ex.Message));
        }

        unitOfWork.Repository<AdvanceShippingNotice>().Update(asn);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Announce ----------------------------------------------------------------------------------

public sealed record AnnounceAsnCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:asn:write";

    public string EntityName => "AdvanceShippingNotice";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.AdvanceShippingNotice;
}

/// <summary>
/// Commits the notice. This is where the lines are held against the order: every line must name a
/// line on that order, and the announced quantity must fit in what is still outstanding on it —
/// what was ordered, less what has been received, less what other open notices already claim. A
/// supplier who announces more than they can deliver against the order has a paperwork problem
/// that is cheaper to find here than on the dock.
/// </summary>
public sealed class AnnounceAsnCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AnnounceAsnCommand, Result>
{
    public async Task<Result> Handle(AnnounceAsnCommand request, CancellationToken cancellationToken)
    {
        var asn = await dbContext.AdvanceShippingNotices
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (asn is null)
            return Result.Failure(Error.NotFound("Asn.NotFound", $"Shipping notice '{request.Id}' was not found."));

        if (asn.Status != AdvanceShippingNoticeStatus.Draft)
            return Result.Failure(Error.Conflict("Asn.NotDraft", $"Cannot announce a shipping notice in {asn.Status} status."));

        if (asn.Lines.Count == 0)
            return Result.Failure(Error.Validation("Asn.NoLines", "A shipping notice needs at least one line before it can be announced."));

        var purchaseOrder = await dbContext.PurchaseOrders.AsNoTracking()
            .Include(p => p.Lines)
            .FirstAsync(p => p.Id == asn.PurchaseOrderId, cancellationToken);

        var outstandingError = await AsnLines.CheckOutstandingAsync(dbContext, asn, purchaseOrder, cancellationToken);

        if (outstandingError is not null)
            return Result.Failure(outstandingError);

        try
        {
            asn.Announce(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Asn.NotDraft", ex.Message));
        }

        unitOfWork.Repository<AdvanceShippingNotice>().Update(asn);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Cancel ------------------------------------------------------------------------------------

public sealed record CancelAsnCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:asn:write";

    public string EntityName => "AdvanceShippingNotice";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.AdvanceShippingNotice;
}

/// <summary>Marks the shipment as not coming. Nothing on the purchase order changes — a notice never committed anything there.</summary>
public sealed class CancelAsnCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CancelAsnCommand, Result>
{
    public async Task<Result> Handle(CancelAsnCommand request, CancellationToken cancellationToken)
    {
        var asn = await dbContext.AdvanceShippingNotices.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (asn is null)
            return Result.Failure(Error.NotFound("Asn.NotFound", $"Shipping notice '{request.Id}' was not found."));

        try
        {
            asn.Cancel(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Asn.NotCancellable", ex.Message));
        }

        unitOfWork.Repository<AdvanceShippingNotice>().Update(asn);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Receive: raise a goods receipt from the notice --------------------------------------------

public sealed record CreateGoodsReceiptFromAsnCommand(
    Guid Id,
    string? DeliveryNoteNumber = null,
    Guid? ReceivingLocationId = null,
    PackageCondition PackageCondition = PackageCondition.Intact,
    string? PackageConditionNote = null,
    decimal? RecordedTemperatureCelsius = null,
    bool? ColdChainIntact = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:asn:receive";

    public string EntityName => "AdvanceShippingNotice";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.AdvanceShippingNotice;
}

/// <summary>
/// Raises the goods receipt from what was announced, so the dock starts from the shipment rather
/// than the order, and links the two.
///
/// The receipt is created by the ordinary receipt handler, invoked directly rather than dispatched:
/// dispatching a command from inside a command would open a second transaction on the same
/// connection, which the provider refuses. Direct invocation keeps one unit of work, one
/// transaction, and every rule the receipt handler already enforces — line-belongs-to-order,
/// lot-and-expiry-required, over-receipt tolerance, PendingInspection posting under the
/// concurrency lock — without a second copy of any of it here.
/// </summary>
public sealed class CreateGoodsReceiptFromAsnCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IRequestHandler<CreateGoodsReceiptCommand, Result<Guid>> createGoodsReceipt)
    : IRequestHandler<CreateGoodsReceiptFromAsnCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateGoodsReceiptFromAsnCommand request, CancellationToken cancellationToken)
    {
        var asn = await dbContext.AdvanceShippingNotices
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (asn is null)
            return Result.Failure<Guid>(Error.NotFound("Asn.NotFound", $"Shipping notice '{request.Id}' was not found."));

        if (asn.Status != AdvanceShippingNoticeStatus.Announced)
            return Result.Failure<Guid>(Error.Conflict("Asn.NotAnnounced", $"Cannot receive against a shipping notice in {asn.Status} status."));

        var lines = asn.Lines
            .Select(l => new CreateGoodsReceiptLineInput(
                l.PurchaseOrderLineId,
                Quantity: l.AnnouncedQuantity,
                LotNumber: l.LotNumber,
                ExpiryDate: l.ExpiryDate))
            .ToList();

        var receipt = await createGoodsReceipt.Handle(
            new CreateGoodsReceiptCommand(
                asn.PurchaseOrderId,
                ReferenceNumber: asn.Number,
                Lines: lines,
                DeliveryNoteNumber: request.DeliveryNoteNumber ?? asn.SupplierReference,
                ReceivingLocationId: request.ReceivingLocationId,
                PackageCondition: request.PackageCondition,
                PackageConditionNote: request.PackageConditionNote,
                RecordedTemperatureCelsius: request.RecordedTemperatureCelsius,
                ColdChainIntact: request.ColdChainIntact,
                Notes: request.Notes),
            cancellationToken);

        if (receipt.IsFailure)
            return receipt;

        var goodsReceipt = await dbContext.GoodsReceipts.FirstAsync(g => g.Id == receipt.Value, cancellationToken);
        goodsReceipt.LinkAdvanceShippingNotice(asn.Id);

        asn.MarkReceived(goodsReceipt.Id, dateTimeProvider.UtcNow);

        unitOfWork.Repository<GoodsReceipt>().Update(goodsReceipt);
        unitOfWork.Repository<AdvanceShippingNotice>().Update(asn);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(goodsReceipt.Id);
    }
}

// ---- Queries -----------------------------------------------------------------------------------

public sealed record ListAsnsQuery(
    Guid? PurchaseOrderId = null,
    Guid? SupplierId = null,
    Guid? WarehouseId = null,
    AdvanceShippingNoticeStatus? Status = null,
    string? Search = null) : IQuery<Result<IReadOnlyList<AsnSummaryDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:asn:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListAsnsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAsnsQuery, Result<IReadOnlyList<AsnSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<AsnSummaryDto>>> Handle(ListAsnsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AdvanceShippingNotices.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, a => a.WarehouseId);

        if (request.PurchaseOrderId is { } purchaseOrderId)
            query = query.Where(a => a.PurchaseOrderId == purchaseOrderId);

        if (request.SupplierId is { } supplierId)
            query = query.Where(a => a.SupplierId == supplierId);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(a => a.WarehouseId == warehouseId);

        if (request.Status is { } status)
            query = query.Where(a => a.Status == status);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToUpperInvariant();
            query = query.Where(a =>
                a.Number.ToUpper().Contains(search)
                || (a.CarrierReference != null && a.CarrierReference.ToUpper().Contains(search))
                || (a.SupplierReference != null && a.SupplierReference.ToUpper().Contains(search)));
        }

        // Newest first by Id: ids are version-7 GUIDs, so this is creation order, and it translates on
        // the SQLite test fixture where ordering by a DateTimeOffset does not.
        var rows = await query
            .OrderByDescending(a => a.Id)
            .Select(a => new
            {
                a.Id, a.Number, a.PurchaseOrderId, a.SupplierId, a.WarehouseId, a.Status,
                a.ExpectedArrivalDate, a.CarrierReference, a.GoodsReceiptId, a.CreatedAt,
                LineCount = a.Lines.Count,
                TotalAnnouncedQuantity = a.Lines.Sum(l => l.AnnouncedQuantity),
                PurchaseOrderNumber = dbContext.PurchaseOrders.Where(p => p.Id == a.PurchaseOrderId).Select(p => p.Number).FirstOrDefault() ?? string.Empty,
                SupplierName = dbContext.Suppliers.Where(s => s.Id == a.SupplierId).Select(s => s.Name).FirstOrDefault() ?? string.Empty,
                WarehouseName = dbContext.Warehouses.Where(w => w.Id == a.WarehouseId).Select(w => w.Name).FirstOrDefault() ?? string.Empty,
            })
            .ToListAsync(cancellationToken);

        IReadOnlyList<AsnSummaryDto> result = rows
            .Select(a => new AsnSummaryDto(
                a.Id, a.Number, a.PurchaseOrderId, a.PurchaseOrderNumber, a.SupplierId, a.SupplierName,
                a.WarehouseId, a.WarehouseName, a.Status.ToString(), a.ExpectedArrivalDate, a.CarrierReference,
                a.LineCount, a.TotalAnnouncedQuantity, a.GoodsReceiptId, a.CreatedAt))
            .ToList();

        return Result.Success(result);
    }
}

public sealed record GetAsnQuery(Guid Id) : IQuery<Result<AsnDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:asn:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetAsnQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAsnQuery, Result<AsnDto>>
{
    public async Task<Result<AsnDto>> Handle(GetAsnQuery request, CancellationToken cancellationToken)
    {
        var asn = await dbContext.AdvanceShippingNotices.AsNoTracking()
            .InFacility(dbContext, request.FacilityId, a => a.WarehouseId)
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (asn is null)
            return Result.Failure<AsnDto>(Error.NotFound("Asn.NotFound", $"Shipping notice '{request.Id}' was not found."));

        var purchaseOrderNumber = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => p.Id == asn.PurchaseOrderId).Select(p => p.Number).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var supplierName = await dbContext.Suppliers.AsNoTracking()
            .Where(s => s.Id == asn.SupplierId).Select(s => s.Name).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var warehouseName = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == asn.WarehouseId).Select(w => w.Name).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var goodsReceiptNumber = asn.GoodsReceiptId is { } receiptId
            ? await dbContext.GoodsReceipts.AsNoTracking().Where(g => g.Id == receiptId).Select(g => g.Number).FirstOrDefaultAsync(cancellationToken)
            : null;

        var itemIds = asn.Lines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var lines = asn.Lines
            .Select(l =>
            {
                items.TryGetValue(l.ItemId, out var item);

                return new AsnLineDto(
                    l.Id, l.PurchaseOrderLineId, l.ItemId, item?.Code ?? string.Empty, item?.Name ?? string.Empty, item?.ArabicName,
                    l.AnnouncedQuantity, l.Sscc, l.LotNumber, l.ExpiryDate);
            })
            .ToList();

        return Result.Success(new AsnDto(
            asn.Id, asn.Number, asn.PurchaseOrderId, purchaseOrderNumber, asn.SupplierId, supplierName,
            asn.WarehouseId, warehouseName, asn.Status.ToString(), asn.ExpectedArrivalDate,
            asn.CarrierReference, asn.SupplierReference, asn.Notes, asn.AnnouncedAt,
            asn.GoodsReceiptId, goodsReceiptNumber, asn.ReceivedAt, asn.CancelledAt, asn.CreatedAt, lines));
    }
}

// ---- Shared line rules -------------------------------------------------------------------------

/// <summary>
/// The rules a line has to satisfy against its purchase order, in one place so creating with lines,
/// adding a line later and announcing cannot disagree about them.
/// </summary>
internal static class AsnLines
{
    /// <summary>Adds each input to the notice, refusing any that does not belong to the order.</summary>
    public static Error? AddAll(AdvanceShippingNotice asn, PurchaseOrder purchaseOrder, IReadOnlyList<CreateAsnLineInput> inputs)
    {
        var orderLines = purchaseOrder.Lines.ToDictionary(l => l.Id);

        foreach (var input in inputs)
        {
            if (!orderLines.TryGetValue(input.PurchaseOrderLineId, out var orderLine))
                return Error.Validation("Asn.InvalidLine", "One or more lines do not belong to the shipping notice's purchase order.");

            try
            {
                asn.AddLine(input.PurchaseOrderLineId, orderLine.ItemId, input.AnnouncedQuantity, input.Sscc, input.LotNumber, input.ExpiryDate);
            }
            catch (InvalidOperationException ex)
            {
                return Error.Conflict("Asn.NotEditable", ex.Message);
            }
            catch (ArgumentException ex)
            {
                return Error.Validation("Asn.InvalidLine", ex.Message);
            }
        }

        return null;
    }

    /// <summary>
    /// Whether what this notice announces, per order line, fits in what is still outstanding: the
    /// line's remaining receivable quantity less what other open notices on the same line already
    /// claim. Two suppliers' trucks cannot both be carrying the last hundred units.
    /// </summary>
    public static async Task<Error?> CheckOutstandingAsync(
        IApplicationDbContext dbContext, AdvanceShippingNotice asn, PurchaseOrder purchaseOrder, CancellationToken cancellationToken)
    {
        var orderLines = purchaseOrder.Lines.ToDictionary(l => l.Id);
        var orderLineIds = orderLines.Keys.ToList();

        var otherOpenNotices = await dbContext.AdvanceShippingNotices.AsNoTracking()
            .Where(a => a.PurchaseOrderId == purchaseOrder.Id && a.Id != asn.Id && a.Status == AdvanceShippingNoticeStatus.Announced)
            .SelectMany(a => a.Lines)
            .Where(l => orderLineIds.Contains(l.PurchaseOrderLineId))
            .Select(l => new { l.PurchaseOrderLineId, l.AnnouncedQuantity })
            .ToListAsync(cancellationToken);

        var alreadyAnnounced = otherOpenNotices
            .GroupBy(l => l.PurchaseOrderLineId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.AnnouncedQuantity));

        var itemIds = asn.Lines.Select(l => l.ItemId).Distinct().ToList();

        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code })
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        foreach (var group in asn.Lines.GroupBy(l => l.PurchaseOrderLineId))
        {
            if (!orderLines.TryGetValue(group.Key, out var orderLine))
                return Error.Validation("Asn.InvalidLine", "One or more lines do not belong to the shipping notice's purchase order.");

            var announcedHere = group.Sum(l => l.AnnouncedQuantity);
            var outstanding = orderLine.RemainingQuantity - alreadyAnnounced.GetValueOrDefault(group.Key, 0m);

            if (announcedHere > outstanding)
            {
                itemCodes.TryGetValue(orderLine.ItemId, out var code);

                return Error.Validation(
                    "Asn.ExceedsOutstanding",
                    $"{code ?? orderLine.ItemId.ToString()}: announcing {announcedHere} but only {Math.Max(outstanding, 0m)} is still outstanding on the order.");
            }
        }

        return null;
    }
}
