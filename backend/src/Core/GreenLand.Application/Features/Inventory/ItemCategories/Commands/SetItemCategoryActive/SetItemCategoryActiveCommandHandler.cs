using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Commands.SetItemCategoryActive;

public sealed class SetItemCategoryActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetItemCategoryActiveCommand, Result>
{
    public async Task<Result> Handle(SetItemCategoryActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ItemCategory>();

        var category = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (category is null)
            return Result.Failure(Error.NotFound("ItemCategory.NotFound", $"Item category '{request.Id}' was not found."));

        if (request.IsActive)
            category.Activate();
        else
            category.Deactivate();

        repository.Update(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
