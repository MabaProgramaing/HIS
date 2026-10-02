using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.AssetCategories.Commands.SetAssetCategoryActive;

public sealed class SetAssetCategoryActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetAssetCategoryActiveCommand, Result>
{
    public async Task<Result> Handle(SetAssetCategoryActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AssetCategory>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("AssetCategory.NotFound", $"AssetCategory '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
