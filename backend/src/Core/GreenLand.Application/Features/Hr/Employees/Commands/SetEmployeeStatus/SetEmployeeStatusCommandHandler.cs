using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Hr.Employees.Commands.SetEmployeeStatus;

public sealed class SetEmployeeStatusCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetEmployeeStatusCommand, Result>
{
    public async Task<Result> Handle(SetEmployeeStatusCommand request, CancellationToken cancellationToken)
    {
        var employeeRepository = unitOfWork.Repository<Employee>();

        var employee = await employeeRepository.GetByIdAsync(request.Id, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.Id}' was not found."));

        var wasTerminated = employee.EmploymentStatus is EmploymentStatus.Terminated;

        employee.ChangeStatus(request.Status);
        employeeRepository.Update(employee);

        // Vacating the position on the transition INTO Terminated keeps Position.Status trustworthy
        // without building the full offboarding workflow (asset return, clearances, ...) -- that's a
        // later phase (see roadmap §97-99). Re-activating a terminated employee does not re-fill it.
        if (!wasTerminated && request.Status is EmploymentStatus.Terminated)
        {
            var positionRepository = unitOfWork.Repository<Position>();
            var position = await positionRepository.GetByIdAsync(employee.CurrentPositionId, cancellationToken);

            if (position is not null && position.Status is PositionStatus.Filled)
            {
                position.MarkVacant();
                positionRepository.Update(position);
            }

            // Deprovisioning the linked login account is deliberately one-directional (spec §135) --
            // rehiring a terminated employee (RehireEmployeeCommand) never re-activates the old AppUser,
            // matching this same method's "does not re-fill the position" precedent above.
            if (employee.UserId is { } userId)
            {
                var appUserRepository = unitOfWork.Repository<AppUser>();
                var appUser = await appUserRepository.GetByIdAsync(userId, cancellationToken);

                if (appUser is not null)
                {
                    appUser.Deactivate();
                    appUserRepository.Update(appUser);
                }
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
