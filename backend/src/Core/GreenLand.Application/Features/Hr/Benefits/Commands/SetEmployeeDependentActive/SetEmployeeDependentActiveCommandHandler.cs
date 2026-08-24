using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.SetEmployeeDependentActive;

public sealed class SetEmployeeDependentActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetEmployeeDependentActiveCommand, Result>
{
    public async Task<Result> Handle(SetEmployeeDependentActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmployeeDependent>();
        var dependent = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (dependent is null)
            return Result.Failure(Error.NotFound("EmployeeDependent.NotFound", $"Dependent '{request.Id}' was not found."));

        if (request.IsActive)
            dependent.Activate();
        else
            dependent.Deactivate();

        repository.Update(dependent);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
