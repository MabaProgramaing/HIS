using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Consignment;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record ConsignmentAgreementLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal UnitPrice,
    string CurrencyCode,
    decimal? TargetQuantity,
    decimal? ReorderPoint,
    decimal QuantityOnShelf);

public sealed record ConsignmentAgreementDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string SupplierName,
    string? SupplierArabicName,
    Guid WarehouseId,
    string WarehouseName,
    string? WarehouseArabicName,
    ConsignmentModel Model,
    ConsignmentAgreementStatus Status,
    string? ExternalReference,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    int? SettlementDays,
    string? Notes,
    int LineCount,
    DateTimeOffset CreatedAt);

public sealed record ConsignmentConsumptionDto(
    Guid Id,
    Guid ConsignmentAgreementId,
    string AgreementNumber,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseName,
    Guid? StockLotId,
    string? LotNumber,
    decimal Quantity,
    decimal UnitPrice,
    string CurrencyCode,
    decimal TotalValue,
    ConsumedConsignmentStatus Status,
    DateTimeOffset ConsumedAt,
    string? SupplierInvoiceReference,
    DateTimeOffset? SettledAt,
    string? DisputeReason);

/// <summary>
/// What the supplier should top up, for a vendor-managed agreement. Purely advisory — the hospital
/// does not raise the order, so this is a report the supplier acts on, not a command.
/// </summary>
public sealed record ConsignmentReplenishmentDto(
    Guid ConsignmentAgreementId,
    string AgreementNumber,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    decimal QuantityOnShelf,
    decimal? ReorderPoint,
    decimal? TargetQuantity,
    decimal SuggestedQuantity);

// ---- Create agreement ------------------------------------------------------------------------

public sealed record CreateConsignmentAgreementCommand(
    Guid SupplierId,
    Guid WarehouseId,
    ConsignmentModel Model,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo = null,
    string? ExternalReference = null,
    int? SettlementDays = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:consignment:write";

    public string EntityName => "ConsignmentAgreement";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

public sealed class CreateConsignmentAgreementCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateConsignmentAgreementCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateConsignmentAgreementCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Suppliers.AsNoTracking().AnyAsync(s => s.Id == request.SupplierId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Consignment.InvalidSupplier", "The specified supplier does not exist."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Consignment.InvalidWarehouse", "The specified warehouse does not exist."));

        var number = await documentNumberGenerator.GenerateAsync("CSG", cancellationToken);

        ConsignmentAgreement agreement;

        try
        {
            agreement = ConsignmentAgreement.Create(
                _ => number, request.SupplierId, request.WarehouseId, request.Model,
                request.EffectiveFrom, request.EffectiveTo, request.ExternalReference,
                request.SettlementDays, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Consignment.Invalid", ex.Message));
        }

        await unitOfWork.Repository<ConsignmentAgreement>().AddAsync(agreement, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(agreement.Id);
    }
}

// ---- Agreement lines -------------------------------------------------------------------------

public sealed record AddConsignmentLineCommand(
    Guid AgreementId,
    Guid ItemId,
    decimal UnitPrice,
    string CurrencyCode,
    decimal? TargetQuantity = null,
    decimal? ReorderPoint = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:consignment:write";

    public string EntityName => "ConsignmentAgreement";

    public Guid DocumentId => AgreementId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ConsignmentAgreement;
}

public sealed class AddConsignmentLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddConsignmentLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddConsignmentLineCommand request, CancellationToken cancellationToken)
    {
        var agreement = await dbContext.ConsignmentAgreements
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.AgreementId, cancellationToken);

        if (agreement is null)
            return Result.Failure<Guid>(Error.NotFound("Consignment.NotFound", $"Agreement '{request.AgreementId}' was not found."));

        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Consignment.InvalidItem", "The specified item does not exist."));

        ConsignmentAgreementLine line;

        try
        {
            line = agreement.AddLine(
                request.ItemId, request.UnitPrice, request.CurrencyCode, request.TargetQuantity, request.ReorderPoint);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("Consignment.CannotAddLine", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Consignment.InvalidLine", ex.Message));
        }

        // Registered explicitly: a child added into the aggregate's field-backed collection is
        // otherwise tracked as Modified, and SaveChanges UPDATEs a row that was never inserted.
        dbContext.ConsignmentAgreementLines.Add(line);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(line.Id);
    }
}

public sealed record RemoveConsignmentLineCommand(Guid AgreementId, Guid LineId)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:consignment:write";

    public string EntityName => "ConsignmentAgreement";

    public string? EntityId => AgreementId.ToString();

    public Guid DocumentId => AgreementId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ConsignmentAgreement;
}

public sealed class RemoveConsignmentLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RemoveConsignmentLineCommand, Result>
{
    public async Task<Result> Handle(RemoveConsignmentLineCommand request, CancellationToken cancellationToken)
    {
        var agreement = await dbContext.ConsignmentAgreements
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.AgreementId, cancellationToken);

        if (agreement is null)
            return Result.Failure(Error.NotFound("Consignment.NotFound", $"Agreement '{request.AgreementId}' was not found."));

        var line = agreement.Lines.FirstOrDefault(l => l.Id == request.LineId);
        if (line is null)
            return Result.Failure(Error.NotFound("Consignment.LineNotFound", "That line is not on the agreement."));

        try
        {
            agreement.RemoveLine(request.LineId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Consignment.CannotRemoveLine", ex.Message));
        }

        dbContext.ConsignmentAgreementLines.Remove(line);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Lifecycle -------------------------------------------------------------------------------

public sealed record ActivateConsignmentAgreementCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:consignment:write";

    public string EntityName => "ConsignmentAgreement";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ConsignmentAgreement;
}

public sealed class ActivateConsignmentAgreementCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ActivateConsignmentAgreementCommand, Result>
{
    public async Task<Result> Handle(ActivateConsignmentAgreementCommand request, CancellationToken cancellationToken)
    {
        var agreement = await dbContext.ConsignmentAgreements
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (agreement is null)
            return Result.Failure(Error.NotFound("Consignment.NotFound", $"Agreement '{request.Id}' was not found."));

        try
        {
            agreement.Activate(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Consignment.CannotActivate", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record SuspendConsignmentAgreementCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:consignment:write";

    public string EntityName => "ConsignmentAgreement";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ConsignmentAgreement;
}

public sealed class SuspendConsignmentAgreementCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SuspendConsignmentAgreementCommand, Result>
{
    public async Task<Result> Handle(SuspendConsignmentAgreementCommand request, CancellationToken cancellationToken)
    {
        var agreement = await dbContext.ConsignmentAgreements.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (agreement is null)
            return Result.Failure(Error.NotFound("Consignment.NotFound", $"Agreement '{request.Id}' was not found."));

        try
        {
            agreement.Suspend();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Consignment.CannotSuspend", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record TerminateConsignmentAgreementCommand(Guid Id, string? Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:consignment:write";

    public string EntityName => "ConsignmentAgreement";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ConsignmentAgreement;
}

/// <summary>
/// Ends the arrangement. Refuses while consigned stock of this agreement is still on the shelf —
/// terminating the paperwork does not settle the supplier's goods, and leaving orphaned consigned
/// batches behind means stock nobody can account for.
/// </summary>
public sealed class TerminateConsignmentAgreementCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<TerminateConsignmentAgreementCommand, Result>
{
    public async Task<Result> Handle(TerminateConsignmentAgreementCommand request, CancellationToken cancellationToken)
    {
        var agreement = await dbContext.ConsignmentAgreements.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (agreement is null)
            return Result.Failure(Error.NotFound("Consignment.NotFound", $"Agreement '{request.Id}' was not found."));

        var remaining = await ConsignedStockQuery.OnShelfAsync(dbContext, request.Id, cancellationToken);
        if (remaining > 0)
        {
            return Result.Failure(Error.Conflict(
                "Consignment.StockStillOnShelf",
                $"{remaining} of the supplier's stock is still on the shelf; settle or return it before terminating."));
        }

        try
        {
            agreement.Terminate(dateTimeProvider.UtcNow, request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Consignment.CannotTerminate", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Receiving consigned stock ---------------------------------------------------------------

public sealed record MarkLotConsignedCommand(Guid StockLotId, Guid AgreementId)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:consignment:write";

    public string EntityName => "StockLot";

    public string? EntityId => StockLotId.ToString();

    public Guid DocumentId => AgreementId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ConsignmentAgreement;
}

/// <summary>
/// Marks a received batch as the supplier's property (spec §22). Applied to the lot rather than to a
/// balance row because a batch arrives whole under one agreement, and because ownership must survive
/// the stock moving between statuses and locations.
/// </summary>
public sealed class MarkLotConsignedCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<MarkLotConsignedCommand, Result>
{
    public async Task<Result> Handle(MarkLotConsignedCommand request, CancellationToken cancellationToken)
    {
        var agreement = await dbContext.ConsignmentAgreements
            .Include(a => a.Lines)
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.AgreementId, cancellationToken);

        if (agreement is null)
            return Result.Failure(Error.NotFound("Consignment.NotFound", $"Agreement '{request.AgreementId}' was not found."));

        if (agreement.Status != ConsignmentAgreementStatus.Active)
            return Result.Failure(Error.Conflict("Consignment.NotActive", $"Cannot consign stock under an agreement in {agreement.Status} status."));

        // The status check above is not enough, and this is the whole of HIS-211. An agreement past its
        // EffectiveTo stays Active for ever: ConsignmentAgreementStatus.Expired exists but NOTHING WRITES
        // IT -- its only two occurrences in the codebase are reads in AddLine and RemoveLine, and there is
        // no Expire() transition at all, since Activate accepts only Draft or Suspended. So without a date
        // bound here, supplier-owned stock is accepted onto the hospital's shelves under a contract that
        // has ended, which is the one thing this entity exists to get right.
        //
        // AcceptsDeliveriesOn is the correct predicate and it was already written -- Status == Active and
        // the date inside the term -- with ZERO callers in src or tests. This is its first production one.
        // Deliberately NOT reimplemented here: a second copy of the rule is how the two answers drift.
        //
        // Both checks are kept, in this order, because they say different things to the caller. A suspended
        // agreement and an expired one are different problems with different remedies, and folding them
        // into one message would tell a storekeeper only that the answer is no.
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        if (!agreement.AcceptsDeliveriesOn(today))
        {
            var term = agreement.EffectiveTo is { } endsOn
                ? $"{agreement.EffectiveFrom:yyyy-MM-dd} to {endsOn:yyyy-MM-dd}"
                : $"{agreement.EffectiveFrom:yyyy-MM-dd} onwards";

            return Result.Failure(Error.Conflict(
                "Consignment.OutsideTerm",
                $"Agreement '{agreement.Number}' does not accept deliveries on {today:yyyy-MM-dd}: its term runs {term}."));
        }

        var lot = await dbContext.StockLots.FirstOrDefaultAsync(l => l.Id == request.StockLotId, cancellationToken);
        if (lot is null)
            return Result.Failure(Error.NotFound("Consignment.LotNotFound", $"Stock lot '{request.StockLotId}' was not found."));

        if (!agreement.Lines.Any(l => l.ItemId == lot.ItemId))
            return Result.Failure(Error.Validation("Consignment.ItemNotOnAgreement", "That item is not covered by this agreement."));

        lot.MarkConsigned(request.AgreementId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Consumption: where ownership transfers --------------------------------------------------

public sealed record RecordConsignmentConsumptionCommand(
    Guid StockLotId,
    decimal Quantity,
    Guid WarehouseId,
    Guid? SourceTransactionId = null,
    bool TakeOwnershipOfLot = false) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:consignment:consume";

    public string EntityName => "ConsignmentConsumption";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Records that consigned stock was used, transferring ownership and creating the payable (spec §22).
///
/// The price is <b>frozen from the agreement at this moment</b> rather than looked up later. Agreement
/// prices change, and re-deriving the price at invoicing time would silently re-bill history at
/// today's rate — the hospital consumed a unit at last quarter's price and that is what it owes.
///
/// <c>TakeOwnershipOfLot</c> clears the lot's consignment marker, which is right when the batch is
/// bought outright but wrong for a partial draw: the remainder of the batch is still the supplier's.
/// </summary>
public sealed class RecordConsignmentConsumptionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordConsignmentConsumptionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordConsignmentConsumptionCommand request, CancellationToken cancellationToken)
    {
        var lot = await dbContext.StockLots.FirstOrDefaultAsync(l => l.Id == request.StockLotId, cancellationToken);

        if (lot is null)
            return Result.Failure<Guid>(Error.NotFound("Consignment.LotNotFound", $"Stock lot '{request.StockLotId}' was not found."));

        if (lot.ConsignmentAgreementId is not { } agreementId)
            return Result.Failure<Guid>(Error.Validation("Consignment.LotNotConsigned", "That batch is not consigned; nothing to settle."));

        var line = await dbContext.ConsignmentAgreementLines.AsNoTracking()
            .FirstOrDefaultAsync(l => l.ConsignmentAgreementId == agreementId && l.ItemId == lot.ItemId, cancellationToken);

        if (line is null)
            return Result.Failure<Guid>(Error.Validation("Consignment.ItemNotOnAgreement", "That item is not priced on the agreement."));

        ConsignmentConsumption consumption;

        try
        {
            consumption = ConsignmentConsumption.Create(
                agreementId, lot.ItemId, request.WarehouseId, request.Quantity,
                line.UnitPrice, line.CurrencyCode, dateTimeProvider.UtcNow,
                lot.Id, lot.LotNumber, request.SourceTransactionId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Consignment.InvalidConsumption", ex.Message));
        }

        if (request.TakeOwnershipOfLot)
            lot.TakeOwnership();

        await unitOfWork.Repository<ConsignmentConsumption>().AddAsync(consumption, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(consumption.Id);
    }
}

// ---- Settlement ------------------------------------------------------------------------------

public sealed record InvoiceConsignmentConsumptionCommand(Guid Id, string SupplierInvoiceReference)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:consignment:settle";

    public string EntityName => "ConsignmentConsumption";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ConsignmentConsumption;
}

public sealed class InvoiceConsignmentConsumptionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<InvoiceConsignmentConsumptionCommand, Result>
{
    public async Task<Result> Handle(InvoiceConsignmentConsumptionCommand request, CancellationToken cancellationToken)
    {
        var consumption = await dbContext.ConsignmentConsumptions.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (consumption is null)
            return Result.Failure(Error.NotFound("Consignment.ConsumptionNotFound", $"Consumption '{request.Id}' was not found."));

        try
        {
            consumption.MarkInvoiced(request.SupplierInvoiceReference);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Consignment.CannotInvoice", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Consignment.InvalidInvoice", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record SettleConsignmentConsumptionCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:consignment:settle";

    public string EntityName => "ConsignmentConsumption";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ConsignmentConsumption;
}

public sealed class SettleConsignmentConsumptionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SettleConsignmentConsumptionCommand, Result>
{
    public async Task<Result> Handle(SettleConsignmentConsumptionCommand request, CancellationToken cancellationToken)
    {
        var consumption = await dbContext.ConsignmentConsumptions.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (consumption is null)
            return Result.Failure(Error.NotFound("Consignment.ConsumptionNotFound", $"Consumption '{request.Id}' was not found."));

        try
        {
            consumption.MarkSettled(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Consignment.CannotSettle", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record DisputeConsignmentConsumptionCommand(Guid Id, string Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:consignment:settle";

    public string EntityName => "ConsignmentConsumption";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ConsignmentConsumption;
}

public sealed class DisputeConsignmentConsumptionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DisputeConsignmentConsumptionCommand, Result>
{
    public async Task<Result> Handle(DisputeConsignmentConsumptionCommand request, CancellationToken cancellationToken)
    {
        var consumption = await dbContext.ConsignmentConsumptions.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (consumption is null)
            return Result.Failure(Error.NotFound("Consignment.ConsumptionNotFound", $"Consumption '{request.Id}' was not found."));

        try
        {
            consumption.Dispute(request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Consignment.CannotDispute", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Consignment.InvalidDispute", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

public sealed record GetConsignmentAgreementByIdQuery(Guid Id)
    : IQuery<Result<ConsignmentAgreementDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:consignment:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetConsignmentAgreementByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetConsignmentAgreementByIdQuery, Result<ConsignmentAgreementDto>>
{
    public async Task<Result<ConsignmentAgreementDto>> Handle(
        GetConsignmentAgreementByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await ConsignmentProjection
            .Project(dbContext, dbContext.ConsignmentAgreements.AsNoTracking().Where(a => a.Id == request.Id).InFacility(dbContext, request.FacilityId, a => a.WarehouseId))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ConsignmentAgreementDto>(Error.NotFound("Consignment.NotFound", $"Agreement '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}

public sealed record ListConsignmentAgreementsQuery(
    string? Search = null,
    Guid? AfterId = null,
    int PageSize = 20,
    ConsignmentAgreementStatus? Status = null,
    ConsignmentModel? Model = null,
    Guid? SupplierId = null,
    Guid? WarehouseId = null) : IQuery<Result<CursorPagedResult<ConsignmentAgreementDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:consignment:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListConsignmentAgreementsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListConsignmentAgreementsQuery, Result<CursorPagedResult<ConsignmentAgreementDto>>>
{
    public async Task<Result<CursorPagedResult<ConsignmentAgreementDto>>> Handle(
        ListConsignmentAgreementsQuery request, CancellationToken cancellationToken)
    {
        var filtered = dbContext.ConsignmentAgreements.AsNoTracking();
        filtered = filtered.InFacility(dbContext, request.FacilityId, a => a.WarehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            filtered = filtered.Where(a => a.Number.Contains(search)
                                           || (a.ExternalReference != null && a.ExternalReference.Contains(search)));
        }

        if (request.Status is { } status)
            filtered = filtered.Where(a => a.Status == status);

        if (request.Model is { } model)
            filtered = filtered.Where(a => a.Model == model);

        if (request.SupplierId is { } supplierId)
            filtered = filtered.Where(a => a.SupplierId == supplierId);

        if (request.WarehouseId is { } warehouseId)
            filtered = filtered.Where(a => a.WarehouseId == warehouseId);

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await filtered.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            filtered = filtered.Where(a => a.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;
        var page = filtered.OrderByDescending(a => a.Id).Take(pageSize + 1);

        var rows = await ConsignmentProjection.Project(dbContext, page).ToListAsync(cancellationToken);

        var hasMore = rows.Count > pageSize;
        var pageRows = hasMore ? rows.Take(pageSize).ToList() : rows;
        var nextCursor = hasMore ? pageRows[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ConsignmentAgreementDto>(pageRows, nextCursor, totalCount));
    }
}

public sealed record GetConsignmentAgreementLinesQuery(Guid AgreementId)
    : IQuery<Result<IReadOnlyList<ConsignmentAgreementLineDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:consignment:read";
}

/// <summary>
/// The agreement's items with what is actually on the shelf against each — the view that answers
/// "how much of the supplier's stock are we holding", which is the number both sides care about.
/// </summary>
public sealed class GetConsignmentAgreementLinesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetConsignmentAgreementLinesQuery, Result<IReadOnlyList<ConsignmentAgreementLineDto>>>
{
    public async Task<Result<IReadOnlyList<ConsignmentAgreementLineDto>>> Handle(
        GetConsignmentAgreementLinesQuery request, CancellationToken cancellationToken)
    {
        if (!await dbContext.ConsignmentAgreements.AsNoTracking().AnyAsync(a => a.Id == request.AgreementId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<ConsignmentAgreementLineDto>>(
                Error.NotFound("Consignment.NotFound", $"Agreement '{request.AgreementId}' was not found."));
        }

        var lines = await (
            from l in dbContext.ConsignmentAgreementLines.AsNoTracking()
            join i in dbContext.Items.AsNoTracking() on l.ItemId equals i.Id
            where l.ConsignmentAgreementId == request.AgreementId
            select new { l.Id, l.ItemId, i.Code, i.Name, i.ArabicName, l.UnitPrice, l.CurrencyCode, l.TargetQuantity, l.ReorderPoint })
            .ToListAsync(cancellationToken);

        var onShelf = await ConsignedStockQuery.OnShelfByItemAsync(dbContext, request.AgreementId, cancellationToken);

        var result = lines
            .Select(l => new ConsignmentAgreementLineDto(
                l.Id, l.ItemId, l.Code, l.Name, l.ArabicName, l.UnitPrice, l.CurrencyCode,
                l.TargetQuantity, l.ReorderPoint, onShelf.GetValueOrDefault(l.ItemId)))
            .ToList();

        return Result.Success<IReadOnlyList<ConsignmentAgreementLineDto>>(result);
    }
}

public sealed record ListConsignmentConsumptionsQuery(
    Guid? AfterId = null,
    int PageSize = 20,
    Guid? AgreementId = null,
    ConsumedConsignmentStatus? Status = null) : IQuery<Result<CursorPagedResult<ConsignmentConsumptionDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:consignment:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListConsignmentConsumptionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListConsignmentConsumptionsQuery, Result<CursorPagedResult<ConsignmentConsumptionDto>>>
{
    public async Task<Result<CursorPagedResult<ConsignmentConsumptionDto>>> Handle(
        ListConsignmentConsumptionsQuery request, CancellationToken cancellationToken)
    {
        var filtered = dbContext.ConsignmentConsumptions.AsNoTracking();
        filtered = filtered.InFacility(dbContext, request.FacilityId, c => c.WarehouseId);

        if (request.AgreementId is { } agreementId)
            filtered = filtered.Where(c => c.ConsignmentAgreementId == agreementId);

        if (request.Status is { } status)
            filtered = filtered.Where(c => c.Status == status);

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await filtered.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            filtered = filtered.Where(c => c.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;
        var page = filtered.OrderByDescending(c => c.Id).Take(pageSize + 1);

        var rows = await (
            from c in page
            join a in dbContext.ConsignmentAgreements.AsNoTracking() on c.ConsignmentAgreementId equals a.Id
            join i in dbContext.Items.AsNoTracking() on c.ItemId equals i.Id
            join w in dbContext.Warehouses.AsNoTracking() on c.WarehouseId equals w.Id
            select new ConsignmentConsumptionDto(
                c.Id, c.ConsignmentAgreementId, a.Number, c.ItemId, i.Code, i.Name, i.ArabicName,
                c.WarehouseId, w.Name, c.StockLotId, c.LotNumber, c.Quantity, c.UnitPrice, c.CurrencyCode,
                c.Quantity * c.UnitPrice, c.Status, c.ConsumedAt, c.SupplierInvoiceReference,
                c.SettledAt, c.DisputeReason))
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > pageSize;
        var pageRows = hasMore ? rows.Take(pageSize).ToList() : rows;
        var nextCursor = hasMore ? pageRows[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ConsignmentConsumptionDto>(pageRows, nextCursor, totalCount));
    }
}

public sealed record GetConsignmentReplenishmentQuery(Guid? AgreementId = null)
    : IQuery<Result<IReadOnlyList<ConsignmentReplenishmentDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:consignment:read";
}

/// <summary>
/// What a vendor-managed supplier should top up (spec §22). Advisory only — under VMI the supplier
/// decides and delivers; the hospital does not raise an order, so this is a report rather than a
/// command. Restricted to VMI agreements: under plain consignment the hospital orders, and issuing
/// replenishment advice for those would misstate whose job it is.
/// </summary>
public sealed class GetConsignmentReplenishmentQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetConsignmentReplenishmentQuery, Result<IReadOnlyList<ConsignmentReplenishmentDto>>>
{
    public async Task<Result<IReadOnlyList<ConsignmentReplenishmentDto>>> Handle(
        GetConsignmentReplenishmentQuery request, CancellationToken cancellationToken)
    {
        // The same rule as AcceptsDeliveriesOn, inlined rather than called (HIS-211). The method is on the
        // entity, so EF cannot translate it, and loading every Active VMI agreement to filter them in memory
        // would trade a wrong answer for a slow one. The three clauses below are the method's three clauses,
        // in its order, so the pair can be compared line by line -- and a test asserts the two agree on the
        // EffectiveTo boundary, which is the only place an inlined copy is likely to drift.
        //
        // Without the date bound this report proposed ordering against ended agreements: status alone is
        // never enough here, because an agreement past EffectiveTo stays Active for ever.
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var agreements = await dbContext.ConsignmentAgreements.AsNoTracking()
            .Where(a => a.Status == ConsignmentAgreementStatus.Active
                        && a.EffectiveFrom <= today
                        && (a.EffectiveTo == null || a.EffectiveTo >= today)
                        && a.Model == ConsignmentModel.VendorManagedInventory
                        && (request.AgreementId == null || a.Id == request.AgreementId))
            .Select(a => new { a.Id, a.Number })
            .ToListAsync(cancellationToken);

        if (agreements.Count == 0)
            return Result.Success<IReadOnlyList<ConsignmentReplenishmentDto>>([]);

        var agreementIds = agreements.Select(a => a.Id).ToList();

        var lines = await (
            from l in dbContext.ConsignmentAgreementLines.AsNoTracking()
            join i in dbContext.Items.AsNoTracking() on l.ItemId equals i.Id
            where agreementIds.Contains(l.ConsignmentAgreementId) && l.ReorderPoint != null
            select new { l.ConsignmentAgreementId, l.ItemId, i.Code, i.Name, l.ReorderPoint, l.TargetQuantity })
            .ToListAsync(cancellationToken);

        var numbersById = agreements.ToDictionary(a => a.Id, a => a.Number);
        var suggestions = new List<ConsignmentReplenishmentDto>();

        foreach (var agreementId in agreementIds)
        {
            var onShelf = await ConsignedStockQuery.OnShelfByItemAsync(dbContext, agreementId, cancellationToken);

            foreach (var line in lines.Where(l => l.ConsignmentAgreementId == agreementId))
            {
                var held = onShelf.GetValueOrDefault(line.ItemId);
                if (held > line.ReorderPoint)
                    continue;

                // Top up to target where one is set; otherwise just back to the reorder point.
                var suggested = (line.TargetQuantity ?? line.ReorderPoint!.Value) - held;
                if (suggested <= 0)
                    continue;

                suggestions.Add(new ConsignmentReplenishmentDto(
                    agreementId, numbersById[agreementId], line.ItemId, line.Code, line.Name,
                    held, line.ReorderPoint, line.TargetQuantity, suggested));
            }
        }

        return Result.Success<IReadOnlyList<ConsignmentReplenishmentDto>>(suggestions);
    }
}

// ---- Shared reads ----------------------------------------------------------------------------

/// <summary>
/// How much of a supplier's stock is physically on our shelves under one agreement. Read through the
/// lots rather than a balance column, because ownership lives on the lot — see the note on
/// <see cref="StockLot.ConsignmentAgreementId"/> for why it is not a stock status.
/// </summary>
internal static class ConsignedStockQuery
{
    internal static async Task<decimal> OnShelfAsync(
        IApplicationDbContext dbContext, Guid agreementId, CancellationToken cancellationToken)
    {
        var byItem = await OnShelfByItemAsync(dbContext, agreementId, cancellationToken);
        return byItem.Values.Sum();
    }

    internal static async Task<Dictionary<Guid, decimal>> OnShelfByItemAsync(
        IApplicationDbContext dbContext, Guid agreementId, CancellationToken cancellationToken)
    {
        var rows = await (
            from b in dbContext.StockBalances.AsNoTracking()
            join l in dbContext.StockLots.AsNoTracking() on b.StockLotId equals l.Id
            where l.ConsignmentAgreementId == agreementId && b.QuantityOnHand > 0
            select new { b.ItemId, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(r => r.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.QuantityOnHand));
    }
}

/// <summary>One projection shared by the list and detail queries, so the two cannot drift apart.</summary>
internal static class ConsignmentProjection
{
    internal static IQueryable<ConsignmentAgreementDto> Project(
        IApplicationDbContext dbContext, IQueryable<ConsignmentAgreement> source) =>
        from a in source
        join s in dbContext.Suppliers.AsNoTracking() on a.SupplierId equals s.Id
        join w in dbContext.Warehouses.AsNoTracking() on a.WarehouseId equals w.Id
        select new ConsignmentAgreementDto(
            a.Id, a.Number, a.SupplierId, s.Name, s.ArabicName,
            a.WarehouseId, w.Name, w.ArabicName, a.Model, a.Status, a.ExternalReference,
            a.EffectiveFrom, a.EffectiveTo, a.SettlementDays, a.Notes, a.Lines.Count, a.CreatedAt);
}
