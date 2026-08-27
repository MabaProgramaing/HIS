using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Suppliers.Commands.UpdateSupplier;

public sealed class UpdateSupplierCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateSupplierCommand, Result>
{
    public async Task<Result> Handle(UpdateSupplierCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Supplier>();

        var supplier = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (supplier is null)
            return Result.Failure(Error.NotFound("Supplier.NotFound", $"Supplier '{request.Id}' was not found."));

        supplier.Update(request.Name, request.ContactEmail, request.ContactPhone, request.ArabicName);

        repository.Update(supplier);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
