using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PurchaseOrderDeliveryScheduleDto(
    Guid Id, Guid PurchaseOrderLineId, decimal Quantity, DateOnly RequestedDate, DateOnly? ConfirmedDate,
    DateOnly DueDate, string? Note);

public sealed record PurchaseOrderAmendmentDto(
    Guid Id, int AmendmentNumber, string ChangeSummary, string? Reason, Guid? AmendedByUserId, DateTimeOffset AmendedAt);

public sealed record SupplierConfirmationLineDto(
    Guid Id, Guid PurchaseOrderLineId, string Outcome, decimal ConfirmedQuantity,
    DateOnly? ExpectedDeliveryDate, string? SubstituteDescription, string? Note);

public sealed record SupplierConfirmationDto(
    Guid Id, Guid PurchaseOrderId, DateOnly ConfirmationDate, string? SupplierReference, string? Note,
    DateTimeOffset CreatedAt, IReadOnlyList<SupplierConfirmationLineDto> Lines);

/// <summary>Per-line open-quantity view backing the PO detail screen and the close guard (spec §6.5).</summary>
public sealed record PurchaseOrderLineOpenQuantityDto(
    Guid LineId, Guid ItemId, string ItemCode, decimal OrderedQuantity, decimal ReceivedQuantity,
    decimal RejectedQuantity, decimal ReturnedQuantity, decimal OpenQuantity);

// ---- Commercial terms + source references (Draft only) --------------------------------

public sealed record SetPurchaseOrderTermsCommand(
    Guid Id, string? Currency, string? PaymentTerms, string? DeliveryTerms, decimal? TaxPercent, decimal? DiscountPercent,
    Guid? SourceRequisitionId, Guid? SourceQuotationId) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:purchase-orders:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;

    public string EntityName => "PurchaseOrder";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Terms set on purchase order {Id}";
}

public sealed class SetPurchaseOrderTermsCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetPurchaseOrderTermsCommand, Result>
{
    public async Task<Result> Handle(SetPurchaseOrderTermsCommand request, CancellationToken cancellationToken) =>
        await PurchaseOrderMutation.ApplyAsync(unitOfWork, dbContext, request.Id, order =>
        {
            order.SetCommercialTerms(request.Currency, request.PaymentTerms, request.DeliveryTerms,
                request.TaxPercent, request.DiscountPercent);
            order.SetSourceReferences(request.SourceRequisitionId, request.SourceQuotationId);
        }, cancellationToken);
}

// ---- Delivery schedules --------------------------------------------------------------

public sealed record AddPurchaseOrderDeliveryScheduleCommand(
    Guid Id, Guid LineId, decimal Quantity, DateOnly RequestedDate, string? Note)
    : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:purchase-orders:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;

    public string EntityName => "PurchaseOrder";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Delivery schedule added to purchase order {Id}";
}

public sealed class AddPurchaseOrderDeliveryScheduleCommandValidator : AbstractValidator<AddPurchaseOrderDeliveryScheduleCommand>
{
    public AddPurchaseOrderDeliveryScheduleCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.LineId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed class AddPurchaseOrderDeliveryScheduleCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddPurchaseOrderDeliveryScheduleCommand, Result>
{
    public async Task<Result> Handle(AddPurchaseOrderDeliveryScheduleCommand request, CancellationToken cancellationToken) =>
        await PurchaseOrderMutation.ApplyAsync(unitOfWork, dbContext, request.Id,
            order => order.AddDeliverySchedule(request.LineId, request.Quantity, request.RequestedDate, request.Note),
            cancellationToken);
}

// ---- Send ------------------------------------------------------------------------------

public sealed record SendPurchaseOrderCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:purchase-orders:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;

    public string EntityName => "PurchaseOrder";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Purchase order {Id} sent to the supplier";
}

public sealed class SendPurchaseOrderCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SendPurchaseOrderCommand, Result>
{
    public async Task<Result> Handle(SendPurchaseOrderCommand request, CancellationToken cancellationToken) =>
        await PurchaseOrderMutation.ApplyAsync(unitOfWork, dbContext, request.Id,
            order => order.Send(dateTimeProvider.UtcNow), cancellationToken);
}

// ---- Amend -----------------------------------------------------------------------------

public sealed record AmendPurchaseOrderCommand(
    Guid Id, string ChangeSummary, string? Reason, string? Currency, string? PaymentTerms, string? DeliveryTerms,
    decimal? TaxPercent, decimal? DiscountPercent) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:purchase-orders:amend";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;

    public string EntityName => "PurchaseOrder";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Purchase order {Id} amended";
}

public sealed class AmendPurchaseOrderCommandValidator : AbstractValidator<AmendPurchaseOrderCommand>
{
    public AmendPurchaseOrderCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ChangeSummary).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Reason).MaximumLength(2000);
    }
}

public sealed class AmendPurchaseOrderCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AmendPurchaseOrderCommand, Result>
{
    public async Task<Result> Handle(AmendPurchaseOrderCommand request, CancellationToken cancellationToken) =>
        await PurchaseOrderMutation.ApplyAsync(unitOfWork, dbContext, request.Id,
            order => order.Amend(
                request.ChangeSummary, request.Reason, currentUser.UserId, dateTimeProvider.UtcNow,
                request.Currency, request.PaymentTerms, request.DeliveryTerms, request.TaxPercent, request.DiscountPercent),
            cancellationToken);
}

// ---- Supplier confirmation -------------------------------------------------------------

public sealed record SupplierConfirmationLineInput(
    Guid PurchaseOrderLineId, SupplierConfirmationLineOutcome Outcome, decimal ConfirmedQuantity,
    DateOnly? ExpectedDeliveryDate, string? SubstituteDescription, string? Note);

public sealed record RecordSupplierConfirmationCommand(
    Guid PurchaseOrderId, DateOnly ConfirmationDate, string? SupplierReference, string? Note,
    IReadOnlyList<SupplierConfirmationLineInput> Lines) : ICommand<Result<Guid>>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:purchase-orders:confirm";

    public Guid DocumentId => PurchaseOrderId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;

    public string EntityName => "PurchaseOrder";

    public string? EntityId => PurchaseOrderId.ToString();

    public string? Summary => $"Supplier confirmation recorded on purchase order {PurchaseOrderId}";
}

public sealed class RecordSupplierConfirmationCommandValidator : AbstractValidator<RecordSupplierConfirmationCommand>
{
    public RecordSupplierConfirmationCommandValidator()
    {
        RuleFor(x => x.PurchaseOrderId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(x => x.PurchaseOrderLineId).NotEmpty();
            l.RuleFor(x => x.ConfirmedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}

public sealed class RecordSupplierConfirmationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordSupplierConfirmationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordSupplierConfirmationCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .Include(p => p.DeliverySchedules)
            .FirstOrDefaultAsync(p => p.Id == request.PurchaseOrderId, cancellationToken);
        if (order is null)
            return Result.Failure<Guid>(Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{request.PurchaseOrderId}' was not found."));

        var lineIds = order.Lines.Select(l => l.Id).ToHashSet();
        if (request.Lines.Any(l => !lineIds.Contains(l.PurchaseOrderLineId)))
            return Result.Failure<Guid>(Error.Validation("PurchaseOrder.InvalidLine", "One or more confirmed lines do not belong to this order."));

        SupplierConfirmation confirmation;
        try
        {
            confirmation = SupplierConfirmation.Create(
                order.Id, request.ConfirmationDate, request.SupplierReference, request.Note);

            foreach (var line in request.Lines)
            {
                confirmation.AddLine(
                    line.PurchaseOrderLineId, line.Outcome, line.ConfirmedQuantity,
                    line.ExpectedDeliveryDate, line.SubstituteDescription, line.Note);
            }

            // Raises ShipmentDelayed for any confirmed date later than the one requested.
            order.ApplySupplierConfirmation(confirmation);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Result.Failure<Guid>(Error.Validation("PurchaseOrder.InvalidConfirmation", ex.Message));
        }

        // The order is tracked and its schedules were mutated in place; see PurchaseOrderMutation
        // for why Repository.Update is not called on an aggregate with new children.
        await unitOfWork.Repository<SupplierConfirmation>().AddAsync(confirmation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(confirmation.Id);
    }
}

// ---- Close -----------------------------------------------------------------------------

public sealed record ClosePurchaseOrderCommand(Guid Id, string? Explanation) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:purchase-orders:close";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;

    public string EntityName => "PurchaseOrder";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Purchase order {Id} closed";
}

public sealed class ClosePurchaseOrderCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ClosePurchaseOrderCommand, Result>
{
    public async Task<Result> Handle(ClosePurchaseOrderCommand request, CancellationToken cancellationToken) =>
        await PurchaseOrderMutation.ApplyAsync(unitOfWork, dbContext, request.Id,
            order => order.Close(request.Explanation, dateTimeProvider.UtcNow), cancellationToken);
}

/// <summary>
/// Shared load → mutate → save path for the purchase-order state-machine commands.
/// </summary>
/// <remarks>
/// Children appended during the mutation (a delivery schedule, an amendment) are explicitly marked
/// Added before saving. <see cref="GreenLand.Domain.Common.AuditableEntity"/> assigns its own Id in
/// the field initializer, so a newly-created child reachable from an already-tracked aggregate is
/// detected as Modified — EF then issues an UPDATE against a row that does not exist and the save
/// fails the concurrency check. Stating the state removes the guesswork.
/// </remarks>
internal static class PurchaseOrderMutation
{
    public static async Task<Result> ApplyAsync(
        IUnitOfWork unitOfWork, IApplicationDbContext dbContext, Guid id,
        Action<PurchaseOrder> mutate, CancellationToken cancellationToken)
    {
        var order = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .Include(p => p.DeliverySchedules)
            .Include(p => p.Amendments)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (order is null)
            return Result.Failure(Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{id}' was not found."));

        var scheduleIdsBefore = order.DeliverySchedules.Select(s => s.Id).ToHashSet();
        var amendmentIdsBefore = order.Amendments.Select(a => a.Id).ToHashSet();

        try
        {
            mutate(order);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Validation("PurchaseOrder.InvalidTransition", ex.Message));
        }

        MarkNewChildrenAdded(dbContext, order, scheduleIdsBefore, amendmentIdsBefore);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public static void MarkNewChildrenAdded(
        IApplicationDbContext dbContext, PurchaseOrder order,
        HashSet<Guid> scheduleIdsBefore, HashSet<Guid> amendmentIdsBefore)
    {
        var newSchedules = order.DeliverySchedules.Where(s => !scheduleIdsBefore.Contains(s.Id)).ToList();
        if (newSchedules.Count > 0)
            dbContext.PurchaseOrderDeliverySchedules.AddRange(newSchedules);

        var newAmendments = order.Amendments.Where(a => !amendmentIdsBefore.Contains(a.Id)).ToList();
        if (newAmendments.Count > 0)
            dbContext.PurchaseOrderAmendments.AddRange(newAmendments);
    }
}

// ---- Queries ---------------------------------------------------------------------------

public sealed record GetPurchaseOrderLifecycleQuery(Guid Id)
    : IQuery<Result<PurchaseOrderLifecycleDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:purchase-orders:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed record PurchaseOrderLifecycleDto(
    Guid Id, string Number, string Status, Guid? SourceRequisitionId, Guid? SourceQuotationId,
    string? Currency, string? PaymentTerms, string? DeliveryTerms, decimal? TaxPercent, decimal? DiscountPercent,
    decimal TotalOpenQuantity,
    /// <summary>Line value before the order's own discount and tax.</summary>
    decimal GrossTotal,
    decimal DiscountAmount,
    decimal TaxAmount,
    /// <summary>What the supplier should invoice: discount first, then tax on the remainder.</summary>
    decimal NetTotal,
    string? ClosureExplanation, DateTimeOffset? SentAt, DateTimeOffset? ClosedAt,
    IReadOnlyList<PurchaseOrderLineOpenQuantityDto> Lines,
    IReadOnlyList<PurchaseOrderDeliveryScheduleDto> DeliverySchedules,
    IReadOnlyList<PurchaseOrderAmendmentDto> Amendments,
    IReadOnlyList<SupplierConfirmationDto> Confirmations);

public sealed class GetPurchaseOrderLifecycleQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPurchaseOrderLifecycleQuery, Result<PurchaseOrderLifecycleDto>>
{
    public async Task<Result<PurchaseOrderLifecycleDto>> Handle(GetPurchaseOrderLifecycleQuery request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PurchaseOrders.AsNoTracking()
            .InFacility(dbContext, request.FacilityId, p => p.WarehouseId)
            .Include(p => p.Lines)
            .Include(p => p.DeliverySchedules)
            .Include(p => p.Amendments)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (order is null)
            return Result.Failure<PurchaseOrderLifecycleDto>(Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{request.Id}' was not found."));

        var itemIds = order.Lines.Select(l => l.ItemId).ToList();
        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var confirmations = await dbContext.SupplierConfirmations.AsNoTracking()
            .Include(c => c.Lines)
            .Where(c => c.PurchaseOrderId == order.Id)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return Result.Success(new PurchaseOrderLifecycleDto(
            order.Id, order.Number, order.Status.ToString(), order.SourceRequisitionId, order.SourceQuotationId,
            order.Currency, order.PaymentTerms, order.DeliveryTerms, order.TaxPercent, order.DiscountPercent,
            order.TotalOpenQuantity,
            order.GrossTotal, order.DiscountAmount, order.TaxAmount, order.NetTotal,
            order.ClosureExplanation, order.SentAt, order.ClosedAt,
            order.Lines.Select(l => new PurchaseOrderLineOpenQuantityDto(
                l.Id, l.ItemId, itemCodes.GetValueOrDefault(l.ItemId, string.Empty), l.OrderedQuantity,
                l.ReceivedQuantity, l.RejectedQuantity, l.ReturnedQuantity, l.OpenQuantity)).ToList(),
            order.DeliverySchedules.Select(s => new PurchaseOrderDeliveryScheduleDto(
                s.Id, s.PurchaseOrderLineId, s.Quantity, s.RequestedDate, s.ConfirmedDate, s.DueDate, s.Note)).ToList(),
            order.Amendments.OrderBy(a => a.AmendmentNumber).Select(a => new PurchaseOrderAmendmentDto(
                a.Id, a.AmendmentNumber, a.ChangeSummary, a.Reason, a.AmendedByUserId, a.AmendedAt)).ToList(),
            confirmations.Select(c => new SupplierConfirmationDto(
                c.Id, c.PurchaseOrderId, c.ConfirmationDate, c.SupplierReference, c.Note, c.CreatedAt,
                c.Lines.Select(l => new SupplierConfirmationLineDto(
                    l.Id, l.PurchaseOrderLineId, l.Outcome.ToString(), l.ConfirmedQuantity,
                    l.ExpectedDeliveryDate, l.SubstituteDescription, l.Note)).ToList())).ToList()));
    }
}
