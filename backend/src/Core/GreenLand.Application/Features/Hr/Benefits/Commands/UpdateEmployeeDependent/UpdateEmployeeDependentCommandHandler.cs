using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.UpdateEmployeeDependent;

public sealed class UpdateEmployeeDependentCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateEmployeeDependentCommand, Result>
{
    public async Task<Result> Handle(UpdateEmployeeDependentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<EmployeeDependent>();
        var dependent = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (dependent is null)
            return Result.Failure(Error.NotFound("EmployeeDependent.NotFound", $"Dependent '{request.Id}' was not found."));

        dependent.Update(request.FullName, request.Relationship, request.DateOfBirth, request.NationalId);

        repository.Update(dependent);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
