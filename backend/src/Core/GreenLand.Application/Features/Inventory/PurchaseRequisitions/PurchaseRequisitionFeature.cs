using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseRequisitions;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PurchaseRequisitionLineDto(
    Guid Id, Guid ItemId, string ItemCode, string ItemName, decimal Quantity, Guid RequestedUomId,
    decimal? EstimatedUnitCost, DateOnly? RequiredByDate, string? Justification, string Urgency,
    string? SpecNotes, Guid? PreferredSupplierId, string? CostCenterRef, string? BudgetRef,
    string LineStatus, Guid? ParentLineId);

public sealed record PurchaseRequisitionDto(
    Guid Id, string Number, Guid FacilityId, Guid DepartmentWarehouseId, Guid RequestorId,
    string? BusinessPurpose, string Priority, string Status, bool HasControlledItem, string? ApprovalNote,
    decimal EstimatedTotal, DateTimeOffset CreatedAt, DateTimeOffset? SubmittedAt, DateTimeOffset? DecidedAt,
    IReadOnlyList<PurchaseRequisitionLineDto> Lines);

public sealed record PurchaseRequisitionSummaryDto(
    Guid Id, string Number, Guid DepartmentWarehouseId, Guid RequestorId, string Priority, string Status,
    bool HasControlledItem, decimal EstimatedTotal, DateTimeOffset CreatedAt, DateTimeOffset? SubmittedAt);

public sealed record PurchaseRequisitionLineInput(
    Guid ItemId, decimal Quantity, Guid RequestedUomId, decimal? EstimatedUnitCost, DateOnly? RequiredByDate,
    string? Justification, PurchaseRequisitionLineUrgency Urgency, string? SpecNotes, Guid? PreferredSupplierId,
    string? CostCenterRef, string? BudgetRef);

// ---- Create -----------------------------------------------------------------------------------

public sealed record CreatePurchaseRequisitionCommand(
    Guid FacilityId, Guid DepartmentWarehouseId, string? BusinessPurpose, PurchaseRequisitionPriority Priority,
    IReadOnlyList<PurchaseRequisitionLineInput> Lines) : ICommand<Result<Guid>>, IRequirePermission, IWarehouseScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:requisitions:write";

    public IEnumerable<Guid?> WarehouseIds => [DepartmentWarehouseId];

    public string EntityName => "PurchaseRequisition";

    public string? Summary => $"Purchase requisition created for facility {FacilityId}";
}

public sealed class CreatePurchaseRequisitionCommandValidator : AbstractValidator<CreatePurchaseRequisitionCommand>
{
    public CreatePurchaseRequisitionCommandValidator()
    {
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.DepartmentWarehouseId).NotEmpty();
        RuleFor(x => x.BusinessPurpose).MaximumLength(2000);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(x => x.ItemId).NotEmpty();
            l.RuleFor(x => x.RequestedUomId).NotEmpty();
            l.RuleFor(x => x.Quantity).GreaterThan(0);
            l.RuleFor(x => x.EstimatedUnitCost).GreaterThanOrEqualTo(0).When(x => x.EstimatedUnitCost.HasValue);
        });
    }
}

public sealed class CreatePurchaseRequisitionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser,
    IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreatePurchaseRequisitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePurchaseRequisitionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } requestorId)
            return Result.Failure<Guid>(Error.Validation("PurchaseRequisition.NoRequestor", "The current user could not be identified."));

        if (!await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == request.FacilityId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("PurchaseRequisition.InvalidFacility", "The specified facility does not exist."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.DepartmentWarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("PurchaseRequisition.InvalidWarehouse", "The specified department warehouse does not exist."));

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToList();
        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Type })
            .ToListAsync(cancellationToken);
        if (items.Count != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("PurchaseRequisition.InvalidItem", "One or more specified items do not exist."));

        var uomIds = request.Lines.Select(l => l.RequestedUomId).Distinct().ToList();
        var knownUoms = await dbContext.UnitsOfMeasure.AsNoTracking().CountAsync(u => uomIds.Contains(u.Id), cancellationToken);
        if (knownUoms != uomIds.Count)
            return Result.Failure<Guid>(Error.Validation("PurchaseRequisition.InvalidUom", "One or more specified units of measure do not exist."));

        var controlledItemIds = items
            .Where(i => i.Type is ItemType.Drug or ItemType.Implant)
            .Select(i => i.Id)
            .ToHashSet();

        var number = await documentNumberGenerator.GenerateAsync("PR", cancellationToken);
        var requisition = PurchaseRequisition.Create(
            _ => number, request.FacilityId, request.DepartmentWarehouseId, requestorId,
            request.BusinessPurpose, request.Priority);

        foreach (var line in request.Lines)
        {
            try
            {
                requisition.AddLine(
                    line.ItemId, line.Quantity, line.RequestedUomId, line.EstimatedUnitCost, line.RequiredByDate,
                    line.Justification, line.Urgency, line.SpecNotes, line.PreferredSupplierId,
                    line.CostCenterRef, line.BudgetRef, controlledItemIds.Contains(line.ItemId));
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("PurchaseRequisition.InvalidLine", ex.Message));
            }
        }

        await unitOfWork.Repository<PurchaseRequisition>().AddAsync(requisition, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(requisition.Id);
    }
}

// ---- Update draft --------------------------------------------------------------------------

public sealed record UpdatePurchaseRequisitionDraftCommand(
    Guid Id, Guid DepartmentWarehouseId, string? BusinessPurpose, PurchaseRequisitionPriority Priority)
    : ICommand<Result>, IRequirePermission, IWarehouseScopedCommand, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:requisitions:write";

    public IEnumerable<Guid?> WarehouseIds => [DepartmentWarehouseId];

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseRequisition;

    public string EntityName => "PurchaseRequisition";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Purchase requisition {Id} draft updated";
}

public sealed class UpdatePurchaseRequisitionDraftCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdatePurchaseRequisitionDraftCommand, Result>
{
    public async Task<Result> Handle(UpdatePurchaseRequisitionDraftCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.PurchaseRequisitions.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (requisition is null)
            return Result.Failure(Error.NotFound("PurchaseRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.DepartmentWarehouseId, cancellationToken))
            return Result.Failure(Error.Validation("PurchaseRequisition.InvalidWarehouse", "The specified department warehouse does not exist."));

        try
        {
            requisition.UpdateDraft(request.DepartmentWarehouseId, request.BusinessPurpose, request.Priority);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseRequisition.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<PurchaseRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Submit (may start a workflow) -------------------------------------------------------

public sealed record SubmitPurchaseRequisitionCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:requisitions:submit";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseRequisition;

    public string EntityName => "PurchaseRequisition";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Purchase requisition {Id} submitted";
}

public sealed class SubmitPurchaseRequisitionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SubmitPurchaseRequisitionCommand, Result>
{
    public async Task<Result> Handle(SubmitPurchaseRequisitionCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.PurchaseRequisitions
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (requisition is null)
            return Result.Failure(Error.NotFound("PurchaseRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        try
        {
            // Submit() raises PurchaseRequisitionSubmittedDomainEvent; the workflow start seam reacts
            // to it, and with no published definition the requisition waits for inline approval.
            requisition.Submit();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseRequisition.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<PurchaseRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Record approval outcome (inline, idempotent) --------------------------------------

public enum PurchaseRequisitionDecision
{
    Approve = 1,
    Reject = 2,
    Return = 3,
}

public sealed record RecordPurchaseRequisitionApprovalOutcomeCommand(
    Guid Id, PurchaseRequisitionDecision Decision, string? Note) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:requisitions:approve";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseRequisition;

    public string EntityName => "PurchaseRequisition";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Approval outcome recorded on purchase requisition {Id}";
}

public sealed class RecordPurchaseRequisitionApprovalOutcomeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordPurchaseRequisitionApprovalOutcomeCommand, Result>
{
    public async Task<Result> Handle(RecordPurchaseRequisitionApprovalOutcomeCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.PurchaseRequisitions.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (requisition is null)
            return Result.Failure(Error.NotFound("PurchaseRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        // Idempotent: a replayed outcome after the requisition already left the pending states is a no-op.
        if (requisition.Status is not (PurchaseRequisitionStatus.Submitted or PurchaseRequisitionStatus.PendingExternalApproval))
            return Result.Success();

        try
        {
            switch (request.Decision)
            {
                case PurchaseRequisitionDecision.Approve: requisition.Approve(request.Note); break;
                case PurchaseRequisitionDecision.Reject: requisition.Reject(request.Note); break;
                case PurchaseRequisitionDecision.Return: requisition.ReturnForRevision(request.Note); break;
            }
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseRequisition.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<PurchaseRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Cancel -----------------------------------------------------------------------------

public sealed record CancelPurchaseRequisitionCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:requisitions:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseRequisition;

    public string EntityName => "PurchaseRequisition";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Purchase requisition {Id} cancelled";
}

public sealed class CancelPurchaseRequisitionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelPurchaseRequisitionCommand, Result>
{
    public async Task<Result> Handle(CancelPurchaseRequisitionCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.PurchaseRequisitions.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (requisition is null)
            return Result.Failure(Error.NotFound("PurchaseRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        try
        {
            requisition.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseRequisition.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<PurchaseRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Line operations ------------------------------------------------------------------

public sealed record CancelPurchaseRequisitionLineCommand(Guid Id, Guid LineId) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:requisitions:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseRequisition;

    public string EntityName => "PurchaseRequisition";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Line {LineId} cancelled on purchase requisition {Id}";
}

public sealed class CancelPurchaseRequisitionLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelPurchaseRequisitionLineCommand, Result>
{
    public async Task<Result> Handle(CancelPurchaseRequisitionLineCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.PurchaseRequisitions
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (requisition is null)
            return Result.Failure(Error.NotFound("PurchaseRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        try
        {
            requisition.CancelLine(request.LineId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseRequisition.InvalidLineOperation", ex.Message));
        }

        unitOfWork.Repository<PurchaseRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record ReducePurchaseRequisitionLineCommand(Guid Id, Guid LineId, decimal NewQuantity)
    : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:requisitions:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseRequisition;

    public string EntityName => "PurchaseRequisition";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Line {LineId} reduced on purchase requisition {Id}";
}

public sealed class ReducePurchaseRequisitionLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ReducePurchaseRequisitionLineCommand, Result>
{
    public async Task<Result> Handle(ReducePurchaseRequisitionLineCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.PurchaseRequisitions
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (requisition is null)
            return Result.Failure(Error.NotFound("PurchaseRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        try
        {
            requisition.ReduceLine(request.LineId, request.NewQuantity);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Validation("PurchaseRequisition.InvalidLineOperation", ex.Message));
        }

        unitOfWork.Repository<PurchaseRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Queries --------------------------------------------------------------------------

public sealed record ListPurchaseRequisitionsQuery(string? Status = null, Guid? DepartmentWarehouseId = null, bool MineOnly = false)
    : IQuery<Result<IReadOnlyList<PurchaseRequisitionSummaryDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:requisitions:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListPurchaseRequisitionsQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<ListPurchaseRequisitionsQuery, Result<IReadOnlyList<PurchaseRequisitionSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<PurchaseRequisitionSummaryDto>>> Handle(
        ListPurchaseRequisitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PurchaseRequisitions.AsNoTracking().Include(r => r.Lines).AsQueryable();
        query = query.InFacility(request.FacilityId, r => (Guid?)r.FacilityId);

        if (request.DepartmentWarehouseId is { } w) query = query.Where(r => r.DepartmentWarehouseId == w);
        if (request.MineOnly && currentUser.UserId is { } uid) query = query.Where(r => r.RequestorId == uid);
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<PurchaseRequisitionStatus>(request.Status, true, out var status))
            query = query.Where(r => r.Status == status);

        var list = await query.OrderByDescending(r => r.Id).Take(200).ToListAsync(cancellationToken);

        var dtos = list
            .Select(r => new PurchaseRequisitionSummaryDto(
                r.Id, r.Number, r.DepartmentWarehouseId, r.RequestorId, r.Priority.ToString(), r.Status.ToString(),
                r.HasControlledItem, r.EstimatedTotal, r.CreatedAt, r.SubmittedAt))
            .ToList();

        return Result.Success<IReadOnlyList<PurchaseRequisitionSummaryDto>>(dtos);
    }
}

public sealed record GetPurchaseRequisitionByIdQuery(Guid Id) : IQuery<Result<PurchaseRequisitionDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:requisitions:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetPurchaseRequisitionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPurchaseRequisitionByIdQuery, Result<PurchaseRequisitionDto>>
{
    public async Task<Result<PurchaseRequisitionDto>> Handle(GetPurchaseRequisitionByIdQuery request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.PurchaseRequisitions.AsNoTracking()
            .InFacility(request.FacilityId, r => (Guid?)r.FacilityId)
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (requisition is null)
            return Result.Failure<PurchaseRequisitionDto>(Error.NotFound("PurchaseRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        var itemMeta = await dbContext.Items.AsNoTracking()
            .Where(i => requisition.Lines.Select(l => l.ItemId).Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name })
            .ToListAsync(cancellationToken);
        var byId = itemMeta.ToDictionary(i => i.Id);

        var lines = requisition.Lines
            .Select(l => new PurchaseRequisitionLineDto(
                l.Id, l.ItemId,
                byId.TryGetValue(l.ItemId, out var m) ? m.Code : string.Empty,
                byId.TryGetValue(l.ItemId, out var m2) ? m2.Name : string.Empty,
                l.Quantity, l.RequestedUomId, l.EstimatedUnitCost, l.RequiredByDate, l.Justification,
                l.Urgency.ToString(), l.SpecNotes, l.PreferredSupplierId, l.CostCenterRef, l.BudgetRef,
                l.LineStatus.ToString(), l.ParentLineId))
            .ToList();

        return Result.Success(new PurchaseRequisitionDto(
            requisition.Id, requisition.Number, requisition.FacilityId, requisition.DepartmentWarehouseId,
            requisition.RequestorId, requisition.BusinessPurpose, requisition.Priority.ToString(),
            requisition.Status.ToString(), requisition.HasControlledItem, requisition.ApprovalNote,
            requisition.EstimatedTotal, requisition.CreatedAt, requisition.SubmittedAt, requisition.DecidedAt, lines));
    }
}
