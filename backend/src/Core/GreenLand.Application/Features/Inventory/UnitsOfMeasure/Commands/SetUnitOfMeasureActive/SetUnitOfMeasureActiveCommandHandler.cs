using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.SetUnitOfMeasureActive;

public sealed class SetUnitOfMeasureActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetUnitOfMeasureActiveCommand, Result>
{
    public async Task<Result> Handle(SetUnitOfMeasureActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<UnitOfMeasure>();

        var uom = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (uom is null)
            return Result.Failure(Error.NotFound("UnitOfMeasure.NotFound", $"Unit of measure '{request.Id}' was not found."));

        if (request.IsActive)
            uom.Activate();
        else
            uom.Deactivate();

        repository.Update(uom);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
