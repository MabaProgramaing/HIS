using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.SetSupplierProcurementStatus;

public sealed class SetSupplierProcurementStatusCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SetSupplierProcurementStatusCommand, Result>
{
    public async Task<Result> Handle(SetSupplierProcurementStatusCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Supplier>();
        var supplier = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (supplier is null)
            return Result.Failure(Error.NotFound("Supplier.NotFound", $"Supplier '{request.Id}' was not found."));

        supplier.SetProcurementStatus(request.Status, request.Reason, dateTimeProvider.UtcNow);

        repository.Update(supplier);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
