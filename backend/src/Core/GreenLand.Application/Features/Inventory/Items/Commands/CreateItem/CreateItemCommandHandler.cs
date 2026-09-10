using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.Specifications;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Items.Commands.CreateItem;

public sealed class CreateItemCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateItemCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateItemCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Item>();

        var code = request.Code.Trim().ToUpperInvariant();

        var existing = await repository.FirstOrDefaultAsync(new ItemByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Item.CodeTaken", $"Item code '{code}' is already in use."));

        var categoryExists = await dbContext.ItemCategories.AsNoTracking()
            .AnyAsync(c => c.Id == request.CategoryId, cancellationToken);

        if (!categoryExists)
            return Result.Failure<Guid>(Error.Validation("Item.InvalidCategory", "The specified item category does not exist."));

        var uomExists = await dbContext.UnitsOfMeasure.AsNoTracking()
            .AnyAsync(u => u.Id == request.BaseUomId, cancellationToken);

        if (!uomExists)
            return Result.Failure<Guid>(Error.Validation("Item.InvalidUom", "The specified base unit of measure does not exist."));

        if (!string.IsNullOrWhiteSpace(request.Barcode))
        {
            var barcode = request.Barcode.Trim();
            var barcodeTaken = await dbContext.Items.AsNoTracking().AnyAsync(i => i.Barcode == barcode, cancellationToken);

            if (barcodeTaken)
                return Result.Failure<Guid>(Error.Conflict("Item.BarcodeTaken", $"Barcode '{barcode}' is already in use."));
        }

        var identifiers = await ItemGlobalIdentifierGuard.ResolveAsync(
            dbContext, request.Gtin, request.UdiDeviceIdentifier, request.UdiIssuingAgency,
            excludingItemId: null, cancellationToken);

        if (identifiers.IsFailure)
            return Result.Failure<Guid>(identifiers.FirstError);

        var item = Item.Create(
            request.Code,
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

        await repository.AddAsync(item, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(item.Id);
    }
}
