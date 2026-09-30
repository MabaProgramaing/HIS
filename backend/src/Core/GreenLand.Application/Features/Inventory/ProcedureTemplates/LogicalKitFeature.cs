using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ProcedureTemplates;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record KitComponentDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal Quantity,
    Guid UomId,
    string UomCode,
    bool IsMandatory,
    string? Note);

public sealed record LogicalKitDto(
    Guid Id,
    string Code,
    string Name,
    string? ArabicName,
    bool IsActive,
    string? Notes,
    IReadOnlyList<KitComponentDto> Components);

// ---- Commands ------------------------------------------------------------------------------------

public sealed record CreateLogicalKitCommand(string Code, string Name, string? ArabicName = null, string? Notes = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:procedure-templates:write";

    public string EntityName => "LogicalKit";
}

public sealed class CreateLogicalKitCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateLogicalKitCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateLogicalKitCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code?.Trim().ToUpperInvariant() ?? string.Empty;

        if (await dbContext.LogicalKits.AsNoTracking().AnyAsync(k => k.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("LogicalKit.Duplicate", "A kit with that code already exists."));

        LogicalKit kit;

        try
        {
            kit = LogicalKit.Create(code, request.Name, request.ArabicName, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("LogicalKit.Invalid", ex.Message));
        }

        await unitOfWork.Repository<LogicalKit>().AddAsync(kit, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(kit.Id);
    }
}

public sealed record AddKitComponentCommand(
    Guid KitId, Guid ItemId, decimal Quantity, Guid UomId, bool IsMandatory = true, string? Note = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:procedure-templates:write";

    public string EntityName => "KitComponent";
}

public sealed class AddKitComponentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddKitComponentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddKitComponentCommand request, CancellationToken cancellationToken)
    {
        var kit = await dbContext.LogicalKits
            .Include(k => k.Components)
            .FirstOrDefaultAsync(k => k.Id == request.KitId, cancellationToken);

        if (kit is null)
            return Result.Failure<Guid>(Error.NotFound("LogicalKit.NotFound", $"Kit '{request.KitId}' was not found."));

        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("LogicalKit.InvalidItem", "The specified item does not exist."));

        KitComponent component;

        try
        {
            component = kit.AddComponent(request.ItemId, request.Quantity, request.UomId, request.IsMandatory, request.Note);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("LogicalKit.InvalidComponent", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("LogicalKit.InvalidComponent", ex.Message));
        }

        // The kit is already tracked and the component carries an Id assigned in the entity, so EF
        // infers Modified and the insert becomes an UPDATE of a row that was never written (HIS-104).
        dbContext.KitComponents.Add(component);

        unitOfWork.Repository<LogicalKit>().Update(kit);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(component.Id);
    }
}

public sealed record RemoveKitComponentCommand(Guid KitId, Guid ComponentId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:procedure-templates:write";

    public string EntityName => "KitComponent";

    public string? EntityId => ComponentId.ToString();
}

public sealed class RemoveKitComponentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RemoveKitComponentCommand, Result>
{
    public async Task<Result> Handle(RemoveKitComponentCommand request, CancellationToken cancellationToken)
    {
        var kit = await dbContext.LogicalKits
            .Include(k => k.Components)
            .FirstOrDefaultAsync(k => k.Id == request.KitId, cancellationToken);

        if (kit is null)
            return Result.Failure(Error.NotFound("LogicalKit.NotFound", $"Kit '{request.KitId}' was not found."));

        try
        {
            kit.RemoveComponent(request.ComponentId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("LogicalKit.CannotRemoveComponent", ex.Message));
        }

        unitOfWork.Repository<LogicalKit>().Update(kit);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------------

public sealed record ListLogicalKitsQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<LogicalKitDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:procedure-templates:read";
}

public sealed class ListLogicalKitsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLogicalKitsQuery, Result<IReadOnlyList<LogicalKitDto>>>
{
    public async Task<Result<IReadOnlyList<LogicalKitDto>>> Handle(
        ListLogicalKitsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LogicalKits.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(k => k.IsActive);

        var kits = await query
            .Select(k => new
            {
                k.Id,
                k.Code,
                k.Name,
                k.ArabicName,
                k.IsActive,
                k.Notes,
                Components = k.Components.Select(c => new
                {
                    c.Id,
                    c.ItemId,
                    c.Quantity,
                    c.UomId,
                    c.IsMandatory,
                    c.Note,
                }).ToList(),
            })
            .OrderBy(k => k.Code)
            .ToListAsync(cancellationToken);

        var itemIds = kits.SelectMany(k => k.Components.Select(c => c.ItemId)).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var uomIds = kits.SelectMany(k => k.Components.Select(c => c.UomId)).Distinct().ToList();

        var uoms = await dbContext.UnitsOfMeasure.AsNoTracking()
            .Where(u => uomIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Code })
            .ToDictionaryAsync(u => u.Id, u => u.Code, cancellationToken);

        var dtos = kits
            .Select(k => new LogicalKitDto(
                k.Id, k.Code, k.Name, k.ArabicName, k.IsActive, k.Notes,
                k.Components.Select(c => new KitComponentDto(
                    c.Id, c.ItemId, items[c.ItemId].Code, items[c.ItemId].Name, items[c.ItemId].ArabicName,
                    c.Quantity, c.UomId, uoms.GetValueOrDefault(c.UomId, string.Empty), c.IsMandatory, c.Note))
                    .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<LogicalKitDto>>(dtos);
    }
}
