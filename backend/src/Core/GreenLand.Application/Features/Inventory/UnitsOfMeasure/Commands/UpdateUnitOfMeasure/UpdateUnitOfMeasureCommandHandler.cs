using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.UpdateUnitOfMeasure;

public sealed class UpdateUnitOfMeasureCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateUnitOfMeasureCommand, Result>
{
    public async Task<Result> Handle(UpdateUnitOfMeasureCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<UnitOfMeasure>();

        var uom = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (uom is null)
            return Result.Failure(Error.NotFound("UnitOfMeasure.NotFound", $"Unit of measure '{request.Id}' was not found."));

        uom.Update(request.Name, request.ArabicName);

        repository.Update(uom);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
