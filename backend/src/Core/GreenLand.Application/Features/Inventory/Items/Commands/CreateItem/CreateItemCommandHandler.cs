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

        var item = Item.Create(
            request.Code,
            request.Name,
            request.CategoryId,
            request.BaseUomId,
            request.ArabicName,
            request.Description,
            request.LotTrackingRequired,
            request.ExpiryTrackingRequired,
            request.MinQuantity);

        await repository.AddAsync(item, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(item.Id);
    }
}
