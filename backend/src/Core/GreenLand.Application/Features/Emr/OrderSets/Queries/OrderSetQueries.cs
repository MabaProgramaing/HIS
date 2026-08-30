using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.OrderSets.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.OrderSets.Queries;

/// <param name="IncludeUnpublished">Administration sees drafts and retired versions; the bedside sees only what is published.</param>
public sealed record ListOrderSetsQuery(bool IncludeUnpublished = false)
    : IQuery<Result<IReadOnlyList<OrderSetDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:orders:read";
}

public sealed record GetOrderSetByIdQuery(Guid Id) : IQuery<Result<OrderSetDto>>, IRequirePermission
{
    public string PermissionCode => "emr:orders:read";
}

public sealed record ListOrderFavouritesQuery : IQuery<Result<IReadOnlyList<ClinicianOrderFavouriteDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:orders:read";
}

public sealed class ListOrderSetsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOrderSetsQuery, Result<IReadOnlyList<OrderSetDto>>>
{
    public async Task<Result<IReadOnlyList<OrderSetDto>>> Handle(ListOrderSetsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.OrderSets.AsNoTracking();

        if (!request.IncludeUnpublished)
            query = query.Where(s => s.Status == OrderSetStatus.Published);

        var sets = await query.ToListAsync(cancellationToken);
        var setIds = sets.Select(s => s.Id).ToList();

        var items = await dbContext.OrderSetItems.AsNoTracking()
            .Where(i => setIds.Contains(i.OrderSetId))
            .ToListAsync(cancellationToken);

        var itemsBySet = items.GroupBy(i => i.OrderSetId).ToDictionary(group => group.Key, group => group.ToList());

        var dtos = sets
            .OrderBy(s => s.Name)
            .ThenByDescending(s => s.Version)
            .Select(s => OrderSetProjection.ToDto(s, itemsBySet.GetValueOrDefault(s.Id) ?? []))
            .ToList();

        return Result.Success<IReadOnlyList<OrderSetDto>>(dtos);
    }
}

public sealed class GetOrderSetByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOrderSetByIdQuery, Result<OrderSetDto>>
{
    public async Task<Result<OrderSetDto>> Handle(GetOrderSetByIdQuery request, CancellationToken cancellationToken)
    {
        var orderSet = await dbContext.OrderSets.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (orderSet is null)
            return Result.Failure<OrderSetDto>(Error.NotFound("OrderSet.NotFound", $"Order set '{request.Id}' was not found."));

        var items = await dbContext.OrderSetItems.AsNoTracking()
            .Where(i => i.OrderSetId == orderSet.Id)
            .ToListAsync(cancellationToken);

        return Result.Success(OrderSetProjection.ToDto(orderSet, items));
    }
}

public sealed class ListOrderFavouritesQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<ListOrderFavouritesQuery, Result<IReadOnlyList<ClinicianOrderFavouriteDto>>>
{
    public async Task<Result<IReadOnlyList<ClinicianOrderFavouriteDto>>> Handle(
        ListOrderFavouritesQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<IReadOnlyList<ClinicianOrderFavouriteDto>>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var clinicianId = currentUser.UserId.Value;

        var favourites = await dbContext.ClinicianOrderFavourites.AsNoTracking()
            .Where(f => f.ClinicianId == clinicianId)
            .Select(f => new ClinicianOrderFavouriteDto(
                f.Id,
                f.OrderType.ToString(),
                f.OrderableName,
                f.DefaultPriority.ToString(),
                f.DefaultInstructions,
                f.LabTestDefinitionId,
                f.RadiologyStudyDefinitionId,
                f.ProcedureDefinitionId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ClinicianOrderFavouriteDto>>(
            favourites.OrderBy(f => f.OrderType).ThenBy(f => f.OrderableName).ToList());
    }
}

internal static class OrderSetProjection
{
    public static OrderSetDto ToDto(OrderSet orderSet, IReadOnlyList<OrderSetItem> items) =>
        new(
            orderSet.Id,
            orderSet.Name,
            orderSet.NameAr,
            orderSet.SpecialtyItemId,
            orderSet.Specialty,
            orderSet.IndicationDiagnosisId,
            orderSet.Indication,
            orderSet.Description,
            orderSet.Version,
            orderSet.Status.ToString(),
            orderSet.SupersedesOrderSetId,
            orderSet.PublishedAt,
            orderSet.RetiredAt,
            items
                .OrderBy(i => i.DisplayOrder)
                .Select(i => new OrderSetItemDto(
                    i.Id,
                    i.OrderType.ToString(),
                    i.OrderableName,
                    i.DefaultPriority.ToString(),
                    i.DefaultInstructions,
                    i.SelectedByDefault,
                    i.DisplayOrder,
                    i.LabTestDefinitionId,
                    i.RadiologyStudyDefinitionId,
                    i.ProcedureDefinitionId))
                .ToList());
}
