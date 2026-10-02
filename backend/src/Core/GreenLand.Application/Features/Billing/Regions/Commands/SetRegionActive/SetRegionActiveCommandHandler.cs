using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Regions.Commands.SetRegionActive;

public sealed class SetRegionActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetRegionActiveCommand, Result>
{
    public async Task<Result> Handle(SetRegionActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Region>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("Region.NotFound", $"Region '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
