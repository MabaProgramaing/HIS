using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallAssignment;

public sealed class CreateOnCallAssignmentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateOnCallAssignmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOnCallAssignmentCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is not null;

        if (!employeeExists)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var orgUnitExists = await unitOfWork.Repository<OrgUnit>().GetByIdAsync(request.OrgUnitId, cancellationToken) is not null;

        if (!orgUnitExists)
            return Result.Failure<Guid>(Error.NotFound("OrgUnit.NotFound", $"Org unit '{request.OrgUnitId}' was not found."));

        var assignment = OnCallAssignment.Create(request.EmployeeId, request.OrgUnitId, request.Type, request.ScheduledStart, request.ScheduledEnd);

        await unitOfWork.Repository<OnCallAssignment>().AddAsync(assignment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(assignment.Id);
    }
}
