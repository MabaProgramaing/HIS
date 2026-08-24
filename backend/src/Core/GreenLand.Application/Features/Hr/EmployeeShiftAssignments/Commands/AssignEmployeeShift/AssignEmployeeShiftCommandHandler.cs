using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.EmployeeShiftAssignments.Commands.AssignEmployeeShift;

/// <summary>Opens a new shift assignment period, closing whatever period was previously open -- the same
/// closed-and-reopened ledger shape as <see cref="Employee"/> transfers (<see cref="EmploymentAssignment"/>).</summary>
public sealed class AssignEmployeeShiftCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AssignEmployeeShiftCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AssignEmployeeShiftCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var shift = await unitOfWork.Repository<Shift>().GetByIdAsync(request.ShiftId, cancellationToken);

        if (shift is null)
            return Result.Failure<Guid>(Error.NotFound("Shift.NotFound", $"Shift '{request.ShiftId}' was not found."));

        if (!shift.IsActive)
            return Result.Failure<Guid>(Error.Validation("Shift.Inactive", "An inactive shift cannot be assigned."));

        var assignmentRepository = unitOfWork.Repository<EmployeeShiftAssignment>();
        var openAssignment = await assignmentRepository.FirstOrDefaultAsync(new EmployeeShiftAssignmentOpenSpec(request.EmployeeId), cancellationToken);

        if (openAssignment is not null)
        {
            if (request.EffectiveFrom <= openAssignment.EffectiveFrom)
                return Result.Failure<Guid>(Error.Conflict(
                    "EmployeeShiftAssignment.BeforeCurrentPeriod",
                    "The new assignment's effective date must be after the current assignment's start date."));

            openAssignment.Close(request.EffectiveFrom.AddDays(-1));
            assignmentRepository.Update(openAssignment);
        }

        var newAssignment = EmployeeShiftAssignment.Open(request.EmployeeId, request.ShiftId, request.EffectiveFrom);
        await assignmentRepository.AddAsync(newAssignment, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(newAssignment.Id);
    }
}
