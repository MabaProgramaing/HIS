using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.CreateEmployeeDependent;

public sealed class CreateEmployeeDependentCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreateEmployeeDependentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateEmployeeDependentCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var dependent = EmployeeDependent.Create(request.EmployeeId, request.FullName, request.Relationship, request.DateOfBirth, request.NationalId);

        await unitOfWork.Repository<EmployeeDependent>().AddAsync(dependent, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(dependent.Id);
    }
}
