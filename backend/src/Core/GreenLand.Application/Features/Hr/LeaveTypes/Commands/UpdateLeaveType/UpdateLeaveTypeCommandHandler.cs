using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeaveTypes.Commands.UpdateLeaveType;

public sealed class UpdateLeaveTypeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateLeaveTypeCommand, Result>
{
    public async Task<Result> Handle(UpdateLeaveTypeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeaveType>();
        var leaveType = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (leaveType is null)
            return Result.Failure(Error.NotFound("LeaveType.NotFound", $"Leave type '{request.Id}' was not found."));

        leaveType.Update(request.Name, request.IsPaid, request.ArabicName, request.IsUsedForLateArrivalDeduction);

        repository.Update(leaveType);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
