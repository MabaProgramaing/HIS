using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.Specifications;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Items.Commands.RemoveItemTag;

public sealed class RemoveItemTagCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RemoveItemTagCommand, Result>
{
    public async Task<Result> Handle(RemoveItemTagCommand request, CancellationToken cancellationToken)
    {
        var item = await unitOfWork.Repository<Item>().FirstOrDefaultAsync(
            new ItemByIdSpec(request.ItemId, includeTags: true, tracked: true), cancellationToken);

        if (item is null)
            return Result.Failure(Error.NotFound("Item.NotFound", $"Item '{request.ItemId}' was not found."));

        item.RemoveTag(request.TagId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
