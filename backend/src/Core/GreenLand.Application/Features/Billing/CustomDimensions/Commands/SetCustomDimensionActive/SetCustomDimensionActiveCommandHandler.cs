using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.CustomDimensions.Commands.SetCustomDimensionActive;

public sealed class SetCustomDimensionActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCustomDimensionActiveCommand, Result>
{
    public async Task<Result> Handle(SetCustomDimensionActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CustomDimension>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("CustomDimension.NotFound", $"CustomDimension '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
