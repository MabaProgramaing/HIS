using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using BillingEmployee = GreenLand.Domain.Entities.Billing.Employee;

namespace GreenLand.Application.Features.Billing.DimensionEmployees.Commands.SetEmployeeActive;

public sealed class SetEmployeeActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetEmployeeActiveCommand, Result>
{
    public async Task<Result> Handle(SetEmployeeActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BillingEmployee>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("DimensionEmployee.NotFound", $"Employee '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
