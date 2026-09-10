using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Items.Commands.UpdateItem;

public sealed class UpdateItemCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateItemCommand, Result>
{
    public async Task<Result> Handle(UpdateItemCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Item>();

        var item = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (item is null)
            return Result.Failure(Error.NotFound("Item.NotFound", $"Item '{request.Id}' was not found."));

        var categoryExists = await dbContext.ItemCategories.AsNoTracking()
            .AnyAsync(c => c.Id == request.CategoryId, cancellationToken);

        if (!categoryExists)
            return Result.Failure(Error.Validation("Item.InvalidCategory", "The specified item category does not exist."));

        var uomExists = await dbContext.UnitsOfMeasure.AsNoTracking()
            .AnyAsync(u => u.Id == request.BaseUomId, cancellationToken);

        if (!uomExists)
            return Result.Failure(Error.Validation("Item.InvalidUom", "The specified base unit of measure does not exist."));

        if (!string.IsNullOrWhiteSpace(request.Barcode))
        {
            var barcode = request.Barcode.Trim();
            var barcodeTaken = await dbContext.Items.AsNoTracking()
                .AnyAsync(i => i.Barcode == barcode && i.Id != request.Id, cancellationToken);

            if (barcodeTaken)
                return Result.Failure(Error.Conflict("Item.BarcodeTaken", $"Barcode '{barcode}' is already in use."));
        }

        var identifiers = await ItemGlobalIdentifierGuard.ResolveAsync(
            dbContext, request.Gtin, request.UdiDeviceIdentifier, request.UdiIssuingAgency,
            excludingItemId: request.Id, cancellationToken);

        if (identifiers.IsFailure)
            return Result.Failure(identifiers.FirstError);

        item.Update(
            request.Name,
            request.CategoryId,
            request.BaseUomId,
            request.ArabicName,
            request.Description,
            request.LotTrackingRequired,
            request.ExpiryTrackingRequired,
            request.MinQuantity,
            request.Barcode,
            request.UnitsPerCarton,
            request.SerialTrackingRequired,
            request.Type);
        item.SetManufacturer(request.ManufacturerId);
        item.SetGlobalIdentifiers(identifiers.Value, request.UdiDeviceIdentifier, request.UdiIssuingAgency);

        repository.Update(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
