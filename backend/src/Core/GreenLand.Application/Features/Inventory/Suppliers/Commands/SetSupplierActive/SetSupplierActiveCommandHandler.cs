using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Suppliers.Commands.SetSupplierActive;

public sealed class SetSupplierActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetSupplierActiveCommand, Result>
{
    public async Task<Result> Handle(SetSupplierActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Supplier>();

        var supplier = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (supplier is null)
            return Result.Failure(Error.NotFound("Supplier.NotFound", $"Supplier '{request.Id}' was not found."));

        if (request.IsActive)
            supplier.Activate();
        else
            supplier.Deactivate();

        repository.Update(supplier);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
