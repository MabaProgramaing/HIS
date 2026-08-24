using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeaveTypes.Commands.SetLeaveTypeActive;

public sealed class SetLeaveTypeActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetLeaveTypeActiveCommand, Result>
{
    public async Task<Result> Handle(SetLeaveTypeActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeaveType>();
        var leaveType = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (leaveType is null)
            return Result.Failure(Error.NotFound("LeaveType.NotFound", $"Leave type '{request.Id}' was not found."));

        if (request.IsActive)
            leaveType.Activate();
        else
            leaveType.Deactivate();

        repository.Update(leaveType);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
