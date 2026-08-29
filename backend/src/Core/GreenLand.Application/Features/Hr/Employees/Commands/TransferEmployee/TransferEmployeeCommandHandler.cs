using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Employees.Commands.TransferEmployee;

public sealed class TransferEmployeeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<TransferEmployeeCommand, Result>
{
    public async Task<Result> Handle(TransferEmployeeCommand request, CancellationToken cancellationToken)
    {
        var employeeRepository = unitOfWork.Repository<Employee>();

        var employee = await employeeRepository.GetByIdAsync(request.Id, cancellationToken);

        if (employee is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.Id}' was not found."));

        if (employee.EmploymentStatus is EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased)
            return Result.Failure(Error.Conflict("Employee.Terminated", "Cannot transfer an employee who has already left the organization."));

        if (request.NewManagerId == request.Id)
            return Result.Failure(Error.Validation("Employee.InvalidManager", "An employee cannot manage themselves."));

        if (request.NewManagerId is not null)
        {
            var managerExists = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == request.NewManagerId, cancellationToken);

            if (!managerExists)
                return Result.Failure(Error.Validation("Employee.InvalidManager", "The specified manager does not exist."));
        }

        var positionRepository = unitOfWork.Repository<Position>();
        var currentAssignment = await dbContext.EmploymentAssignments.AsNoTracking()
            .Where(a => a.EmployeeId == request.Id && a.EffectiveTo == null)
            .FirstOrDefaultAsync(cancellationToken);

        if (currentAssignment is not null && request.EffectiveDate <= currentAssignment.EffectiveFrom)
        {
            return Result.Failure(Error.Validation(
                "Employee.InvalidEffectiveDate", "The effective date must be after the start of the employee's current assignment."));
        }

        var isPositionChange = request.NewPositionId != employee.CurrentPositionId;

        if (isPositionChange)
        {
            var newPosition = await positionRepository.GetByIdAsync(request.NewPositionId, cancellationToken);

            if (newPosition is null)
                return Result.Failure(Error.Validation("Employee.InvalidPosition", "The specified position does not exist."));

            if (newPosition.Status is not PositionStatus.Vacant)
                return Result.Failure(Error.Conflict("Employee.PositionNotVacant", "The specified position is not vacant."));

            var oldPosition = await positionRepository.GetByIdAsync(employee.CurrentPositionId, cancellationToken);
            oldPosition?.MarkVacant();

            if (oldPosition is not null)
                positionRepository.Update(oldPosition);

            newPosition.MarkFilled();
            positionRepository.Update(newPosition);
        }

        if (currentAssignment is not null)
        {
            var assignmentRepository = unitOfWork.Repository<EmploymentAssignment>();
            var tracked = await assignmentRepository.GetByIdAsync(currentAssignment.Id, cancellationToken);
            tracked?.Close(request.EffectiveDate.AddDays(-1));

            if (tracked is not null)
                assignmentRepository.Update(tracked);
        }

        var newAssignment = EmploymentAssignment.Open(
            employee.Id, request.NewPositionId, request.NewManagerId, request.Fte, request.EffectiveDate, request.Reason, request.ChangeType);

        await unitOfWork.Repository<EmploymentAssignment>().AddAsync(newAssignment, cancellationToken);

        employee.Transfer(request.NewPositionId, request.NewManagerId, request.Fte, request.ChangeType);
        employeeRepository.Update(employee);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
