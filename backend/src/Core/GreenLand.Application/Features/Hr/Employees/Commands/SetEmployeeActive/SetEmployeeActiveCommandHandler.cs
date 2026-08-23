using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Employees.Commands.SetEmployeeActive;

public sealed class SetEmployeeActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetEmployeeActiveCommand, Result>
{
    public async Task<Result> Handle(SetEmployeeActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Employee>();

        var employee = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.Id}' was not found."));

        if (request.IsActive)
            employee.Activate();
        else
            employee.Deactivate();

        repository.Update(employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
