using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.CreateAttendanceAdjustmentRequest;

public sealed class CreateAttendanceAdjustmentRequestCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateAttendanceAdjustmentRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAttendanceAdjustmentRequestCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (request.RequestedCheckInAt is null && request.RequestedCheckOutAt is null)
        {
            return Result.Failure<Guid>(Error.Validation(
                "AttendanceAdjustmentRequest.NoRequestedTime", "At least one of the requested check-in or check-out time is required."));
        }

        var adjustment = AttendanceAdjustmentRequest.Create(
            request.EmployeeId,
            request.AttendanceDate,
            request.AdjustmentType,
            request.RequestedCheckInAt?.ToUniversalTime(),
            request.RequestedCheckOutAt?.ToUniversalTime(),
            request.Reason);

        await unitOfWork.Repository<AttendanceAdjustmentRequest>().AddAsync(adjustment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(adjustment.Id);
    }
}
