using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Commands.UpdateItemCategory;

public sealed class UpdateItemCategoryCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateItemCategoryCommand, Result>
{
    public async Task<Result> Handle(UpdateItemCategoryCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ItemCategory>();

        var category = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (category is null)
            return Result.Failure(Error.NotFound("ItemCategory.NotFound", $"Item category '{request.Id}' was not found."));

        category.Update(request.Name, request.ArabicName);

        repository.Update(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
