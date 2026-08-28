using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.OrderSets.Commands;

public sealed class CreateOrderSetDraftCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateOrderSetDraftCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOrderSetDraftCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();

        var versionInUse = await dbContext.OrderSets.AsNoTracking()
            .AnyAsync(s => s.Name == name && s.Version == 1, cancellationToken);

        if (versionInUse)
            return Result.Failure<Guid>(Error.Conflict(
                "OrderSet.DuplicateName", $"An order set named '{name}' already exists. Revise that one to make a new version."));

        var specialty = request.Specialty;

        if (request.SpecialtyItemId is { } specialtyItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, specialtyItemId, "specialty", cancellationToken);

            if (!resolved.IsSuccess)
                return Result.Failure<Guid>(resolved.FirstError);

            specialty = resolved.Value;
        }

        var indication = request.Indication;

        if (request.IndicationDiagnosisId is { } diagnosisId)
        {
            var diagnosisName = await dbContext.DiagnosisDefinitions.AsNoTracking()
                .Where(d => d.Id == diagnosisId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);

            if (diagnosisName is null)
                return Result.Failure<Guid>(Error.Validation("OrderSet.InvalidIndication", "The selected indication is not an active catalog entry."));

            indication = diagnosisName;
        }

        var orderSet = OrderSet.CreateDraft(
            name, 1, request.NameAr, request.SpecialtyItemId, specialty,
            request.IndicationDiagnosisId, indication, request.Description, request.SupersedesOrderSetId);

        await unitOfWork.Repository<OrderSet>().AddAsync(orderSet, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(orderSet.Id);
    }
}

public sealed class UpdateOrderSetDraftCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateOrderSetDraftCommand, Result>
{
    public async Task<Result> Handle(UpdateOrderSetDraftCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OrderSet>();
        var orderSet = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (orderSet is null)
            return Result.Failure(Error.NotFound("OrderSet.NotFound", $"Order set '{request.Id}' was not found."));

        if (orderSet.Status != OrderSetStatus.Draft)
            return Result.Failure(Error.Conflict("OrderSet.NotDraft", "A published order set is immutable; revise it into a new version instead."));

        var specialty = request.Specialty;

        if (request.SpecialtyItemId is { } specialtyItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, specialtyItemId, "specialty", cancellationToken);

            if (!resolved.IsSuccess)
                return Result.Failure(resolved.FirstError);

            specialty = resolved.Value;
        }

        var indication = request.Indication;

        if (request.IndicationDiagnosisId is { } diagnosisId)
        {
            var diagnosisName = await dbContext.DiagnosisDefinitions.AsNoTracking()
                .Where(d => d.Id == diagnosisId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);

            if (diagnosisName is null)
                return Result.Failure(Error.Validation("OrderSet.InvalidIndication", "The selected indication is not an active catalog entry."));

            indication = diagnosisName;
        }

        orderSet.UpdateDetails(
            request.Name, request.NameAr, request.SpecialtyItemId, specialty,
            request.IndicationDiagnosisId, indication, request.Description);

        repository.Update(orderSet);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class AddOrderSetItemCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AddOrderSetItemCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddOrderSetItemCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OrderSet>();
        var orderSet = await repository.GetByIdAsync(request.OrderSetId, cancellationToken);

        if (orderSet is null)
            return Result.Failure<Guid>(Error.NotFound("OrderSet.NotFound", $"Order set '{request.OrderSetId}' was not found."));

        if (orderSet.Status != OrderSetStatus.Draft)
            return Result.Failure<Guid>(Error.Conflict("OrderSet.NotDraft", "A published order set is immutable; revise it into a new version instead."));

        var orderableResult = await ClinicalReferenceResolver.ResolveOrderableNameAsync(
            dbContext, request.LabTestDefinitionId, request.RadiologyStudyDefinitionId, request.ProcedureDefinitionId, cancellationToken);

        if (!orderableResult.IsSuccess)
            return Result.Failure<Guid>(orderableResult.FirstError);

        var orderableName = orderableResult.Value ?? request.OrderableName;

        if (string.IsNullOrWhiteSpace(orderableName))
            return Result.Failure<Guid>(Error.Validation(
                "OrderSet.OrderableRequired", "Select the orderable from its catalog, or give it a name."));

        var existingOrders = await dbContext.OrderSetItems.AsNoTracking()
            .Where(i => i.OrderSetId == orderSet.Id)
            .Select(i => i.DisplayOrder)
            .ToListAsync(cancellationToken);

        var item = OrderSetItem.Create(
            orderSet.Id, request.OrderType, orderableName, request.DefaultPriority,
            existingOrders.Count == 0 ? 1 : existingOrders.Max() + 1,
            request.LabTestDefinitionId, request.RadiologyStudyDefinitionId, request.ProcedureDefinitionId,
            request.DefaultInstructions, request.SelectedByDefault);

        await unitOfWork.Repository<OrderSetItem>().AddAsync(item, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(item.Id);
    }
}

public sealed class RemoveOrderSetItemCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<RemoveOrderSetItemCommand, Result>
{
    public async Task<Result> Handle(RemoveOrderSetItemCommand request, CancellationToken cancellationToken)
    {
        var orderSet = await unitOfWork.Repository<OrderSet>().GetByIdAsync(request.OrderSetId, cancellationToken);

        if (orderSet is null)
            return Result.Failure(Error.NotFound("OrderSet.NotFound", $"Order set '{request.OrderSetId}' was not found."));

        if (orderSet.Status != OrderSetStatus.Draft)
            return Result.Failure(Error.Conflict("OrderSet.NotDraft", "A published order set is immutable; revise it into a new version instead."));

        var itemRepository = unitOfWork.Repository<OrderSetItem>();
        var item = await itemRepository.GetByIdAsync(request.ItemId, cancellationToken);

        if (item is null || item.OrderSetId != request.OrderSetId)
            return Result.Failure(Error.NotFound("OrderSet.ItemNotFound", "That order is not in this set."));

        await itemRepository.SoftDeleteAsync(item.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class PublishOrderSetCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PublishOrderSetCommand, Result>
{
    public async Task<Result> Handle(PublishOrderSetCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<OrderSet>();
        var orderSet = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (orderSet is null)
            return Result.Failure(Error.NotFound("OrderSet.NotFound", $"Order set '{request.Id}' was not found."));

        if (orderSet.Status != OrderSetStatus.Draft)
            return Result.Failure(Error.Conflict("OrderSet.NotDraft", "Only a draft order set can be published."));

        var hasItems = await dbContext.OrderSetItems.AsNoTracking().AnyAsync(i => i.OrderSetId == orderSet.Id, cancellationToken);

        if (!hasItems)
            return Result.Failure(Error.Validation("OrderSet.Empty", "An order set cannot be published with no orders in it."));

        orderSet.Publish(currentUser.UserId.Value, dateTimeProvider.UtcNow);
        repository.Update(orderSet);

        // Publishing a revision retires the version it replaced, so only one version is ever live.
        if (orderSet.SupersedesOrderSetId is { } supersededId)
        {
            var superseded = await repository.GetByIdAsync(supersededId, cancellationToken);

            if (superseded is { Status: OrderSetStatus.Published })
            {
                superseded.Retire(currentUser.UserId.Value, dateTimeProvider.UtcNow);
                repository.Update(superseded);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class RetireOrderSetCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RetireOrderSetCommand, Result>
{
    public async Task<Result> Handle(RetireOrderSetCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<OrderSet>();
        var orderSet = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (orderSet is null)
            return Result.Failure(Error.NotFound("OrderSet.NotFound", $"Order set '{request.Id}' was not found."));

        if (orderSet.Status != OrderSetStatus.Published)
            return Result.Failure(Error.Conflict("OrderSet.NotPublished", "Only a published order set can be retired."));

        orderSet.Retire(currentUser.UserId.Value, dateTimeProvider.UtcNow);
        repository.Update(orderSet);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class ReviseOrderSetCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ReviseOrderSetCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ReviseOrderSetCommand request, CancellationToken cancellationToken)
    {
        var source = await dbContext.OrderSets.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (source is null)
            return Result.Failure<Guid>(Error.NotFound("OrderSet.NotFound", $"Order set '{request.Id}' was not found."));

        if (source.Status != OrderSetStatus.Published)
            return Result.Failure<Guid>(Error.Conflict("OrderSet.NotPublished", "Only a published order set can be revised."));

        var openDraftExists = await dbContext.OrderSets.AsNoTracking()
            .AnyAsync(s => s.Name == source.Name && s.Status == OrderSetStatus.Draft, cancellationToken);

        if (openDraftExists)
            return Result.Failure<Guid>(Error.Conflict(
                "OrderSet.DraftExists", "There is already an open draft of this order set. Finish or discard it first."));

        var highestVersion = await dbContext.OrderSets.AsNoTracking()
            .Where(s => s.Name == source.Name)
            .Select(s => s.Version)
            .ToListAsync(cancellationToken);

        var revision = OrderSet.CreateDraft(
            source.Name, highestVersion.Max() + 1, source.NameAr, source.SpecialtyItemId, source.Specialty,
            source.IndicationDiagnosisId, source.Indication, source.Description, source.Id);

        await unitOfWork.Repository<OrderSet>().AddAsync(revision, cancellationToken);

        var sourceItems = await dbContext.OrderSetItems.AsNoTracking()
            .Where(i => i.OrderSetId == source.Id)
            .ToListAsync(cancellationToken);

        var itemRepository = unitOfWork.Repository<OrderSetItem>();

        foreach (var item in sourceItems.OrderBy(i => i.DisplayOrder))
        {
            await itemRepository.AddAsync(
                OrderSetItem.Create(
                    revision.Id, item.OrderType, item.OrderableName, item.DefaultPriority, item.DisplayOrder,
                    item.LabTestDefinitionId, item.RadiologyStudyDefinitionId, item.ProcedureDefinitionId,
                    item.DefaultInstructions, item.SelectedByDefault),
                cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(revision.Id);
    }
}

public sealed class AddOrderFavouriteCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<AddOrderFavouriteCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddOrderFavouriteCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var orderableResult = await ClinicalReferenceResolver.ResolveOrderableNameAsync(
            dbContext, request.LabTestDefinitionId, request.RadiologyStudyDefinitionId, request.ProcedureDefinitionId, cancellationToken);

        if (!orderableResult.IsSuccess)
            return Result.Failure<Guid>(orderableResult.FirstError);

        var orderableName = orderableResult.Value ?? request.OrderableName;

        if (string.IsNullOrWhiteSpace(orderableName))
            return Result.Failure<Guid>(Error.Validation(
                "OrderFavourite.OrderableRequired", "Select the orderable from its catalog, or give it a name."));

        var clinicianId = currentUser.UserId.Value;
        var trimmedName = orderableName.Trim();

        var alreadyPinned = await dbContext.ClinicianOrderFavourites.AsNoTracking()
            .AnyAsync(
                f => f.ClinicianId == clinicianId && f.OrderType == request.OrderType && f.OrderableName == trimmedName,
                cancellationToken);

        if (alreadyPinned)
            return Result.Failure<Guid>(Error.Conflict("OrderFavourite.AlreadyPinned", "That orderable is already in your favourites."));

        var favourite = ClinicianOrderFavourite.Create(
            clinicianId, request.OrderType, trimmedName, request.DefaultPriority,
            request.LabTestDefinitionId, request.RadiologyStudyDefinitionId, request.ProcedureDefinitionId,
            request.DefaultInstructions);

        await unitOfWork.Repository<ClinicianOrderFavourite>().AddAsync(favourite, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(favourite.Id);
    }
}

public sealed class RemoveOrderFavouriteCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    : IRequestHandler<RemoveOrderFavouriteCommand, Result>
{
    public async Task<Result> Handle(RemoveOrderFavouriteCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<ClinicianOrderFavourite>();
        var favourite = await repository.GetByIdAsync(request.Id, cancellationToken);

        // A favourite is personal, so another user's row is treated as not found rather than forbidden.
        if (favourite is null || favourite.ClinicianId != currentUser.UserId.Value)
            return Result.Failure(Error.NotFound("OrderFavourite.NotFound", "That favourite was not found."));

        await repository.SoftDeleteAsync(favourite.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
