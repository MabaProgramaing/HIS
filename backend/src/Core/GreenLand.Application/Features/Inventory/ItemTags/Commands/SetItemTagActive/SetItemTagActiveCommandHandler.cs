using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.ItemTags.Commands.SetItemTagActive;

public sealed class SetItemTagActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetItemTagActiveCommand, Result>
{
    public async Task<Result> Handle(SetItemTagActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ItemTag>();

        var tag = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (tag is null)
            return Result.Failure(Error.NotFound("ItemTag.NotFound", $"Item tag '{request.Id}' was not found."));

        if (request.IsActive)
            tag.Activate();
        else
            tag.Deactivate();

        repository.Update(tag);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
