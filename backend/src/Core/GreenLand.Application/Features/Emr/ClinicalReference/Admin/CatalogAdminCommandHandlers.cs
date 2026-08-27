using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalReference.Admin;

public sealed class CreateClinicalCatalogCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext)
    : IRequestHandler<CreateClinicalCatalogCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateClinicalCatalogCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToLowerInvariant();
        var exists = await dbContext.ClinicalCatalogs.AsNoTracking()
            .AnyAsync(c => c.Code == code, cancellationToken);
        if (exists)
            return Result.Failure<Guid>(Error.Conflict(
                "ClinicalCatalog.Exists", $"A catalog with code '{code}' already exists."));

        var catalog = ClinicalCatalog.Create(code, request.NameEn, request.NameAr, request.Description);
        await unitOfWork.Repository<ClinicalCatalog>().AddAsync(catalog, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(catalog.Id);
    }
}

public sealed class CreateClinicalCatalogItemCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext)
    : IRequestHandler<CreateClinicalCatalogItemCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateClinicalCatalogItemCommand request, CancellationToken cancellationToken)
    {
        var catalogExists = await dbContext.ClinicalCatalogs.AsNoTracking()
            .AnyAsync(c => c.Id == request.CatalogId, cancellationToken);
        if (!catalogExists)
            return Result.Failure<Guid>(Error.NotFound(
                "ClinicalCatalog.NotFound", $"Catalog '{request.CatalogId}' was not found."));

        var code = request.Code.Trim().ToUpperInvariant();
        var duplicate = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(i => i.CatalogId == request.CatalogId && i.Code == code, cancellationToken);
        if (duplicate)
            return Result.Failure<Guid>(Error.Conflict(
                "ClinicalCatalogItem.Exists", $"An item with code '{code}' already exists in this catalog."));

        // Duplicate-name guard (policy §36): same normalized English name in the same catalog.
        var normalizedName = request.NameEn.Trim().ToLowerInvariant();
        var duplicateName = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .AnyAsync(i => i.CatalogId == request.CatalogId && i.NameEn.ToLower() == normalizedName, cancellationToken);
        if (duplicateName)
            return Result.Failure<Guid>(Error.Conflict(
                "ClinicalCatalogItem.DuplicateName",
                $"An item named '{request.NameEn.Trim()}' already exists in this catalog. Add a synonym to it instead."));

        if (request.ParentId is { } parentId)
        {
            var parentValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .AnyAsync(i => i.Id == parentId && i.CatalogId == request.CatalogId, cancellationToken);
            if (!parentValid)
                return Result.Failure<Guid>(Error.Validation(
                    "ClinicalCatalogItem.InvalidParent", "The parent item must belong to the same catalog."));
        }

        var item = ClinicalCatalogItem.Create(
            request.CatalogId, code, request.NameEn, request.NameAr,
            request.DescriptionEn, request.DescriptionAr, request.ParentId,
            request.SynonymsCsv, request.StandardCode, request.CodingSystem, request.DisplayOrder);
        await unitOfWork.Repository<ClinicalCatalogItem>().AddAsync(item, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(item.Id);
    }
}

public sealed class UpdateClinicalCatalogItemCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext)
    : IRequestHandler<UpdateClinicalCatalogItemCommand, Result>
{
    public async Task<Result> Handle(UpdateClinicalCatalogItemCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicalCatalogItem>();
        var item = await repository.GetByIdAsync(request.ItemId, cancellationToken);
        if (item is null)
            return Result.Failure(Error.NotFound(
                "ClinicalCatalogItem.NotFound", $"Item '{request.ItemId}' was not found."));

        if (request.ParentId is { } parentId)
        {
            var parentValid = await dbContext.ClinicalCatalogItems.AsNoTracking()
                .AnyAsync(i => i.Id == parentId && i.CatalogId == item.CatalogId, cancellationToken);
            if (!parentValid)
                return Result.Failure(Error.Validation(
                    "ClinicalCatalogItem.InvalidParent", "The parent item must belong to the same catalog."));
        }

        item.Update(
            request.NameEn, request.NameAr, request.DescriptionEn, request.DescriptionAr,
            request.ParentId, request.SynonymsCsv, request.StandardCode, request.CodingSystem,
            request.DisplayOrder, request.EffectiveFrom, request.EffectiveTo);
        repository.Update(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class SetClinicalCatalogItemActiveCommandHandler(
    IUnitOfWork unitOfWork)
    : IRequestHandler<SetClinicalCatalogItemActiveCommand, Result>
{
    public async Task<Result> Handle(SetClinicalCatalogItemActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicalCatalogItem>();
        var item = await repository.GetByIdAsync(request.ItemId, cancellationToken);
        if (item is null)
            return Result.Failure(Error.NotFound(
                "ClinicalCatalogItem.NotFound", $"Item '{request.ItemId}' was not found."));

        if (request.IsActive)
            item.Activate();
        else
            item.Deactivate();

        repository.Update(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
