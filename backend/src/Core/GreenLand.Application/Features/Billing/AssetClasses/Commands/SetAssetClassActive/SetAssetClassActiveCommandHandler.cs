using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.AssetClasses.Commands.SetAssetClassActive;

public sealed class SetAssetClassActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetAssetClassActiveCommand, Result>
{
    public async Task<Result> Handle(SetAssetClassActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AssetClass>();
        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("AssetClass.NotFound", $"Asset class '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
