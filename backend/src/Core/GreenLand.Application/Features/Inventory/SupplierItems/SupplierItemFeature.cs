using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.SupplierItems;

// ---- DTO -------------------------------------------------------------------------------------

public sealed record SupplierItemDto(
    Guid Id,
    Guid SupplierId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? SupplierPartNumber,
    Guid? PurchaseUomId,
    decimal? PackSize,
    int? LeadTimeDays,
    decimal? MinimumOrderQuantity,
    decimal? LastPrice,
    string? Currency,
    DateOnly? LastPriceEffectiveDate,
    bool IsApproved,
    bool IsPreferred);

// ---- Create ----------------------------------------------------------------------------------

public sealed record CreateSupplierItemCommand(
    Guid SupplierId,
    Guid ItemId,
    string? SupplierPartNumber = null,
    Guid? PurchaseUomId = null,
    decimal? PackSize = null,
    int? LeadTimeDays = null,
    decimal? MinimumOrderQuantity = null,
    decimal? LastPrice = null,
    string? Currency = null,
    DateOnly? LastPriceEffectiveDate = null,
    bool IsApproved = true,
    bool IsPreferred = false) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:supplier-items:write";

    public string EntityName => "SupplierItem";

    public string? Summary => $"Supplier {SupplierId} listed for item {ItemId}";
}

public sealed class CreateSupplierItemCommandValidator : AbstractValidator<CreateSupplierItemCommand>
{
    public CreateSupplierItemCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.SupplierPartNumber).MaximumLength(120);
        RuleFor(x => x.PackSize).GreaterThan(0).When(x => x.PackSize.HasValue);
        RuleFor(x => x.LeadTimeDays).GreaterThanOrEqualTo(0).When(x => x.LeadTimeDays.HasValue);
        RuleFor(x => x.MinimumOrderQuantity).GreaterThanOrEqualTo(0).When(x => x.MinimumOrderQuantity.HasValue);
        RuleFor(x => x.Currency).Length(3).When(x => !string.IsNullOrWhiteSpace(x.Currency));
    }
}

public sealed class CreateSupplierItemCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateSupplierItemCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSupplierItemCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Suppliers.AsNoTracking().AnyAsync(s => s.Id == request.SupplierId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("SupplierItem.InvalidSupplier", "The specified supplier does not exist."));

        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("SupplierItem.InvalidItem", "The specified item does not exist."));

        if (await dbContext.SupplierItems.AsNoTracking()
                .AnyAsync(x => x.SupplierId == request.SupplierId && x.ItemId == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("SupplierItem.Duplicate", "This item is already in the supplier's catalog."));

        var entity = SupplierItem.Create(
            request.SupplierId, request.ItemId, request.SupplierPartNumber, request.PurchaseUomId,
            request.PackSize, request.LeadTimeDays, request.MinimumOrderQuantity, request.LastPrice,
            request.Currency, request.LastPriceEffectiveDate, request.IsApproved, request.IsPreferred);

        await unitOfWork.Repository<SupplierItem>().AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(entity.Id);
    }
}

// ---- Update ----------------------------------------------------------------------------------

public sealed record UpdateSupplierItemCommand(
    Guid Id,
    string? SupplierPartNumber,
    Guid? PurchaseUomId,
    decimal? PackSize,
    int? LeadTimeDays,
    decimal? MinimumOrderQuantity,
    decimal? LastPrice,
    string? Currency,
    DateOnly? LastPriceEffectiveDate,
    bool IsApproved,
    bool IsPreferred) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:supplier-items:write";

    public string EntityName => "SupplierItem";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Supplier item {Id} updated";
}

public sealed class UpdateSupplierItemCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateSupplierItemCommand, Result>
{
    public async Task<Result> Handle(UpdateSupplierItemCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<SupplierItem>();
        var entity = await repo.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
            return Result.Failure(Error.NotFound("SupplierItem.NotFound", $"Supplier item '{request.Id}' was not found."));

        entity.Update(
            request.SupplierPartNumber, request.PurchaseUomId, request.PackSize, request.LeadTimeDays,
            request.MinimumOrderQuantity, request.LastPrice, request.Currency, request.LastPriceEffectiveDate,
            request.IsApproved, request.IsPreferred);

        repo.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Delete (soft) -------------------------------------------------------------------------

public sealed record RemoveSupplierItemCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:supplier-items:write";

    public string EntityName => "SupplierItem";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Supplier item {Id} removed";
}

public sealed class RemoveSupplierItemCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RemoveSupplierItemCommand, Result>
{
    public async Task<Result> Handle(RemoveSupplierItemCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<SupplierItem>();
        var entity = await repo.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
            return Result.Failure(Error.NotFound("SupplierItem.NotFound", $"Supplier item '{request.Id}' was not found."));

        await repo.SoftDeleteAsync(entity.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- List ------------------------------------------------------------------------------------

public sealed record ListSupplierItemsQuery(Guid? SupplierId = null, Guid? ItemId = null)
    : IQuery<Result<IReadOnlyList<SupplierItemDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:supplier-items:read";
}

public sealed class ListSupplierItemsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSupplierItemsQuery, Result<IReadOnlyList<SupplierItemDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierItemDto>>> Handle(ListSupplierItemsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SupplierItems.AsNoTracking();
        if (request.SupplierId.HasValue)
            query = query.Where(x => x.SupplierId == request.SupplierId.Value);
        if (request.ItemId.HasValue)
            query = query.Where(x => x.ItemId == request.ItemId.Value);

        var list = await query
            .Join(dbContext.Items.AsNoTracking(), x => x.ItemId, i => i.Id, (x, i) => new SupplierItemDto(
                x.Id, x.SupplierId, x.ItemId, i.Code, i.Name, x.SupplierPartNumber, x.PurchaseUomId,
                x.PackSize, x.LeadTimeDays, x.MinimumOrderQuantity, x.LastPrice, x.Currency,
                x.LastPriceEffectiveDate, x.IsApproved, x.IsPreferred))
            .OrderBy(x => x.ItemCode)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SupplierItemDto>>(list);
    }
}
