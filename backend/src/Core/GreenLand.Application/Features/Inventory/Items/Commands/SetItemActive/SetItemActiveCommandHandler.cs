using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Items.Commands.SetItemActive;

public sealed class SetItemActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetItemActiveCommand, Result>
{
    public async Task<Result> Handle(SetItemActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Item>();

        var item = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (item is null)
            return Result.Failure(Error.NotFound("Item.NotFound", $"Item '{request.Id}' was not found."));

        if (request.IsActive)
            item.Activate();
        else
            item.Deactivate();

        repository.Update(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
