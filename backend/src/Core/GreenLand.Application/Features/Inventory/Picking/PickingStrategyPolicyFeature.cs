using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Picking;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PickingStrategyPolicyDto(
    Guid Id,
    Guid? ItemCategoryId,
    string? ItemCategoryName,
    string? ItemCategoryArabicName,
    Guid? WarehouseId,
    string? WarehouseName,
    string? WarehouseArabicName,
    Guid? FacilityId,
    PickingStrategy Strategy,
    int? MinimumShelfLifeDays,
    bool BlockBelowMinimumShelfLife,
    bool IsActive,
    string? Notes,
    int Specificity);

/// <summary>What the system would propose right now, for the picking screens and the issue form.</summary>
public sealed record PickLotSuggestionDto(
    PickingStrategy Strategy,
    int? MinimumShelfLifeDays,
    bool BlockBelowMinimumShelfLife,
    decimal RequestedQuantity,
    decimal CoveredQuantity,
    bool IsShort,
    IReadOnlyList<SuggestedPickLot> Lots,
    IReadOnlyList<IneligibleLot> Ineligible);

// ---- Query the suggestion ------------------------------------------------------------------------

public sealed record SuggestPickLotsQuery(
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    int? MinimumShelfLifeDays = null) : IQuery<Result<PickLotSuggestionDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:picking:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class SuggestPickLotsQueryHandler(IApplicationDbContext dbContext, IPickLotSuggestionService suggestionService)
    : IRequestHandler<SuggestPickLotsQuery, Result<PickLotSuggestionDto>>
{
    public async Task<Result<PickLotSuggestionDto>> Handle(SuggestPickLotsQuery request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return Result.Failure<PickLotSuggestionDto>(Error.Validation("PickSuggestion.InvalidQuantity", "Quantity must be positive."));

        if (!await FacilityScope.ContainsWarehouseAsync(dbContext, request.FacilityId, request.WarehouseId, cancellationToken))
            return Result.Failure<PickLotSuggestionDto>(Error.NotFound("Warehouse.NotFound", $"Warehouse '{request.WarehouseId}' was not found."));

        var suggestion = await suggestionService.SuggestAsync(
            request.ItemId, request.WarehouseId, request.Quantity,
            minimumShelfLifeDaysOverride: request.MinimumShelfLifeDays,
            cancellationToken: cancellationToken);

        return Result.Success(new PickLotSuggestionDto(
            suggestion.Strategy, suggestion.MinimumShelfLifeDays, suggestion.BlockBelowMinimumShelfLife,
            suggestion.RequestedQuantity, suggestion.CoveredQuantity, suggestion.IsShort,
            suggestion.Lots, suggestion.Ineligible));
    }
}

// ---- Policy CRUD ---------------------------------------------------------------------------------
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record CreatePickingStrategyPolicyCommand(
    PickingStrategy Strategy,
    Guid? ItemCategoryId = null,
    Guid? WarehouseId = null,
    Guid? FacilityId = null,
    int? MinimumShelfLifeDays = null,
    bool BlockBelowMinimumShelfLife = false,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:picking-policies:write";

    public string EntityName => "PickingStrategyPolicy";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

public sealed class CreatePickingStrategyPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePickingStrategyPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePickingStrategyPolicyCommand request, CancellationToken cancellationToken)
    {
        if (request.ItemCategoryId is { } categoryId
            && !await dbContext.ItemCategories.AsNoTracking().AnyAsync(c => c.Id == categoryId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("PickingPolicy.InvalidCategory", "The specified item category does not exist."));
        }

        if (request.WarehouseId is { } warehouseId
            && !await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == warehouseId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("PickingPolicy.InvalidWarehouse", "The specified warehouse does not exist."));
        }

        // Two active policies with the same scope would make the winner arbitrary; the database
        // enforces this too, but a clear message beats a constraint violation.
        var duplicate = await dbContext.PickingStrategyPolicies.AsNoTracking()
            .AnyAsync(p => p.IsActive
                           && p.ItemCategoryId == request.ItemCategoryId
                           && p.WarehouseId == request.WarehouseId
                           && p.FacilityId == request.FacilityId,
                cancellationToken);

        if (duplicate)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "PickingPolicy.Duplicate", "An active policy already covers exactly this scope; edit that one instead."));
        }

        PickingStrategyPolicy policy;

        try
        {
            policy = PickingStrategyPolicy.Create(
                request.Strategy, request.ItemCategoryId, request.WarehouseId, request.FacilityId,
                request.MinimumShelfLifeDays, request.BlockBelowMinimumShelfLife, request.Notes);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PickingPolicy.Invalid", ex.Message));
        }

        await unitOfWork.Repository<PickingStrategyPolicy>().AddAsync(policy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(policy.Id);
    }
}

public sealed record UpdatePickingStrategyPolicyCommand(
    Guid Id,
    PickingStrategy Strategy,
    int? MinimumShelfLifeDays,
    bool BlockBelowMinimumShelfLife,
    string? Notes) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:picking-policies:write";

    public string EntityName => "PickingStrategyPolicy";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PickingStrategyPolicy;
}

public sealed class UpdatePickingStrategyPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdatePickingStrategyPolicyCommand, Result>
{
    public async Task<Result> Handle(UpdatePickingStrategyPolicyCommand request, CancellationToken cancellationToken)
    {
        var policy = await dbContext.PickingStrategyPolicies.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (policy is null)
            return Result.Failure(Error.NotFound("PickingPolicy.NotFound", $"Policy '{request.Id}' was not found."));

        try
        {
            policy.Update(request.Strategy, request.MinimumShelfLifeDays, request.BlockBelowMinimumShelfLife, request.Notes);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Result.Failure(Error.Validation("PickingPolicy.Invalid", ex.Message));
        }

        unitOfWork.Repository<PickingStrategyPolicy>().Update(policy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record DeactivatePickingStrategyPolicyCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:picking-policies:write";

    public string EntityName => "PickingStrategyPolicy";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PickingStrategyPolicy;
}

/// <summary>
/// Deactivates rather than deletes: a policy that governed how stock was picked last month is part of
/// the explanation for why a particular batch went out, so the row stays.
/// </summary>
public sealed class DeactivatePickingStrategyPolicyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DeactivatePickingStrategyPolicyCommand, Result>
{
    public async Task<Result> Handle(DeactivatePickingStrategyPolicyCommand request, CancellationToken cancellationToken)
    {
        var policy = await dbContext.PickingStrategyPolicies.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (policy is null)
            return Result.Failure(Error.NotFound("PickingPolicy.NotFound", $"Policy '{request.Id}' was not found."));

        policy.Deactivate();

        unitOfWork.Repository<PickingStrategyPolicy>().Update(policy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record ListPickingStrategyPoliciesQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<PickingStrategyPolicyDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:picking-policies:read";
}

public sealed class ListPickingStrategyPoliciesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPickingStrategyPoliciesQuery, Result<IReadOnlyList<PickingStrategyPolicyDto>>>
{
    public async Task<Result<IReadOnlyList<PickingStrategyPolicyDto>>> Handle(
        ListPickingStrategyPoliciesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PickingStrategyPolicies.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        var policies = await query
            .Select(p => new
            {
                p.Id,
                p.ItemCategoryId,
                p.WarehouseId,
                p.FacilityId,
                p.Strategy,
                p.MinimumShelfLifeDays,
                p.BlockBelowMinimumShelfLife,
                p.IsActive,
                p.Notes,
            })
            .ToListAsync(cancellationToken);

        if (policies.Count == 0)
            return Result.Success<IReadOnlyList<PickingStrategyPolicyDto>>([]);

        var categoryIds = policies.Where(p => p.ItemCategoryId.HasValue).Select(p => p.ItemCategoryId!.Value).Distinct().ToList();

        var categories = await dbContext.ItemCategories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Name, c.ArabicName })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var warehouseIds = policies.Where(p => p.WarehouseId.HasValue).Select(p => p.WarehouseId!.Value).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var dtos = policies
            .Select(p => new PickingStrategyPolicyDto(
                p.Id,
                p.ItemCategoryId,
                p.ItemCategoryId is { } c ? categories.GetValueOrDefault(c)?.Name : null,
                p.ItemCategoryId is { } c2 ? categories.GetValueOrDefault(c2)?.ArabicName : null,
                p.WarehouseId,
                p.WarehouseId is { } w ? warehouses.GetValueOrDefault(w)?.Name : null,
                p.WarehouseId is { } w2 ? warehouses.GetValueOrDefault(w2)?.ArabicName : null,
                p.FacilityId,
                p.Strategy,
                p.MinimumShelfLifeDays,
                p.BlockBelowMinimumShelfLife,
                p.IsActive,
                p.Notes,
                (p.ItemCategoryId is null ? 0 : 4) + (p.WarehouseId is null ? 0 : 2) + (p.FacilityId is null ? 0 : 1)))
            // Most specific first: that is the order they are actually applied in.
            .OrderByDescending(p => p.Specificity)
            .ThenBy(p => p.ItemCategoryName)
            .ToList();

        return Result.Success<IReadOnlyList<PickingStrategyPolicyDto>>(dtos);
    }
}
