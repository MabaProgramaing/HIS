using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ItemUnitConversions;

// ---- DTO -------------------------------------------------------------------------------------

public sealed record ItemUnitConversionDto(
    Guid Id,
    Guid ItemId,
    Guid FromUomId,
    string FromUomCode,
    Guid ToUomId,
    string ToUomCode,
    decimal Factor,
    string ConversionType,
    DateOnly EffectiveDate,
    bool IsActive);

// ---- Create ----------------------------------------------------------------------------------

public sealed record CreateItemUnitConversionCommand(
    Guid ItemId,
    Guid FromUomId,
    Guid ToUomId,
    decimal Factor,
    UnitConversionType ConversionType,
    DateOnly EffectiveDate) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:unit-conversions:write";

    public string EntityName => "ItemUnitConversion";

    public string? Summary => $"Unit conversion created for item {ItemId}";
}

public sealed class CreateItemUnitConversionCommandValidator : AbstractValidator<CreateItemUnitConversionCommand>
{
    public CreateItemUnitConversionCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.FromUomId).NotEmpty();
        RuleFor(x => x.ToUomId).NotEmpty().NotEqual(x => x.FromUomId)
            .WithMessage("A conversion must be between two different units.");
        RuleFor(x => x.Factor).GreaterThan(0);
    }
}

public sealed class CreateItemUnitConversionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateItemUnitConversionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateItemUnitConversionCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("ItemUnitConversion.InvalidItem", "The specified item does not exist."));

        var uomIds = new[] { request.FromUomId, request.ToUomId };
        var knownUoms = await dbContext.UnitsOfMeasure.AsNoTracking().CountAsync(u => uomIds.Contains(u.Id), cancellationToken);
        if (knownUoms != 2)
            return Result.Failure<Guid>(Error.Validation("ItemUnitConversion.InvalidUom", "One or both units of measure do not exist."));

        if (await dbContext.ItemUnitConversions.AsNoTracking().AnyAsync(
                x => x.ItemId == request.ItemId && x.FromUomId == request.FromUomId
                     && x.ToUomId == request.ToUomId && x.ConversionType == request.ConversionType, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("ItemUnitConversion.Duplicate",
                "A conversion of this type between these units already exists for the item."));

        var entity = ItemUnitConversion.Create(
            request.ItemId, request.FromUomId, request.ToUomId, request.Factor, request.ConversionType, request.EffectiveDate);

        await unitOfWork.Repository<ItemUnitConversion>().AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(entity.Id);
    }
}

// ---- Deactivate ----------------------------------------------------------------------------

public sealed record DeactivateItemUnitConversionCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:unit-conversions:write";

    public string EntityName => "ItemUnitConversion";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Unit conversion {Id} deactivated";
}

public sealed class DeactivateItemUnitConversionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DeactivateItemUnitConversionCommand, Result>
{
    public async Task<Result> Handle(DeactivateItemUnitConversionCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<ItemUnitConversion>();
        var entity = await repo.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
            return Result.Failure(Error.NotFound("ItemUnitConversion.NotFound", $"Conversion '{request.Id}' was not found."));

        // Once ledger transactions exist for the item the factor is frozen (spec §7.2): the
        // conversion can be superseded by a new effective-dated row but not silently removed, so a
        // caller can still reproduce historical quantity math.
        var hasTransactions = await dbContext.InventoryTransactions.AsNoTracking()
            .AnyAsync(t => t.ItemId == entity.ItemId, cancellationToken);
        if (hasTransactions)
            return Result.Failure(Error.Conflict("ItemUnitConversion.Locked",
                "This item already has stock transactions; add a new effective-dated conversion instead of removing this one."));

        entity.Deactivate();
        repo.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- List ------------------------------------------------------------------------------------

public sealed record ListItemUnitConversionsQuery(Guid ItemId, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<ItemUnitConversionDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:unit-conversions:read";
}

public sealed class ListItemUnitConversionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListItemUnitConversionsQuery, Result<IReadOnlyList<ItemUnitConversionDto>>>
{
    public async Task<Result<IReadOnlyList<ItemUnitConversionDto>>> Handle(ListItemUnitConversionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ItemUnitConversions.AsNoTracking().Where(x => x.ItemId == request.ItemId);
        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var rows = await query.ToListAsync(cancellationToken);
        var uoms = await dbContext.UnitsOfMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Code, cancellationToken);

        var list = rows
            .Select(x => new ItemUnitConversionDto(
                x.Id, x.ItemId, x.FromUomId, uoms.GetValueOrDefault(x.FromUomId, string.Empty),
                x.ToUomId, uoms.GetValueOrDefault(x.ToUomId, string.Empty), x.Factor,
                x.ConversionType.ToString(), x.EffectiveDate, x.IsActive))
            .OrderByDescending(x => x.EffectiveDate)
            .ToList();

        return Result.Success<IReadOnlyList<ItemUnitConversionDto>>(list);
    }
}
