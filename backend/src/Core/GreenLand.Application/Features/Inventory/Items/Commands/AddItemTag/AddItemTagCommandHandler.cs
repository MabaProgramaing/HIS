using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.Specifications;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Items.Commands.AddItemTag;

public sealed class AddItemTagCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AddItemTagCommand, Result>
{
    public async Task<Result> Handle(AddItemTagCommand request, CancellationToken cancellationToken)
    {
        var item = await unitOfWork.Repository<Item>().FirstOrDefaultAsync(
            new ItemByIdSpec(request.ItemId, includeTags: true, tracked: true), cancellationToken);

        if (item is null)
            return Result.Failure(Error.NotFound("Item.NotFound", $"Item '{request.ItemId}' was not found."));

        var tag = await unitOfWork.Repository<ItemTag>().GetByIdAsync(request.TagId, cancellationToken);

        if (tag is null)
            return Result.Failure(Error.NotFound("ItemTag.NotFound", $"Item tag '{request.TagId}' was not found."));

        item.AddTag(tag);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
